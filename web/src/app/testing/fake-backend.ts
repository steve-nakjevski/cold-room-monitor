import { signal } from '@angular/core';
import { Alarm } from '../data/alarm.model';
import { AlarmList, Backend, ConfirmResult, ConnectionState } from '../data/backend';
import { Reading } from '../data/reading.model';
import { Room } from '../data/room.model';
import { Session } from '../data/session.model';

/** A Backend the tests fill and steer by hand. */
export class FakeBackend extends Backend {
  clock = new Date(2026, 11, 27, 14, 32, 10);
  currentSession: Session | null = { email: 'maria@example.com' };
  password = 'right';
  roomList: Room[] = [];
  readingsByRoom = new Map<number, Reading[]>();
  openAlarms: Alarm[] = [];
  pastAlarms: Alarm[] = [];

  /** While set, every question ends in this error. */
  failure: Error | null = null;
  /** What `connect` leads to. */
  connectsTo: ConnectionState = 'connected';
  readonly calls: string[] = [];

  private readonly state = signal<ConnectionState>('closed');
  readonly connection = this.state.asReadonly();

  private readonly roomListeners = new Set<(roomId: number) => void>();
  private readonly alarmListeners = new Set<(alarmId: number) => void>();
  private gate = Promise.resolve();
  private openGate: () => void = () => undefined;

  /** Answers wait until `release`. */
  hold(): void {
    this.gate = new Promise((resolve) => (this.openGate = resolve));
  }

  release(): void {
    this.openGate();
  }

  count(call: string): number {
    return this.calls.filter((made) => made === call).length;
  }

  dropConnection(): void {
    this.state.set('lost');
  }

  emitRoomChanged(roomId: number): void {
    this.roomListeners.forEach((listener) => listener(roomId));
  }

  emitAlarmChanged(alarmId: number): void {
    this.alarmListeners.forEach((listener) => listener(alarmId));
  }

  now(): Date {
    return this.clock;
  }

  session(): Promise<Session | null> {
    return this.answer('session', () => this.currentSession);
  }

  login(email: string, password: string): Promise<Session | null> {
    return this.answer(`login ${email}`, () => {
      this.currentSession = password === this.password ? { email } : null;
      return this.currentSession;
    });
  }

  logout(): Promise<void> {
    return this.answer('logout', () => {
      this.currentSession = null;
    });
  }

  rooms(): Promise<Room[]> {
    return this.answer('rooms', () => [...this.roomList]);
  }

  room(id: number): Promise<Room | null> {
    return this.answer(`room ${id}`, () => this.roomList.find((room) => room.id === id) ?? null);
  }

  readings(roomId: number, after?: Date): Promise<Reading[]> {
    return this.answer(after ? `readings ${roomId} after` : `readings ${roomId}`, () =>
      (this.readingsByRoom.get(roomId) ?? []).filter(
        (reading) => !after || reading.measuredAt > after,
      ),
    );
  }

  alarms(list: AlarmList): Promise<Alarm[]> {
    return this.answer(`alarms ${list}`, () => [
      ...(list === 'open' ? this.openAlarms : this.pastAlarms),
    ]);
  }

  confirmAlarm(id: number, note: string): Promise<ConfirmResult> {
    return this.answer(`confirm ${id}`, (): ConfirmResult => {
      const alarm = [...this.openAlarms, ...this.pastAlarms].find((each) => each.id === id);
      if (!alarm) {
        return { ok: false, reason: 'notFound' };
      }
      if (alarm.confirmedAt) {
        return { ok: false, reason: 'alreadyConfirmed' };
      }
      if (!note.trim()) {
        return { ok: false, reason: 'noteMissing' };
      }
      if (note.trim().length > 500) {
        return { ok: false, reason: 'noteTooLong' };
      }

      const confirmed: Alarm = {
        ...alarm,
        confirmedAt: this.clock,
        confirmedBy: this.currentSession?.email ?? null,
        note: note.trim(),
      };
      this.replaceOpenAlarm(confirmed);
      return { ok: true, alarm: confirmed };
    });
  }

  /** Puts the new version where the server would list it: ended and confirmed means past. */
  replaceOpenAlarm(alarm: Alarm): void {
    if (alarm.endedAt && alarm.confirmedAt) {
      this.openAlarms = this.openAlarms.filter((open) => open.id !== alarm.id);
      this.pastAlarms = [alarm, ...this.pastAlarms];
    } else {
      this.openAlarms = this.openAlarms.map((open) => (open.id === alarm.id ? alarm : open));
    }
  }

  connect(): Promise<void> {
    this.calls.push('connect');
    this.state.set(this.connectsTo);
    return Promise.resolve();
  }

  disconnect(): Promise<void> {
    this.calls.push('disconnect');
    this.state.set('closed');
    return Promise.resolve();
  }

  onRoomChanged(listener: (roomId: number) => void): () => void {
    this.roomListeners.add(listener);
    return () => this.roomListeners.delete(listener);
  }

  onAlarmChanged(listener: (alarmId: number) => void): () => void {
    this.alarmListeners.add(listener);
    return () => this.alarmListeners.delete(listener);
  }

  private async answer<T>(call: string, value: () => T): Promise<T> {
    this.calls.push(call);
    await this.gate;
    if (this.failure) {
      throw this.failure;
    }
    return value();
  }
}
