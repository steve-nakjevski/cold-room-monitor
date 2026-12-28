import {
  Component,
  createEnvironmentInjector,
  EnvironmentInjector,
  resource,
  runInInjectionContext,
  signal,
} from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { FakeBackend } from '../testing/fake-backend';
import { aRoom } from '../testing/samples';
import { Auth } from './auth';
import { Backend, NoAnswerError } from './backend';
import { Live, reloading, Watch } from './live';
import { Room } from './room.model';

@Component({ template: '' })
class Blank {}

class Screen implements Watch {
  changes = 0;
  reconnects = 0;
  readonly busy = signal(false);

  changed(): void {
    this.changes++;
  }

  reconnected(): void {
    this.reconnects++;
    this.busy.set(true);
  }

  loading(): boolean {
    return this.busy();
  }
}

describe('Live', () => {
  let backend: FakeBackend;
  let live: Live;
  let router: Router;

  beforeEach(async () => {
    backend = new FakeBackend();
    TestBed.configureTestingModule({
      providers: [
        { provide: Backend, useValue: backend },
        provideRouter([
          { path: 'login', component: Blank },
          { path: '', component: Blank },
        ]),
      ],
    });
    router = TestBed.inject(Router);
    await router.navigateByUrl('/');
    await TestBed.inject(Auth).load();
    live = TestBed.inject(Live);
    TestBed.tick();
    backend.calls.length = 0;
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
  });

  afterEach(() => vi.useRealTimers());

  async function pass(milliseconds: number): Promise<void> {
    await vi.advanceTimersByTimeAsync(milliseconds);
    TestBed.tick();
  }

  function drop(): void {
    backend.dropConnection();
    TestBed.tick();
  }

  function watching(register: (screen: Screen) => void): Screen {
    const screen = new Screen();
    TestBed.runInInjectionContext(() => register(screen));
    return screen;
  }

  describe('the connection', () => {
    it('is not lost while it is open', () => {
      expect(live.lost()).toBe(false);
    });

    it('knows when it last heard from the server', () => {
      expect(live.lastUpdate()).toEqual(backend.clock);
    });

    it('is lost as soon as it drops', () => {
      drop();

      expect(live.lost()).toBe(true);
    });

    it('asks who is logged in and connects again after one second', async () => {
      drop();

      await pass(999);
      expect(backend.calls).toEqual([]);

      await pass(1);
      expect(backend.calls).toEqual(['session', 'connect']);
      expect(live.lost()).toBe(false);
    });

    it('waits 1, 2, 5 and then 10 seconds between the tries', async () => {
      backend.failure = new NoAnswerError();
      drop();

      await pass(1000);
      expect(backend.count('session')).toBe(1);
      await pass(1999);
      expect(backend.count('session')).toBe(1);
      await pass(1);
      expect(backend.count('session')).toBe(2);
      await pass(4999);
      expect(backend.count('session')).toBe(2);
      await pass(1);
      expect(backend.count('session')).toBe(3);
      await pass(9999);
      expect(backend.count('session')).toBe(3);
      await pass(1);
      expect(backend.count('session')).toBe(4);
      await pass(10000);
      expect(backend.count('session')).toBe(5);
      expect(backend.count('connect')).toBe(0);
      expect(live.lost()).toBe(true);
    });

    it('keeps trying when the server answers but the connection fails', async () => {
      backend.connectsTo = 'lost';
      drop();

      await pass(1000);
      expect(backend.count('connect')).toBe(1);
      await pass(2000);
      expect(backend.count('connect')).toBe(2);
      expect(live.lost()).toBe(true);

      backend.connectsTo = 'connected';
      await pass(5000);
      expect(live.lost()).toBe(false);
    });

    it('tells every screen to reload when it is back', async () => {
      const rooms = watching((screen) => live.watchRooms(screen));
      const alarms = watching((screen) => live.watchAlarms(screen));
      drop();

      await pass(1000);

      expect(rooms.reconnects).toBe(1);
      expect(alarms.reconnects).toBe(1);
    });

    it('stays lost until the screens are fresh again', async () => {
      const rooms = watching((screen) => live.watchRooms(screen));
      drop();

      await pass(1000);
      expect(backend.connection()).toBe('connected');
      expect(live.lost()).toBe(true);

      rooms.busy.set(false);
      TestBed.tick();
      expect(live.lost()).toBe(false);
    });

    it('asks the screens for nothing while it is lost', async () => {
      const rooms = watching((screen) => live.watchRooms(screen));
      backend.failure = new NoAnswerError();
      drop();

      await pass(60_000);

      expect(rooms.changes).toBe(0);
      expect(rooms.reconnects).toBe(0);
    });

    it('shows the login page when nobody is logged in any more', async () => {
      backend.currentSession = null;
      drop();

      await pass(1000);
      expect(backend.calls).toEqual(['session', 'disconnect']);
      expect(router.url).toBe('/login');
      expect(live.lost()).toBe(false);

      await pass(60_000);
      expect(backend.calls).toEqual(['session', 'disconnect']);
    });

    it('stops trying after the logout', async () => {
      backend.failure = new NoAnswerError();
      drop();
      await pass(1000);

      await backend.disconnect();
      TestBed.tick();
      backend.calls.length = 0;
      await pass(60_000);

      expect(backend.calls).toEqual([]);
      expect(live.lost()).toBe(false);
    });

    it('does not connect again when the answer arrives after the logout', async () => {
      backend.hold();
      drop();
      await pass(1000);
      expect(backend.calls).toEqual(['session']);

      await backend.disconnect();
      TestBed.tick();
      backend.release();
      await pass(60_000);

      expect(backend.calls).toEqual(['session', 'disconnect']);
    });

    it('loads an open screen once more when it is ready for the first time', async () => {
      await backend.disconnect();
      TestBed.tick();
      const rooms = watching((screen) => live.watchRooms(screen));

      await backend.connect();
      TestBed.tick();
      await pass(5000);

      expect(rooms.changes).toBe(1);
      expect(rooms.reconnects).toBe(0);
      expect(live.lost()).toBe(false);
    });

    it('does not load a screen again that was opened after it was ready', async () => {
      const rooms = watching((screen) => live.watchRooms(screen));
      TestBed.tick();
      await pass(5000);

      expect(rooms.changes).toBe(0);
    });

    it('forgets the last update after the logout', async () => {
      await backend.disconnect();
      TestBed.tick();

      expect(live.lastUpdate()).toBeNull();
    });
  });

  describe('messages', () => {
    it('lead to one reload when 20 arrive in one second', async () => {
      const rooms = watching((screen) => live.watchRooms(screen));

      for (let message = 0; message < 20; message++) {
        backend.emitRoomChanged(4);
        await pass(40);
      }
      expect(rooms.changes).toBe(0);

      await pass(200);
      expect(rooms.changes).toBe(1);

      await pass(5000);
      expect(rooms.changes).toBe(1);
    });

    it('lead to a second reload when one arrives after that second', async () => {
      const rooms = watching((screen) => live.watchRooms(screen));

      backend.emitRoomChanged(4);
      await pass(1000);
      backend.emitRoomChanged(4);
      await pass(1000);

      expect(rooms.changes).toBe(2);
    });

    it('about another room do not reach a screen that shows one room', async () => {
      const room = watching((screen) => live.watchRooms(screen, 4));

      backend.emitRoomChanged(5);
      await pass(1000);
      expect(room.changes).toBe(0);

      backend.emitRoomChanged(4);
      await pass(1000);
      expect(room.changes).toBe(1);
    });

    it('about alarms reach only the screens that show alarms', async () => {
      const rooms = watching((screen) => live.watchRooms(screen));
      const alarms = watching((screen) => live.watchAlarms(screen));

      backend.emitAlarmChanged(1);
      await pass(1000);

      expect(rooms.changes).toBe(0);
      expect(alarms.changes).toBe(1);
    });

    it('lead to no reload when the connection drops before the second is over', async () => {
      const rooms = watching((screen) => live.watchRooms(screen));
      backend.failure = new NoAnswerError();

      backend.emitRoomChanged(4);
      drop();
      await pass(1000);

      expect(rooms.changes).toBe(0);
    });

    it('do not reach a screen that was closed', async () => {
      const screen = new Screen();
      const injector = createEnvironmentInjector([], TestBed.inject(EnvironmentInjector));
      runInInjectionContext(injector, () => live.watchRooms(screen));

      injector.destroy();
      backend.emitRoomChanged(4);
      await pass(1000);
      drop();
      await pass(1000);

      expect(screen.changes).toBe(0);
      expect(screen.reconnects).toBe(0);
    });

    it('move the time of the last update', () => {
      backend.clock = new Date(2026, 11, 27, 14, 40, 0);

      backend.emitRoomChanged(4);

      expect(live.lastUpdate()).toEqual(backend.clock);
    });
  });

  describe('reloading', () => {
    const cold = aRoom({ currentTemperature: 2.9 });
    const warm = aRoom({ currentTemperature: 6.8 });

    async function opened() {
      backend.roomList = [cold];
      const screen = runInInjectionContext(TestBed.inject(EnvironmentInjector), () => {
        const loaded = resource({ loader: () => backend.rooms() });
        const watch = reloading(loaded);
        live.watchRooms(watch);
        return { loaded, watch };
      });
      TestBed.tick();
      await pass(0);
      return screen;
    }

    it('loads once more when a change comes while a load is on its way', async () => {
      const { loaded, watch } = await opened();
      const slowAnswer = new Promise<Room[]>((resolve) => setTimeout(() => resolve([cold]), 3000));
      vi.spyOn(backend, 'rooms').mockReturnValueOnce(slowAnswer);

      watch.changed();
      TestBed.tick();
      backend.roomList = [warm];
      watch.changed();
      await pass(3000);
      expect(watch.loading()).toBe(true);
      await pass(0);

      expect(loaded.value()).toEqual([warm]);
      expect(watch.loading()).toBe(false);
    });

    it('stays lost until the load after the reconnect is over', async () => {
      const { loaded, watch } = await opened();
      const slowAnswer = new Promise<Room[]>((resolve) => setTimeout(() => resolve([cold]), 3000));
      vi.spyOn(backend, 'rooms').mockReturnValueOnce(slowAnswer);

      watch.changed();
      TestBed.tick();
      drop();
      backend.roomList = [warm];
      await pass(1000);
      expect(backend.connection()).toBe('connected');
      expect(live.lost()).toBe(true);
      await pass(2000);
      await pass(0);
      await pass(0);

      expect(loaded.value()).toEqual([warm]);
      expect(live.lost()).toBe(false);
    });
  });
});
