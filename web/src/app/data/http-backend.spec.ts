import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Backend, NoAnswerError, NotLoggedInError } from './backend';
import { LIVE_CONNECTION, LiveConnection, provideHttpBackend } from './http-backend';

class FakeLiveConnection implements LiveConnection {
  readonly handlers = new Map<string, (id: number) => void>();
  started = 0;
  stopped = 0;
  close: () => void = () => undefined;
  finishStart: () => void = () => undefined;
  failStart: () => void = () => undefined;

  start(): Promise<void> {
    this.started++;
    return new Promise((resolve, reject) => {
      this.finishStart = resolve;
      this.failStart = () => reject(new Error('refused'));
    });
  }

  stop(): Promise<void> {
    this.stopped++;
    return Promise.resolve();
  }

  on(message: string, handler: (id: number) => void): void {
    this.handlers.set(message, handler);
  }

  onclose(handler: () => void): void {
    this.close = handler;
  }
}

const roomJson = {
  id: 4,
  name: 'Fish',
  lowestAllowed: -1.0,
  highestAllowed: 3.0,
  currentTemperature: 6.8,
  latestReadingAt: '2026-12-27T13:32:10+00:00',
  state: 'alarm',
};

const alarmJson = {
  id: 7,
  roomId: 4,
  roomName: 'Fish',
  type: 'temperature',
  startedAt: '2026-12-27T13:22:00+00:00',
  endedAt: null,
  confirmedAt: null,
  confirmedBy: null,
  note: null,
};

