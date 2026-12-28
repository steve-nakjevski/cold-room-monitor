import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
import { DemoBackend } from './demo-backend';

const start = new Date('2026-12-28T14:32:10Z');

/** Minutes in the demo. Two steps of ten seconds take one real second. */
function pass(minutes: number): Promise<unknown> {
  return vi.advanceTimersByTimeAsync(minutes * 3000);
}

describe('DemoBackend', () => {
  let backend: DemoBackend;

  beforeEach(() => {
    vi.useFakeTimers({ now: start });
    backend = TestBed.inject(DemoBackend);
  });

  afterEach(() => {
    TestBed.resetTestingModule();
    vi.useRealTimers();
  });

  async function states(): Promise<Record<number, string>> {
    return Object.fromEntries((await backend.rooms()).map((room) => [room.id, room.state]));
  }

  it('runs 20 times faster than real time', async () => {
    await vi.advanceTimersByTimeAsync(3000);

    expect(backend.now()).toEqual(new Date('2026-12-28T14:33:10Z'));
    expect(backend.time()).toEqual(backend.now());
  });

  it('starts logged in and accepts any login', async () => {
    expect(await backend.session()).toEqual({ email: 'maria@example.com' });

    await backend.logout();
    expect(await backend.session()).toBeNull();

    expect(await backend.login('anna@example.com')).toEqual({
      email: 'anna@example.com',
    });
    expect(await backend.session()).toEqual({ email: 'anna@example.com' });
  });

  it('keeps nothing in the browser', async () => {
    await backend.login('anna@example.com');
    await backend.confirmAlarm(1, 'A note.');

    expect(window.localStorage.length).toBe(0); // eslint-disable-line no-restricted-properties
    expect(window.sessionStorage.length).toBe(0); // eslint-disable-line no-restricted-properties
    expect(document.cookie).toBe('');
  });

  it('lists the rooms the way the server does', async () => {
    const rooms = await backend.rooms();

    expect(rooms.map((room) => room.id)).toEqual([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12]);
    expect(rooms[3]).toEqual({
      id: 4,
      name: 'Fish',
      lowestAllowed: -1,
      highestAllowed: 3,
      currentTemperature: expect.any(Number),
      latestReadingAt: start,
      state: 'normal',
    });
    expect(await backend.room(4)).toEqual(rooms[3]);
    expect(await backend.room(13)).toBeNull();
  });

  it('shows a room outside its limits first and in alarm 10 minutes later', async () => {
    backend.openDoor();

    await pass(4);
    expect((await states())[4]).toBe('outsideLimits');

    await pass(10);
    expect((await states())[4]).toBe('alarm');
  });

  it('shows no data rather than an alarm when both are true', async () => {
    backend.openDoor();
    await pass(15);
    backend.cutConnection();
    await pass(6);

    expect(await states()).toEqual(
      Object.fromEntries(Array.from({ length: 12 }, (_, index) => [index + 1, 'noData'])),
    );
    expect((await backend.alarms('open')).length).toBe(13);
  });

  it('gives the readings of 24 hours, or only the later ones', async () => {
    const all = await backend.readings(4);
    expect(all.length).toBe(24 * 360);
    expect(all.at(-1)!.measuredAt).toEqual(start);

    await pass(1);
    const later = await backend.readings(4, start);
    expect(later.length).toBe(6);
    expect(later[0].measuredAt).toEqual(new Date('2026-12-28T14:32:20Z'));

    expect(await backend.readings(13)).toEqual([]);
  });

  it('gives no reading that is older than 24 hours', async () => {
    backend.cutConnection();
    await pass(60);

    expect((await backend.readings(4)).length).toBe(23 * 360);
  });

  it('starts with one past alarm and no open one', async () => {
    expect(await backend.alarms('open')).toEqual([]);

    const past = await backend.alarms('past');
    expect(past.length).toBe(1);
    expect(past[0]).toMatchObject({ roomId: 2, roomName: 'Meat', type: 'temperature' });
    expect(past[0].confirmedBy).toBe('jonas@example.com');
  });

  it('keeps an alarm in the open list until it is over and confirmed', async () => {
    backend.openDoor();
    await pass(15);

    const [alarm] = await backend.alarms('open');
    const result = await backend.confirmAlarm(alarm.id, ' Closing the door. ');
    expect(result).toEqual({
      ok: true,
      alarm: {
        ...alarm,
        confirmedAt: backend.now(),
        confirmedBy: 'maria@example.com',
        note: 'Closing the door.',
      },
    });
    expect((await backend.alarms('open')).length).toBe(1);

    backend.closeDoor();
    await pass(8);
    expect(await backend.alarms('open')).toEqual([]);
    expect((await backend.alarms('past')).map((past) => past.id)).toEqual([alarm.id, 1]);
  });

  it('lists the newest alarm first', async () => {
    backend.cutConnection();
    await pass(6);

    const open = await backend.alarms('open');
    expect(open.map((alarm) => alarm.roomId)).toEqual([12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1]);
  });

  it('refuses a confirmation like the server', async () => {
    backend.cutConnection();
    await pass(6);
    const [alarm] = await backend.alarms('open');

    expect(await backend.confirmAlarm(99, 'A note.')).toEqual({ ok: false, reason: 'notFound' });
    expect(await backend.confirmAlarm(alarm.id, ' ')).toEqual({ ok: false, reason: 'noteMissing' });

    await backend.confirmAlarm(alarm.id, 'A note.');
    expect(await backend.confirmAlarm(alarm.id, 'Another.')).toEqual({
      ok: false,
      reason: 'alreadyConfirmed',
    });
  });

  it('sends live messages only while somebody is connected', async () => {
    const rooms: number[] = [];
    const alarms: number[] = [];
    const stop = backend.onRoomChanged((id) => rooms.push(id));
    backend.onAlarmChanged((id) => alarms.push(id));

    await pass(1);
    expect(backend.connection()).toBe('closed');
    expect(rooms).toEqual([]);

    await backend.connect();
    expect(backend.connection()).toBe('connected');
    await vi.advanceTimersByTimeAsync(500);
    expect(rooms).toEqual([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12]);

    stop();
    backend.openDoor();
    await pass(15);
    const [alarm] = await backend.alarms('open');
    expect(rooms.length).toBe(12);
    expect(alarms).toEqual([alarm.id]);

    await backend.confirmAlarm(alarm.id, 'A note.');
    expect(alarms).toEqual([alarm.id, alarm.id]);

    await backend.disconnect();
    expect(backend.connection()).toBe('closed');
  });
});
