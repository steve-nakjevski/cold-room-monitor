import { Reading } from '../data/reading.model';
import { chartColumns } from './chart-columns';

const from = new Date(2026, 11, 26, 14, 30);
const to = new Date(2026, 11, 27, 14, 30);

function at(minutes: number, seconds = 0): Date {
  return new Date(from.getTime() + (minutes * 60 + seconds) * 1000);
}

function reading(measuredAt: Date, temperature = 4): Reading {
  return { measuredAt, temperature };
}

/** One reading every ten seconds for 24 hours. */
function fullDay(): Reading[] {
  return Array.from({ length: 8640 }, (_, index) => reading(at(0, index * 10)));
}

describe('chartColumns', () => {
  it('turns 8640 readings into one column per pixel', () => {
    const { pieces, gaps } = chartColumns(fullDay(), from, to, 800);

    expect(pieces).toHaveLength(1);
    expect(pieces[0]).toHaveLength(800);
    expect(pieces[0].map((column) => column.x)).toEqual(Array.from({ length: 800 }, (_, x) => x));
    expect(gaps).toEqual([]);
  });

  it('keeps a spike of one single reading', () => {
    const readings = fullDay();
    readings[4321] = reading(readings[4321].measuredAt, 9.7);

    const { pieces, highest } = chartColumns(readings, from, to, 800);

    const spikes = pieces[0].filter((column) => column.highest === 9.7);
    expect(spikes).toEqual([{ x: 400, lowest: 4, highest: 9.7 }]);
    expect(highest).toEqual(readings[4321]);
  });

  it('keeps the lowest and the highest value of a column', () => {
    const readings = [reading(at(0), 3), reading(at(0, 10), 1.5), reading(at(0, 20), 2)];

    expect(chartColumns(readings, from, to, 800).pieces).toEqual([
      [{ x: 0, lowest: 1.5, highest: 3 }],
    ]);
  });

  it('keeps the line whole over 4 minutes and 59 seconds without readings', () => {
    const { pieces, gaps } = chartColumns([reading(at(60)), reading(at(64, 59))], from, to, 800);

    expect(pieces).toHaveLength(1);
    expect(gaps).toEqual([]);
  });

  it('breaks the line over 5 minutes without readings', () => {
    const { pieces, gaps } = chartColumns([reading(at(60)), reading(at(65))], from, to, 800);

    expect(pieces).toHaveLength(2);
    expect(gaps).toEqual([{ from: at(60), to: at(65) }]);
  });

  it('finds the gap in the readings even when both sides fall into one column', () => {
    const { pieces, gaps } = chartColumns([reading(at(1), 3), reading(at(6), 5)], from, to, 100);

    expect(pieces).toEqual([[{ x: 0, lowest: 3, highest: 3 }], [{ x: 0, lowest: 5, highest: 5 }]]);
    expect(gaps).toHaveLength(1);
  });

  it('has nothing to draw without readings', () => {
    expect(chartColumns([], from, to, 800)).toEqual({
      pieces: [],
      gaps: [],
      lowest: null,
      highest: null,
    });
  });

  it('makes one column of one reading', () => {
    const only = reading(at(720), 4.2);

    expect(chartColumns([only], from, to, 800)).toEqual({
      pieces: [[{ x: 400, lowest: 4.2, highest: 4.2 }]],
      gaps: [],
      lowest: only,
      highest: only,
    });
  });

  it('puts readings on the edges of the window into the first and the last column', () => {
    const { pieces } = chartColumns([reading(from), reading(to)], from, to, 800);

    expect(pieces.flat().map((column) => column.x)).toEqual([0, 799]);
  });

  it('leaves out readings outside the window', () => {
    const readings = [reading(at(-1), -9), reading(at(10)), reading(at(24 * 60 + 1), 30)];

    const { pieces, gaps, lowest, highest } = chartColumns(readings, from, to, 800);

    expect(pieces.flat()).toHaveLength(1);
    expect(gaps).toEqual([]);
    expect(lowest?.temperature).toBe(4);
    expect(highest?.temperature).toBe(4);
  });

  it('names the first time the lowest and the highest value were measured', () => {
    const readings = [reading(at(1), 2), reading(at(2), 5), reading(at(3), 2), reading(at(4), 5)];

    const { lowest, highest } = chartColumns(readings, from, to, 800);

    expect(lowest?.measuredAt).toEqual(at(1));
    expect(highest?.measuredAt).toEqual(at(2));
  });
});
