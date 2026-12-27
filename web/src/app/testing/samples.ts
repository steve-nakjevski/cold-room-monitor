import { Alarm } from '../data/alarm.model';
import { Room } from '../data/room.model';

/** A normal room with a fresh reading. Each test names only what it is about. */
export function aRoom(different: Partial<Room> = {}): Room {
  return {
    id: 1,
    name: 'Dairy',
    lowestAllowed: 2,
    highestAllowed: 6,
    currentTemperature: 4.1,
    latestReadingAt: new Date(2026, 11, 27, 14, 32, 10),
    state: 'normal',
    ...different,
  };
}

/** A temperature alarm in room 4 that still goes on and that nobody confirmed. */
export function anAlarm(different: Partial<Alarm> = {}): Alarm {
  return {
    id: 1,
    roomId: 4,
    roomName: 'Fish',
    type: 'temperature',
    startedAt: new Date(2026, 11, 27, 14, 22),
    endedAt: null,
    confirmedAt: null,
    confirmedBy: null,
    note: null,
    ...different,
  };
}
