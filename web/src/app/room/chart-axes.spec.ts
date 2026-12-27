import { hourTicks, temperatureAxis } from './chart-axes';

describe('temperatureAxis', () => {
  it('goes from one round number to another, with room around the values', () => {
    expect(temperatureAxis(-1, 6.8)).toEqual({
      lowest: -2,
      highest: 8,
      ticks: [-2, 0, 2, 4, 6, 8],
    });
  });

  it('leaves room when the values are round numbers themselves', () => {
    expect(temperatureAxis(2, 6)).toEqual({
      lowest: 1,
      highest: 7,
      ticks: [1, 2, 3, 4, 5, 6, 7],
    });
  });

  it('works below zero', () => {
    expect(temperatureAxis(-25, -18)).toEqual({
      lowest: -26,
      highest: -16,
      ticks: [-26, -24, -22, -20, -18, -16],
    });
  });

  it.each([
    [-1, 2],
    [-1, 30],
    [-100, 100],
  ])('has a few ticks for values from %s to %s', (lowest, highest) => {
    const axis = temperatureAxis(lowest, highest);

    expect(axis.ticks.length).toBeGreaterThanOrEqual(3);
    expect(axis.ticks.length).toBeLessThanOrEqual(8);
    expect(axis.lowest).toBeLessThan(lowest);
    expect(axis.highest).toBeGreaterThan(highest);
  });
});

describe('hourTicks', () => {
  const from = new Date(2026, 11, 26, 14, 32, 10);
  const to = new Date(2026, 11, 27, 14, 32, 10);

  it('marks every third full hour of the day', () => {
    expect(hourTicks(from, to, 3).map((tick) => tick.getHours())).toEqual([
      15, 18, 21, 0, 3, 6, 9, 12,
    ]);
  });

  it('marks every sixth full hour of the day', () => {
    expect(hourTicks(from, to, 6)).toEqual([
      new Date(2026, 11, 26, 18),
      new Date(2026, 11, 27, 0),
      new Date(2026, 11, 27, 6),
      new Date(2026, 11, 27, 12),
    ]);
  });

  it('marks an hour exactly on the edge', () => {
    const day = hourTicks(new Date(2026, 11, 26, 12), new Date(2026, 11, 27, 12), 6);

    expect(day.map((tick) => tick.getHours())).toEqual([12, 18, 0, 6, 12]);
  });
});
