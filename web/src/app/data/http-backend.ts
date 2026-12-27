import {
  HttpClient,
  HttpErrorResponse,
  provideHttpClient,
  withXsrfConfiguration,
} from '@angular/common/http';
import {
  EnvironmentProviders,
  inject,
  InjectionToken,
  Provider,
  Service,
  signal,
} from '@angular/core';
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { firstValueFrom, Observable } from 'rxjs';
import { Alarm, AlarmType } from './alarm.model';
import {
  AlarmList,
  Backend,
  ConfirmRefusal,
  ConfirmResult,
  ConnectionState,
  NoAnswerError,
  NotLoggedInError,
} from './backend';
import { Reading } from './reading.model';
import { Room, RoomState } from './room.model';
import { Session } from './session.model';

/** The part of the SignalR connection this file uses. */
export interface LiveConnection {
  start(): Promise<void>;
  stop(): Promise<void>;
  on(message: string, handler: (id: number) => void): void;
  onclose(handler: () => void): void;
}

/**
 * Builds a connection to the hub. It does not reconnect on its own: the app decides when to
 * try again, because it first has to ask if the user is still logged in.
 */
export const LIVE_CONNECTION = new InjectionToken<() => LiveConnection>('live connection', {
  factory: () => () =>
    new HubConnectionBuilder().withUrl('/hubs/live').configureLogging(LogLevel.Warning).build(),
});

export function provideHttpBackend(): (Provider | EnvironmentProviders)[] {
  return [
    // The server puts the antiforgery token in this cookie and expects it back in this header.
    provideHttpClient(
      withXsrfConfiguration({ cookieName: 'XSRF-TOKEN', headerName: 'X-XSRF-TOKEN' }),
    ),
    { provide: Backend, useClass: HttpBackend },
  ];
}

interface SessionJson {
  email: string | null;
}

interface RoomJson {
  id: number;
  name: string;
  lowestAllowed: number;
  highestAllowed: number;
  currentTemperature: number | null;
  latestReadingAt: string | null;
  state: RoomState;
}

interface ReadingJson {
  measuredAt: string;
  temperature: number;
}

interface AlarmJson {
  id: number;
  roomId: number;
  roomName: string;
  type: AlarmType;
  startedAt: string;
  endedAt: string | null;
  confirmedAt: string | null;
  confirmedBy: string | null;
  note: string | null;
}

const refusals: Record<string, ConfirmRefusal> = {
  'alarm.note_required': 'noteMissing',
  'alarm.note_too_long': 'noteTooLong',
  'alarm.already_confirmed': 'alreadyConfirmed',
};

/** The Backend that talks to the server. */
@Service({ autoProvided: false })
export class HttpBackend extends Backend {
  private readonly http = inject(HttpClient);
  private readonly createLive = inject(LIVE_CONNECTION);

  private readonly state = signal<ConnectionState>('closed');
  readonly connection = this.state.asReadonly();

  private live: LiveConnection | null = null;
  private readonly roomListeners = new Set<(roomId: number) => void>();
  private readonly alarmListeners = new Set<(alarmId: number) => void>();

  now(): Date {
    return new Date();
  }

  async session(): Promise<Session | null> {
    const { email } = await ask(this.http.get<SessionJson>('/api/auth/session'));
    return email ? { email } : null;
  }

  async login(email: string, password: string): Promise<Session | null> {
    try {
      const answer = await firstValueFrom(
        this.http.post<SessionJson>('/api/auth/login', { email, password }),
      );
      return answer.email ? { email: answer.email } : null;
    } catch (error) {
      if (status(error) === 401) {
        return null;
      }
      throw new NoAnswerError();
    }
  }

  async logout(): Promise<void> {
    await ask(this.http.post('/api/auth/logout', null));
  }

  async rooms(): Promise<Room[]> {
    return (await ask(this.http.get<RoomJson[]>('/api/rooms'))).map(toRoom);
  }

