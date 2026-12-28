import { DestroyRef, inject, Provider, Service, signal } from '@angular/core';
import { Alarm } from '../app/data/alarm.model';
import { AlarmList, Backend, ConfirmResult, ConnectionState } from '../app/data/backend';
import { Reading } from '../app/data/reading.model';
import { Room, RoomState } from '../app/data/room.model';
import { Session } from '../app/data/session.model';
import { confirm } from './alarm-rules';
import { DemoAlarm, DemoRoom, secondsPerStep, Warehouse } from './warehouse';

export const timesFaster = 20;
export const demoDoor = 4;

const pastAlarmsShown = 100;
const oneDay = 24 * 60 * 60 * 1000;

/** The whole system in one browser tab. Loading the page again starts over. */
@Service()
export class DemoBackend extends Backend {
  readonly warehouse = new Warehouse(new Date());

  private readonly user = signal<Session | null>({ email: 'maria@example.com' });
  readonly loggedInAs = this.user.asReadonly();

  private readonly clock = signal(this.warehouse.now);
  /** Changes with every step and with everything a visitor does to the warehouse. */
  readonly time = this.clock.asReadonly();

  private readonly state = signal<ConnectionState>('closed');
  readonly connection = this.state.asReadonly();

  private readonly roomListeners = new Set<(roomId: number) => void>();
  private readonly alarmListeners = new Set<(alarmId: number) => void>();

  constructor() {
    super();
    this.warehouse.onRoomChanged = (id) => this.tell(this.roomListeners, id);
    this.warehouse.onAlarmChanged = (id) => this.tell(this.alarmListeners, id);

    // The time in the demo is counted in steps, so it only slows down when the browser
    // holds back the timers of a tab in the background.
    const steps = setInterval(
      () => this.change(() => this.warehouse.step()),
      (secondsPerStep * 1000) / timesFaster,
    );
    inject(DestroyRef).onDestroy(() => clearInterval(steps));
  }

  openDoor(): void {
    this.change(() => this.warehouse.openDoor(demoDoor));
  }

  closeDoor(): void {
    this.change(() => this.warehouse.closeDoor(demoDoor));
  }

  cutConnection(): void {
    this.change(() => this.warehouse.cutConnection());
  }

  connectAgain(): void {
    this.change(() => this.warehouse.connectAgain());
  }

  now(): Date {
    return this.warehouse.now;
  }

  session(): Promise<Session | null> {
    return Promise.resolve(this.user());
  }

  login(email: string): Promise<Session | null> {
    this.user.set({ email });
    return this.session();
  }

  logout(): Promise<void> {
    this.user.set(null);
    return Promise.resolve();
  }

  rooms(): Promise<Room[]> {
    return Promise.resolve(this.warehouse.rooms.map(roomAnswer));
  }

  room(id: number): Promise<Room | null> {
    const room = this.warehouse.room(id);
    return Promise.resolve(room ? roomAnswer(room) : null);
  }

  readings(roomId: number, after?: Date): Promise<Reading[]> {
    const from = Math.max(this.now().getTime() - oneDay, after?.getTime() ?? 0);
    const readings = this.warehouse.room(roomId)?.readings ?? [];
    return Promise.resolve(readings.filter((reading) => reading.measuredAt.getTime() > from));
  }

  alarms(list: AlarmList): Promise<Alarm[]> {
    const alarms = this.warehouse.alarms
      .map(alarmAnswer)
      .filter((alarm) => (alarm.endedAt && alarm.confirmedAt ? 'past' : 'open') === list)
      .sort(
        (one, other) => other.startedAt.getTime() - one.startedAt.getTime() || other.id - one.id,
      );
    return Promise.resolve(list === 'past' ? alarms.slice(0, pastAlarmsShown) : alarms);
  }

  confirmAlarm(id: number, note: string): Promise<ConfirmResult> {
    const alarm = this.warehouse.alarms.find((each) => each.id === id);
    if (!alarm) {
      return Promise.resolve({ ok: false, reason: 'notFound' });
    }

    const reason = confirm(alarm.raised, this.user()?.email ?? '', note, this.now());
    if (reason) {
      return Promise.resolve({ ok: false, reason });
    }
    this.change(() => this.tell(this.alarmListeners, id));
    return Promise.resolve({ ok: true, alarm: alarmAnswer(alarm) });
  }

  connect(): Promise<void> {
    this.state.set('connected');
    return Promise.resolve();
  }

  disconnect(): Promise<void> {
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

  private change(what: () => void): void {
    what();
    // A new object, because a signal tells nobody when it gets the one it has.
    this.clock.set(new Date(this.warehouse.now));
  }

  private tell(listeners: Set<(id: number) => void>, id: number): void {
    if (this.state() === 'connected') {
      listeners.forEach((listener) => listener(id));
    }
  }
}

export function provideDemoBackend(): Provider {
  return { provide: Backend, useExisting: DemoBackend };
}

function roomAnswer(room: DemoRoom): Room {
  const { rules } = room;
  return {
    id: room.id,
    name: room.name,
    lowestAllowed: rules.lowestAllowed,
    highestAllowed: rules.highestAllowed,
    currentTemperature: rules.currentTemperature,
    latestReadingAt: rules.latestReadingAt,
    state: roomState(room),
  };
}

function roomState({ rules }: DemoRoom): RoomState {
  if (rules.currentTemperature === null || rules.openAlarm('noData')) {
    return 'noData';
  }
  if (rules.openAlarm('temperature')) {
    return 'alarm';
  }
  return rules.allows(rules.currentTemperature) ? 'normal' : 'outsideLimits';
}

function alarmAnswer({ id, room, raised }: DemoAlarm): Alarm {
  return { id, roomId: room.id, roomName: room.name, ...raised };
}
