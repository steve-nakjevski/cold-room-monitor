import {
  dayAndTime,
  spokenTemperature,
  temperature,
  time,
  timeOrDay,
  timeWithSeconds,
} from './format';

describe('temperature', () => {
  it.each([
    [6.8, '6.8'],
    [4, '4.0'],
    [-1, '\u22121.0'],
    [-18.25, '\u221218.3'],
    [0, '0.0'],
    [-0.04, '0.0'],
  ])('writes %s as %s', (value, text) => {
    expect(temperature(value)).toBe(text);
  });

  it('is spoken with the word minus', () => {
    expect(spokenTemperature(-1)).toBe('minus 1.0');
    expect(spokenTemperature(6.8)).toBe('6.8');
  });
});

describe('times', () => {
  const afternoon = new Date(2026, 11, 27, 14, 32, 10);
  const night = new Date(2026, 11, 27, 3, 4, 5);

  it('uses a 24 hour clock with seconds', () => {
    expect(timeWithSeconds(afternoon)).toBe('14:32:10');
    expect(timeWithSeconds(night)).toBe('03:04:05');
  });

  it('leaves the seconds out where minutes are enough', () => {
    expect(time(afternoon)).toBe('14:32');
    expect(time(night)).toBe('03:04');
  });

  it('says today for a time on the same day', () => {
    expect(dayAndTime(night, afternoon)).toBe('Today 03:04');
  });

  it('gives the day and the month for another day', () => {
    expect(dayAndTime(new Date(2026, 11, 26, 22, 10), afternoon)).toBe('26 Dec 22:10');
    expect(dayAndTime(new Date(2026, 0, 5, 9, 0), afternoon)).toBe('5 Jan 09:00');
  });

  it('adds the year when it is not this year', () => {
    expect(dayAndTime(new Date(2025, 11, 27, 14, 32), afternoon)).toBe('27 Dec 2025 14:32');
  });

  it('leaves the word today out where the time says enough', () => {
    expect(timeOrDay(night, afternoon)).toBe('03:04');
    expect(timeOrDay(night, afternoon, timeWithSeconds)).toBe('03:04:05');
    expect(timeOrDay(new Date(2026, 11, 26, 22, 10, 5), afternoon, timeWithSeconds)).toBe(
      '26 Dec 22:10',
    );
  });
});
