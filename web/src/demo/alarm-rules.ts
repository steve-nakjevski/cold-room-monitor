import { AlarmType } from '../app/data/alarm.model';
import { ConfirmRefusal } from '../app/data/backend';
import { Reading } from '../app/data/reading.model';

// The alarm rules of src/ColdRoom.Domain once more, for the demo without a server.
// Both are tested with tests/alarm-cases.json.

const minute = 60_000;
const outsideBeforeAlarm = 10 * minute;
const silenceBeforeAlarm = 5 * minute;
const allowedAhead = minute;
const longestNote = 500;

export interface RaisedAlarm {
  type: AlarmType;
  startedAt: Date;
  endedAt: Date | null;
  confirmedAt: Date | null;
  confirmedBy: string | null;
  note: string | null;
}

export class RoomRules {
  readonly alarms: RaisedAlarm[] = [];
  currentTemperature: number | null = null;
  latestReadingAt: Date | null = null;
  private outsideSince: Date | null = null;

  constructor(
    readonly lowestAllowed: number,
    readonly highestAllowed: number,
    private readonly createdAt: Date,
  ) {}

  /** False when the reading is refused because it was measured in the future. */
  record({ measuredAt, temperature }: Reading, now: Date): boolean {
    if (between(now, measuredAt) > allowedAhead) {
      return false;
    }

    const previous = this.latestReadingAt;
    if (previous && measuredAt <= previous) {
      return true;
    }

    const afterGap = previous !== null && between(previous, measuredAt) >= silenceBeforeAlarm;
    this.latestReadingAt = measuredAt;
    this.currentTemperature = temperature;

    if (this.allows(temperature)) {
      this.outsideSince = null;
      this.end('temperature', measuredAt);
    } else {
      if (!this.outsideSince || afterGap) {
        this.outsideSince = measuredAt;
      }
      if (between(this.outsideSince, measuredAt) >= outsideBeforeAlarm) {
        this.start('temperature', later(this.outsideSince, outsideBeforeAlarm));
      }
    }

    if (between(measuredAt, now) < silenceBeforeAlarm) {
      this.end('noData', now);
    }
    return true;
  }

  checkSilence(now: Date): void {
    const lastHeard = this.latestReadingAt ?? this.createdAt;
    if (between(lastHeard, now) >= silenceBeforeAlarm) {
      this.start('noData', later(lastHeard, silenceBeforeAlarm));
    }
  }

  allows(temperature: number): boolean {
    return temperature >= this.lowestAllowed && temperature <= this.highestAllowed;
  }

  openAlarm(type: AlarmType): RaisedAlarm | undefined {
    return this.alarms.find((alarm) => alarm.type === type && !alarm.endedAt);
  }

  private start(type: AlarmType, startedAt: Date): void {
    if (!this.openAlarm(type)) {
      this.alarms.push({
        type,
        startedAt,
        endedAt: null,
        confirmedAt: null,
        confirmedBy: null,
        note: null,
      });
    }
  }

  private end(type: AlarmType, endedAt: Date): void {
    const alarm = this.openAlarm(type);
    if (alarm) {
      alarm.endedAt = endedAt;
    }
  }
}

/** Null when the alarm is confirmed, otherwise the reason why not. */
export function confirm(
  alarm: RaisedAlarm,
  by: string,
  note: string,
  now: Date,
): ConfirmRefusal | null {
  const text = note.trim();
  if (alarm.confirmedAt) {
    return 'alreadyConfirmed';
  }
  if (!text) {
    return 'noteMissing';
  }
  if (text.length > longestNote) {
    return 'noteTooLong';
  }

  alarm.confirmedAt = now;
  alarm.confirmedBy = by;
  alarm.note = text;
  return null;
}

function between(from: Date, to: Date): number {
  return to.getTime() - from.getTime();
}

function later(time: Date, milliseconds: number): Date {
  return new Date(time.getTime() + milliseconds);
}
