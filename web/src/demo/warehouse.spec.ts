import { Warehouse } from './warehouse';

const start = new Date('2026-12-28T14:32:10Z');
const hour = 60;

/** Random numbers that are the same in every run. */
function seeded(seed: number): () => number {
  let state = seed;
  return () => (state = (state * 48271) % 2147483647) / 2147483647;
}

function pass(warehouse: Warehouse, minutes: number): void {
  for (let step = 0; step < minutes * 6; step++) {
    warehouse.step();
  }
}

describe.each([1, 22, 333, 4444])('The warehouse with random numbers from %i', (seed) => {
  let warehouse: Warehouse;

  beforeEach(() => (warehouse = new Warehouse(start, seeded(seed))));

  function newAlarms(): { roomId: number; type: string; ended: boolean }[] {
    return warehouse.alarms
      .slice(1)
      .map(({ room, raised }) => ({ roomId: room.id, type: raised.type, ended: !!raised.endedAt }));
  }

  it('starts with 24 hours of readings in 12 normal rooms', () => {
    expect(warehouse.now).toEqual(start);
    expect(warehouse.rooms.length).toBe(12);
    for (const { readings, rules } of warehouse.rooms) {
      expect(readings.length).toBe(24 * 360);
      expect(readings.at(-1)!.measuredAt).toEqual(start);
      expect(rules.allows(rules.currentTemperature!)).toBe(true);
    }
  });

  it('starts with one older alarm that is over and confirmed', () => {
    expect(warehouse.alarms.length).toBe(1);

    const { raised } = warehouse.alarms[0];
    expect(raised.type).toBe('temperature');
    expect(raised.endedAt!.getTime()).toBeGreaterThan(raised.startedAt.getTime());
    expect(raised.confirmedAt!.getTime()).toBeGreaterThan(raised.endedAt!.getTime());
    expect(raised.confirmedBy).toBe('jonas@example.com');
    expect(raised.note).toBeTruthy();
  });

  it('raises no alarm by itself', () => {
    pass(warehouse, 12 * hour);

    expect(newAlarms()).toEqual([]);
  });

  it('moves 10 seconds with every step and keeps the readings of 24 hours', () => {
    warehouse.step();

    expect(warehouse.now).toEqual(new Date('2026-12-28T14:32:20Z'));
    expect(warehouse.rooms[0].readings.length).toBe(24 * 360);
    expect(warehouse.rooms[0].readings.at(-1)!.measuredAt).toEqual(warehouse.now);
  });

  it('warms up behind an open door and raises exactly one alarm', () => {
    warehouse.openDoor(4);

    pass(warehouse, 4);
    expect(warehouse.room(4)!.rules.currentTemperature).toBeGreaterThan(3);
    expect(newAlarms()).toEqual([]);

    pass(warehouse, 10);
    expect(newAlarms()).toEqual([{ roomId: 4, type: 'temperature', ended: false }]);

    pass(warehouse, 2 * hour);
    expect(newAlarms().length).toBe(1);
  });

  it('raises no alarm when the door is open for a short time', () => {
    warehouse.openDoor(4);
    pass(warehouse, 4);
    warehouse.closeDoor(4);
    pass(warehouse, hour);

    expect(newAlarms()).toEqual([]);
  });

  it('cools down behind a closed door, which ends the alarm', () => {
    warehouse.openDoor(4);
    pass(warehouse, 30);
    warehouse.closeDoor(4);
    pass(warehouse, 8);

    expect(newAlarms()).toEqual([{ roomId: 4, type: 'temperature', ended: true }]);
  });

  it('has no data from any room 5 minutes after the connection was cut', () => {
    warehouse.cutConnection();

    pass(warehouse, 4);
    expect(newAlarms()).toEqual([]);

    pass(warehouse, 1);
    expect(newAlarms()).toEqual(
      warehouse.rooms.map((room) => ({ roomId: room.id, type: 'noData', ended: false })),
    );
    expect(warehouse.rooms[0].readings.at(-1)!.measuredAt).toEqual(start);
  });

  it('delivers every saved reading when the connection is back', () => {
    warehouse.cutConnection();
    pass(warehouse, 20);
    warehouse.connectAgain();
    warehouse.step();

    expect(newAlarms().length).toBe(12);
    expect(newAlarms().every((alarm) => alarm.ended)).toBe(true);
    for (const { readings } of warehouse.rooms) {
      const times = readings.map((reading) => reading.measuredAt.getTime());
      expect(times.length).toBe(24 * 360);
      expect(times.every((time, index) => index === 0 || time - times[index - 1] === 10_000)).toBe(
        true,
      );
    }
  });

  it('raises the alarm of a warm room later when the connection was cut meanwhile', () => {
    warehouse.cutConnection();
    warehouse.openDoor(4);
    pass(warehouse, 20);
    expect(newAlarms().some((alarm) => alarm.type === 'temperature')).toBe(false);

    warehouse.connectAgain();
    warehouse.step();

    const late = warehouse.alarms.find(({ room, raised }) => room.id === 4 && !raised.endedAt)!;
    expect(late.raised.type).toBe('temperature');
    expect(late.raised.startedAt.getTime()).toBeLessThan(warehouse.now.getTime() - 5 * 60_000);
  });
});

describe('The warehouse', () => {
  it('tells which rooms and alarms changed', () => {
    const warehouse = new Warehouse(start, seeded(1));
    const heard: string[] = [];
    warehouse.onRoomChanged = (id) => heard.push(`room ${id}`);
    warehouse.onAlarmChanged = (id) => heard.push(`alarm ${id}`);

    warehouse.step();
    expect(heard).toEqual(warehouse.rooms.map((room) => `room ${room.id}`));

    heard.length = 0;
    warehouse.cutConnection();
    pass(warehouse, 4);
    expect(heard).toEqual([]);

    pass(warehouse, 2);
    expect(heard).toEqual(warehouse.rooms.flatMap(({ id }) => [`alarm ${id + 1}`, `room ${id}`]));
  });
});