describe('HttpBackend', () => {
  let backend: Backend;
  let http: HttpTestingController;
  let connections: FakeLiveConnection[];

  beforeEach(() => {
    connections = [];
    TestBed.configureTestingModule({
      providers: [
        provideHttpBackend(),
        provideHttpClientTesting(),
        {
          provide: LIVE_CONNECTION,
          useValue: () => {
            connections.push(new FakeLiveConnection());
            return connections[connections.length - 1];
          },
        },
      ],
    });
    backend = TestBed.inject(Backend);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    // Test files can share one page, so a cookie would reach the next file.
    document.cookie = 'XSRF-TOKEN=; max-age=0';
    http.verify();
  });

  describe('session', () => {
    it('asks the server who is logged in', async () => {
      const answer = backend.session();
      const request = http.expectOne('/api/auth/session');
      request.flush({ email: 'maria@example.com' });

      expect(request.request.method).toBe('GET');
      expect(await answer).toEqual({ email: 'maria@example.com' });
    });

    it('is null when nobody is logged in', async () => {
      const answer = backend.session();
      http.expectOne('/api/auth/session').flush({ email: null });

      expect(await answer).toBeNull();
    });
  });

  describe('login', () => {
    it('sends the email and the password', async () => {
      const answer = backend.login('maria@example.com', 'a password');
      const request = http.expectOne('/api/auth/login');
      request.flush({ email: 'maria@example.com' });

      expect(request.request.method).toBe('POST');
      expect(request.request.body).toEqual({ email: 'maria@example.com', password: 'a password' });
      expect(await answer).toEqual({ email: 'maria@example.com' });
    });

    it('is null when the server refuses the email or the password', async () => {
      const answer = backend.login('maria@example.com', 'wrong');
      http
        .expectOne('/api/auth/login')
        .flush(
          { title: 'The email or password is wrong.', status: 401 },
          { status: 401, statusText: 'Unauthorized' },
        );

      expect(await answer).toBeNull();
    });
  });

  describe('logout', () => {
    it('posts to the server', async () => {
      const answer = backend.logout();
      const request = http.expectOne('/api/auth/logout');
      request.flush(null, { status: 204, statusText: 'No Content' });

      expect(request.request.method).toBe('POST');
      await expect(answer).resolves.toBeUndefined();
    });

    it('sends the antiforgery token from the cookie in the header', async () => {
      document.cookie = 'XSRF-TOKEN=token-from-the-server';

      const answer = backend.logout();
      const request = http.expectOne('/api/auth/logout');
      request.flush(null, { status: 204, statusText: 'No Content' });
      await answer;

      expect(request.request.headers.get('X-XSRF-TOKEN')).toBe('token-from-the-server');
    });
  });

  describe('rooms', () => {
    it('lists the rooms with times as dates', async () => {
      const answer = backend.rooms();
      http
        .expectOne('/api/rooms')
        .flush([roomJson, { ...roomJson, id: 5, currentTemperature: null, latestReadingAt: null }]);

      const rooms = await answer;
      expect(rooms[0]).toEqual({
        id: 4,
        name: 'Fish',
        lowestAllowed: -1.0,
        highestAllowed: 3.0,
        currentTemperature: 6.8,
        latestReadingAt: new Date(Date.UTC(2026, 11, 27, 13, 32, 10)),
        state: 'alarm',
      });
      expect(rooms[1].latestReadingAt).toBeNull();
      expect(rooms[1].currentTemperature).toBeNull();
    });

    it('reads one room', async () => {
      const answer = backend.room(4);
      http.expectOne('/api/rooms/4').flush(roomJson);

      expect((await answer)?.latestReadingAt).toEqual(new Date(Date.UTC(2026, 11, 27, 13, 32, 10)));
    });

    it('is null for a room the server does not know', async () => {
      const answer = backend.room(99);
      http.expectOne('/api/rooms/99').flush(null, { status: 404, statusText: 'Not Found' });

      expect(await answer).toBeNull();
    });
  });

  describe('readings', () => {
    it('lists the readings of a room with times as dates', async () => {
      const answer = backend.readings(4);
      http
        .expectOne('/api/rooms/4/readings')
        .flush([{ measuredAt: '2026-12-27T13:32:10+00:00', temperature: 6.8 }]);

      expect(await answer).toEqual([
        { measuredAt: new Date(Date.UTC(2026, 11, 27, 13, 32, 10)), temperature: 6.8 },
      ]);
    });

    it('asks only for the readings after a time', async () => {
      const answer = backend.readings(4, new Date(Date.UTC(2026, 11, 27, 13, 32, 10)));
      const request = http.expectOne((sent) => sent.url === '/api/rooms/4/readings');
      request.flush([]);

      expect(request.request.params.get('after')).toBe('2026-12-27T13:32:10.000Z');
      expect(await answer).toEqual([]);
    });
  });

  describe('alarms', () => {
    it('lists the open alarms with times as dates', async () => {
      const answer = backend.alarms('open');
      http.expectOne('/api/alarms').flush([alarmJson]);

      expect(await answer).toEqual([
        {
          id: 7,
          roomId: 4,
          roomName: 'Fish',
          type: 'temperature',
          startedAt: new Date(Date.UTC(2026, 11, 27, 13, 22, 0)),
          endedAt: null,
          confirmedAt: null,
          confirmedBy: null,
          note: null,
        },
      ]);
    });

    it('lists the past alarms', async () => {
      const answer = backend.alarms('past');
      http.expectOne('/api/alarms?closed=true').flush([
        {
          ...alarmJson,
          endedAt: '2026-12-27T13:40:00+00:00',
          confirmedAt: '2026-12-27T13:45:00+00:00',
          confirmedBy: 'jonas@example.com',
          note: 'Door was open.',
        },
      ]);

      const [alarm] = await answer;
      expect(alarm.endedAt).toEqual(new Date(Date.UTC(2026, 11, 27, 13, 40, 0)));
      expect(alarm.confirmedAt).toEqual(new Date(Date.UTC(2026, 11, 27, 13, 45, 0)));
      expect(alarm.confirmedBy).toBe('jonas@example.com');
      expect(alarm.note).toBe('Door was open.');
    });
  });

  describe('confirmAlarm', () => {
    it('sends the note and returns the confirmed alarm', async () => {
      const answer = backend.confirmAlarm(7, 'Door was open.');
      const request = http.expectOne('/api/alarms/7/confirm');
      request.flush({
        ...alarmJson,
        confirmedAt: '2026-12-27T13:45:00+00:00',
        confirmedBy: 'maria@example.com',
        note: 'Door was open.',
      });

      expect(request.request.method).toBe('POST');
      expect(request.request.body).toEqual({ note: 'Door was open.' });
      const result = await answer;
      expect(result.ok && result.alarm.confirmedAt).toEqual(
        new Date(Date.UTC(2026, 11, 27, 13, 45, 0)),
      );
      expect(result.ok && result.alarm.confirmedBy).toBe('maria@example.com');
    });

    it.each([
      [400, 'alarm.note_required', 'noteMissing'],
      [400, 'alarm.note_too_long', 'noteTooLong'],
      [409, 'alarm.already_confirmed', 'alreadyConfirmed'],
    ])('turns the refusal %i %s into %s', async (status, code, reason) => {
      const answer = backend.confirmAlarm(7, 'A note.');
      http
        .expectOne('/api/alarms/7/confirm')
        .flush({ title: 'Refused.', status, code }, { status, statusText: 'Refused' });

      expect(await answer).toEqual({ ok: false, reason });
    });

    it('says so when the server does not know the alarm', async () => {
      const answer = backend.confirmAlarm(99, 'A note.');
      http
        .expectOne('/api/alarms/99/confirm')
        .flush(null, { status: 404, statusText: 'Not Found' });

      expect(await answer).toEqual({ ok: false, reason: 'notFound' });
    });

    it('treats a refusal it does not know as a failing server', async () => {
      const answer = backend.confirmAlarm(7, 'A note.');
      http
        .expectOne('/api/alarms/7/confirm')
        .flush(
          { title: 'The antiforgery token is missing or wrong.', status: 400 },
          { status: 400, statusText: 'Bad Request' },
        );

      await expect(answer).rejects.toBeInstanceOf(NoAnswerError);
    });
  });

  describe('errors', () => {
    const questions: [string, string, (backend: Backend) => Promise<unknown>][] = [
      ['logout', '/api/auth/logout', (asked) => asked.logout()],
      ['rooms', '/api/rooms', (asked) => asked.rooms()],
      ['room', '/api/rooms/4', (asked) => asked.room(4)],
      ['readings', '/api/rooms/4/readings', (asked) => asked.readings(4)],
      ['alarms', '/api/alarms', (asked) => asked.alarms('open')],
      ['confirmAlarm', '/api/alarms/7/confirm', (asked) => asked.confirmAlarm(7, 'A note.')],
    ];

    it.each(questions)('%s fails with "not logged in" on a 401', async (_, url, ask) => {
      const answer = ask(backend);
      http.expectOne(url).flush(null, { status: 401, statusText: 'Unauthorized' });

      await expect(answer).rejects.toBeInstanceOf(NotLoggedInError);
    });

    it.each([...questions, ['session', '/api/auth/session', (asked: Backend) => asked.session()]])(
      '%s fails with "no answer" when the server cannot be reached',
      async (_, url, ask) => {
        const answer = (ask as (backend: Backend) => Promise<unknown>)(backend);
        http.expectOne(url as string).error(new ProgressEvent('error'));

        await expect(answer).rejects.toBeInstanceOf(NoAnswerError);
      },
    );

    it('fails with "no answer" when the server fails', async () => {
      const answer = backend.rooms();
      http.expectOne('/api/rooms').flush(null, { status: 500, statusText: 'Server Error' });

      await expect(answer).rejects.toBeInstanceOf(NoAnswerError);
    });

    it('fails with "no answer" when the login cannot reach the server', async () => {
      const answer = backend.login('maria@example.com', 'a password');
      http.expectOne('/api/auth/login').error(new ProgressEvent('error'));

      await expect(answer).rejects.toBeInstanceOf(NoAnswerError);
    });
  });

  describe('live connection', () => {
    it('is closed before anybody connects', () => {
      expect(backend.connection()).toBe('closed');
      expect(connections).toHaveLength(0);
    });

    it('is connecting until the server accepts, then connected', async () => {
      backend.connect();
      expect(backend.connection()).toBe('connecting');
      expect(connections[0].started).toBe(1);

      connections[0].finishStart();
      await Promise.resolve();

      expect(backend.connection()).toBe('connected');
    });

    it('is lost when the server cannot be reached', async () => {
      backend.connect();
      connections[0].failStart();
      await Promise.resolve();
      await Promise.resolve();

      expect(backend.connection()).toBe('lost');
    });

    it('is done connecting only when the try is over', async () => {
      let over = false;
      void backend.connect().then(() => (over = true));
      await Promise.resolve();
      expect(over).toBe(false);

      connections[0].failStart();
      await new Promise((resolve) => setTimeout(resolve));

      expect(over).toBe(true);
      expect(backend.connection()).toBe('lost');
    });

    it('is lost when the connection drops', async () => {
      backend.connect();
      connections[0].finishStart();
      await Promise.resolve();

      connections[0].close();

      expect(backend.connection()).toBe('lost');
    });

    it('does not open a second connection while one is open', () => {
      backend.connect();
      backend.connect();

      expect(connections).toHaveLength(1);
    });

    it('opens a new connection after the old one was lost', async () => {
      backend.connect();
      connections[0].failStart();
      await Promise.resolve();
      await Promise.resolve();

      backend.connect();

      expect(connections).toHaveLength(2);
      expect(backend.connection()).toBe('connecting');
    });

    it('closes the connection on disconnect', async () => {
      backend.connect();
      connections[0].finishStart();
      await Promise.resolve();

      await backend.disconnect();

      expect(connections[0].stopped).toBe(1);
      expect(backend.connection()).toBe('closed');
    });

    it('stays closed when the closed connection reports its end', async () => {
      backend.connect();
      connections[0].finishStart();
      await Promise.resolve();
      await backend.disconnect();

      connections[0].close();

      expect(backend.connection()).toBe('closed');
    });

    it('stays closed when a connection closed while connecting gives up', async () => {
      backend.connect();
      await backend.disconnect();

      connections[0].failStart();
      await Promise.resolve();
      await Promise.resolve();

      expect(backend.connection()).toBe('closed');
    });

    it('tells the listeners which room and which alarm changed', () => {
      const rooms: number[] = [];
      const alarms: number[] = [];
      backend.onRoomChanged((id) => rooms.push(id));
      backend.onAlarmChanged((id) => alarms.push(id));
      backend.connect();

      connections[0].handlers.get('roomChanged')?.(4);
      connections[0].handlers.get('alarmChanged')?.(7);

      expect(rooms).toEqual([4]);
      expect(alarms).toEqual([7]);
    });

    it('stops telling a listener that left', () => {
      const rooms: number[] = [];
      const stop = backend.onRoomChanged((id) => rooms.push(id));
      backend.connect();

      stop();
      connections[0].handlers.get('roomChanged')?.(4);

      expect(rooms).toEqual([]);
    });
  });
});
