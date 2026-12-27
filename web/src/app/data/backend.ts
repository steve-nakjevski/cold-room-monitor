import { Signal } from '@angular/core';
import { Alarm } from './alarm.model';
import { Reading } from './reading.model';
import { Room } from './room.model';
import { Session } from './session.model';

export type AlarmList = 'open' | 'past';

export type ConfirmRefusal = 'noteMissing' | 'noteTooLong' | 'alreadyConfirmed' | 'notFound';

export type ConfirmResult = { ok: true; alarm: Alarm } | { ok: false; reason: ConfirmRefusal };

export type ConnectionState = 'connecting' | 'connected' | 'lost' | 'closed';

/** The user is not logged in, or not any more. */
export class NotLoggedInError extends Error {}

/** The server could not be reached, or it failed. */
export class NoAnswerError extends Error {}

/**
 * Everything the screens know about the world outside the browser tab.
 * Answers a screen has to handle are values. The two errors above are the only ones thrown.
 */
export abstract class Backend {
  abstract now(): Date;

  abstract session(): Promise<Session | null>;
  /** Null when the email or the password is wrong. */
  abstract login(email: string, password: string): Promise<Session | null>;
  abstract logout(): Promise<void>;

  abstract rooms(): Promise<Room[]>;
  /** Null when there is no such room. */
  abstract room(id: number): Promise<Room | null>;
  /** The last 24 hours, oldest first. With `after`, only the readings measured later. */
  abstract readings(roomId: number, after?: Date): Promise<Reading[]>;
  abstract alarms(list: AlarmList): Promise<Alarm[]>;
  abstract confirmAlarm(id: number, note: string): Promise<ConfirmResult>;

  abstract readonly connection: Signal<ConnectionState>;
  /** Tries once and is done when the try is over. The state says how it went. */
  abstract connect(): Promise<void>;
  abstract disconnect(): Promise<void>;
  /** Both return the function that stops the listening. */
  abstract onRoomChanged(listener: (roomId: number) => void): () => void;
  abstract onAlarmChanged(listener: (alarmId: number) => void): () => void;
}