  async room(id: number): Promise<Room | null> {
    try {
      return toRoom(await firstValueFrom(this.http.get<RoomJson>(`/api/rooms/${id}`)));
    } catch (error) {
      if (status(error) === 404) {
        return null;
      }
      throw known(error);
    }
  }

  async readings(roomId: number, after?: Date): Promise<Reading[]> {
    const params = after ? { after: after.toISOString() } : undefined;
    const readings = await ask(
      this.http.get<ReadingJson[]>(`/api/rooms/${roomId}/readings`, { params }),
    );
    return readings.map((reading) => ({
      measuredAt: new Date(reading.measuredAt),
      temperature: reading.temperature,
    }));
  }

  async alarms(list: AlarmList): Promise<Alarm[]> {
    const params = list === 'past' ? { closed: true } : undefined;
    return (await ask(this.http.get<AlarmJson[]>('/api/alarms', { params }))).map(toAlarm);
  }

  async confirmAlarm(id: number, note: string): Promise<ConfirmResult> {
    try {
      const alarm = await firstValueFrom(
        this.http.post<AlarmJson>(`/api/alarms/${id}/confirm`, { note }),
      );
      return { ok: true, alarm: toAlarm(alarm) };
    } catch (error) {
      if (status(error) === 404) {
        return { ok: false, reason: 'notFound' };
      }
      const reason = refusals[problemCode(error)];
      if (reason) {
        return { ok: false, reason };
      }
      throw known(error);
    }
  }

  async connect(): Promise<void> {
    if (this.live) {
      return;
    }

    const live = this.createLive();
    this.live = live;
    this.state.set('connecting');
    live.on('roomChanged', (id) => this.roomListeners.forEach((listener) => listener(id)));
    live.on('alarmChanged', (id) => this.alarmListeners.forEach((listener) => listener(id)));
    live.onclose(() => this.lose(live));
    try {
      await live.start();
      if (this.live === live) {
        this.state.set('connected');
      }
    } catch {
      this.lose(live);
    }
  }

  async disconnect(): Promise<void> {
    const live = this.live;
    this.live = null;
    this.state.set('closed');
    await live?.stop();
  }

  onRoomChanged(listener: (roomId: number) => void): () => void {
    this.roomListeners.add(listener);
    return () => this.roomListeners.delete(listener);
  }

  onAlarmChanged(listener: (alarmId: number) => void): () => void {
    this.alarmListeners.add(listener);
    return () => this.alarmListeners.delete(listener);
  }

  // A connection that was closed on purpose, or replaced, must not report itself as lost.
  private lose(live: LiveConnection): void {
    if (this.live === live) {
      this.live = null;
      this.state.set('lost');
    }
  }
}

async function ask<T>(request: Observable<T>): Promise<T> {
  try {
    return await firstValueFrom(request);
  } catch (error) {
    throw known(error);
  }
}

function known(error: unknown): Error {
  return status(error) === 401 ? new NotLoggedInError() : new NoAnswerError();
}

function status(error: unknown): number | null {
  return error instanceof HttpErrorResponse ? error.status : null;
}

function problemCode(error: unknown): string {
  const problem: unknown = error instanceof HttpErrorResponse ? error.error : null;
  return typeof problem === 'object' && problem !== null && 'code' in problem
    ? String(problem.code)
    : '';
}

function toRoom(room: RoomJson): Room {
  return {
    ...room,
    latestReadingAt: room.latestReadingAt ? new Date(room.latestReadingAt) : null,
  };
}

function toAlarm(alarm: AlarmJson): Alarm {
  return {
    ...alarm,
    startedAt: new Date(alarm.startedAt),
    endedAt: alarm.endedAt ? new Date(alarm.endedAt) : null,
    confirmedAt: alarm.confirmedAt ? new Date(alarm.confirmedAt) : null,
  };
}
