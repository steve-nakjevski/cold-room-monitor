import cases from '../../../tests/alarm-cases.json';
import { confirm, RaisedAlarm, RoomRules } from './alarm-rules';

// The same file the C# rules are tested with. Times in it are minutes:seconds from the start.
interface Case {
  name: string;
  room: { lowest: number; highest: number };
  steps: { at: string; measured?: string; reading?: number; check?: boolean; refused?: boolean }[];
  expect: {
    currentTemperature: number | null;
    alarms: { type: string; startedAt: string; endedAt: string | null }[];
  };
}

const start = Date.UTC(2026, 0, 1);

function at(text: string): Date {
  const [minutes, seconds] = text.split(':').map(Number);
  return new Date(start + (minutes * 60 + seconds) * 1000);
}

describe('The shared alarm cases', () => {
  it('are all here', () => {
    expect(cases.length).toBeGreaterThanOrEqual(33);
  });

  it.each(cases as Case[])('$name', ({ room, steps, expect: expected }) => {
    const rules = new RoomRules(room.lowest, room.highest, at('00:00'));

    for (const step of steps) {
      if (step.check) {
        rules.checkSilence(at(step.at));
      } else {
        const reading = { measuredAt: at(step.measured ?? step.at), temperature: step.reading! };
        expect(rules.record(reading, at(step.at))).toBe(!step.refused);
      }
    }

    expect(rules.currentTemperature).toBe(expected.currentTemperature);
    expect(
      rules.alarms
        .map(({ type, startedAt, endedAt }) => ({ type, startedAt, endedAt }))
        .sort((one, other) => one.startedAt.getTime() - other.startedAt.getTime()),
    ).toEqual(
      expected.alarms.map((alarm) => ({
        type: alarm.type,
        startedAt: at(alarm.startedAt),
        endedAt: alarm.endedAt && at(alarm.endedAt),
      })),
    );
  });
});

describe('Confirming an alarm', () => {
  function anAlarm(): RaisedAlarm {
    return {
      type: 'temperature',
      startedAt: at('10:00'),
      endedAt: null,
      confirmedAt: null,
      confirmedBy: null,
      note: null,
    };
  }

  it('keeps the time, the name and the note', () => {
    const alarm = anAlarm();

    expect(confirm(alarm, 'maria@example.com', ' Closed the door. ', at('12:00'))).toBeNull();

    expect(alarm).toEqual({
      ...anAlarm(),
      confirmedAt: at('12:00'),
      confirmedBy: 'maria@example.com',
      note: 'Closed the door.',
    });
  });

  it.each([
    ['noteMissing', ''],
    ['noteMissing', '   '],
    ['noteTooLong', 'a'.repeat(501)],
  ])('is refused as %s', (reason, note) => {
    const alarm = anAlarm();

    expect(confirm(alarm, 'maria@example.com', note, at('12:00'))).toBe(reason);

    expect(alarm).toEqual(anAlarm());
  });

  it('accepts a note of 500 characters', () => {
    expect(confirm(anAlarm(), 'maria@example.com', 'a'.repeat(500), at('12:00'))).toBeNull();
  });

  it('works only once', () => {
    const alarm = anAlarm();
    confirm(alarm, 'maria@example.com', 'Closed the door.', at('12:00'));

    expect(confirm(alarm, 'jonas@example.com', 'Moved the stock.', at('13:00'))).toBe(
      'alreadyConfirmed',
    );
    expect(alarm.confirmedBy).toBe('maria@example.com');
    expect(alarm.note).toBe('Closed the door.');
  });
});
