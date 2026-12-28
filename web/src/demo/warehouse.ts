import { Reading } from '../app/data/reading.model';
import { confirm, RaisedAlarm, RoomRules } from './alarm-rules';

export const secondsPerStep = 10;

const stepsPerMinute = 60 / secondsPerStep;
const stepsPerDay = 24 * 60 * stepsPerMinute;

// An open door lets in air that is up to 8 degrees warmer. Closed, the room cools down faster
// than it got warm.
const doorWarmsBy = 8;
const warmingPerStep = 0.028;
const coolingPerStep = 0.06;

// The rooms of the seed data and the temperatures of the simulated sensors.
const rooms = [
  { id: 1, name: 'Dairy', lowest: 2, highest: 6, around: 4 },
  { id: 2, name: 'Meat', lowest: 1, highest: 5, around: 3 },
  { id: 3, name: 'Cheese', lowest: 3, highest: 8, around: 5 },
  { id: 4, name: 'Fish', lowest: -1, highest: 3, around: 1 },
  { id: 5, name: 'Poultry', lowest: -1, highest: 2, around: 0.5 },
  { id: 6, name: 'Fruit', lowest: 5, highest: 9, around: 7 },
  { id: 7, name: 'Vegetables', lowest: 8, highest: 12, around: 10 },
  { id: 8, name: 'Bananas', lowest: 10, highest: 14, around: 12 },
  { id: 9, name: 'Frozen vegetables', lowest: -23, highest: -18, around: -20 },
  { id: 10, name: 'Frozen meat', lowest: -25, highest: -18, around: -22 },
  { id: 11, name: 'Ice cream', lowest: -22, highest: -18, around: -19.5 },
  { id: 12, name: 'Frozen fish', lowest: -27, highest: -21, around: -24 },
];

export interface DemoRoom {
  readonly id: number;
  readonly name: string;
  readonly around: number;
  readonly rules: RoomRules;
  /** What reached the server, oldest first. */
  readonly readings: Reading[];
  /** What the collector has not sent yet. */
  saved: Reading[];
  doorOpen: boolean;
  drift: number;
  warmth: number;
}

export interface DemoAlarm {
  readonly id: number;
  readonly room: DemoRoom;
  readonly raised: RaisedAlarm;
}

/** Twelve cold rooms with sensors, a collector and the memory of a server. Time moves by steps. */
export class Warehouse {
  now: Date;
  connected = true;
  readonly rooms: readonly DemoRoom[];
  /** In the order they were raised. */
  readonly alarms: DemoAlarm[] = [];

  onRoomChanged: (roomId: number) => void = () => undefined;
  onAlarmChanged: (alarmId: number) => void = () => undefined;

  constructor(
    start: Date,
    private readonly random: () => number = Math.random,
  ) {
    const opened = new Date(start.getTime() - stepsPerDay * secondsPerStep * 1000);
    this.now = opened;
    this.rooms = rooms.map(({ id, name, lowest, highest, around }) => ({
      id,
      name,
      around,
      rules: new RoomRules(lowest, highest, opened),
      readings: [],
      saved: [],
      doorOpen: false,
      drift: 0,
      warmth: 0,
    }));
    this.liveThroughOneDay();
  }

  room(id: number): DemoRoom | undefined {
    return this.rooms.find((room) => room.id === id);
  }

  step(): void {
    this.now = new Date(this.now.getTime() + secondsPerStep * 1000);
    for (const room of this.rooms) {
      room.saved.push({ measuredAt: this.now, temperature: this.measure(room) });
      this.serve(room);
    }
  }

  openDoor(roomId: number): void {
    this.setDoor(roomId, true);
  }

  closeDoor(roomId: number): void {
    this.setDoor(roomId, false);
  }

  /** Between the collector and the server. The collector goes on reading its sensors. */
  cutConnection(): void {
    this.connected = false;
  }

  /** All saved readings arrive at once, oldest first. */
  connectAgain(): void {
    this.connected = true;
    this.rooms.forEach((room) => this.serve(room));
  }

  private setDoor(roomId: number, open: boolean): void {
    const room = this.room(roomId);
    if (room) {
      room.doorOpen = open;
    }
  }

  private measure(room: DemoRoom): number {
    room.drift = room.drift * 0.9 + (this.random() * 2 - 1) * 0.1;
    room.warmth += room.doorOpen
      ? (doorWarmsBy - room.warmth) * warmingPerStep
      : -room.warmth * coolingPerStep;
    return Math.round((room.around + room.drift + room.warmth) * 10) / 10;
  }

  private serve(room: DemoRoom): void {
    const before = room.rules.alarms.map((alarm) => alarm.endedAt);
    const arrived = this.connected ? room.saved : [];
    if (this.connected) {
      room.saved = [];
    }

    for (const reading of arrived) {
      room.rules.record(reading, this.now);
      room.readings.push(reading);
    }
    room.readings.splice(0, room.readings.length - stepsPerDay);
    room.rules.checkSilence(this.now);

    const changed = room.rules.alarms.filter(
      (alarm, index) => index >= before.length || alarm.endedAt !== before[index],
    );
    changed.forEach((alarm) => this.onAlarmChanged(this.idOf(alarm, room)));
    if (arrived.length > 0 || changed.length > 0) {
      this.onRoomChanged(room.id);
    }
  }

  private idOf(raised: RaisedAlarm, room: DemoRoom): number {
    const known = this.alarms.find((alarm) => alarm.raised === raised);
    if (known) {
      return known.id;
    }
    const id = this.alarms.length + 1;
    this.alarms.push({ id, room, raised });
    return id;
  }

  /** The history: a normal day, except for a delivery that kept one door open for too long. */
  private liveThroughOneDay(): void {
    const delivery = stepsPerDay - 9 * 60 * stepsPerMinute;

    for (let step = 0; step < stepsPerDay; step++) {
      if (step === delivery) {
        this.openDoor(2);
      } else if (step === delivery + 20 * stepsPerMinute) {
        this.closeDoor(2);
      } else if (step === delivery + 40 * stepsPerMinute) {
        this.alarms.forEach(({ raised }) =>
          confirm(
            raised,
            'jonas@example.com',
            'A delivery kept the door open. It is closed now.',
            this.now,
          ),
        );
      }
      this.step();
    }
  }
}
