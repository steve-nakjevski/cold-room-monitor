import { Reading } from '../data/reading.model';

const gapFrom = 5 * 60 * 1000;

/** The lowest and the highest temperature measured in one pixel column. */
export interface Column {
  x: number;
  lowest: number;
  highest: number;
}

export interface Gap {
  from: Date;
  to: Date;
}

export interface ChartColumns {
  /** One list of columns for each unbroken piece of the line. */
  pieces: Column[][];
  gaps: Gap[];
  lowest: Reading | null;
  highest: Reading | null;
}

/**
 * Reduces the readings, oldest first, to what the pixels can show. Nothing is averaged,
 * so a door that was open for a minute still shows in a chart of 24 hours.
 */
export function chartColumns(
  readings: readonly Reading[],
  from: Date,
  to: Date,
  width: number,
): ChartColumns {
  const start = from.getTime();
  const end = to.getTime();
  const chart: ChartColumns = { pieces: [], gaps: [], lowest: null, highest: null };

  let piece: Column[] = [];
  let previous: Date | null = null;

  for (const reading of readings) {
    const { measuredAt, temperature } = reading;
    const time = measuredAt.getTime();
    if (time < start || time > end) {
      continue;
    }

    const afterGap = previous !== null && time - previous.getTime() >= gapFrom;
    if (previous && afterGap) {
      chart.gaps.push({ from: previous, to: measuredAt });
    }
    if (!previous || afterGap) {
      piece = [];
      chart.pieces.push(piece);
    }
    previous = measuredAt;

    const x = Math.min(width - 1, Math.floor(((time - start) / (end - start)) * width));
    const column = piece.at(-1);
    if (column?.x === x) {
      column.lowest = Math.min(column.lowest, temperature);
      column.highest = Math.max(column.highest, temperature);
    } else {
      piece.push({ x, lowest: temperature, highest: temperature });
    }

    if (!chart.lowest || temperature < chart.lowest.temperature) {
      chart.lowest = reading;
    }
    if (!chart.highest || temperature > chart.highest.temperature) {
      chart.highest = reading;
    }
  }

  return chart;
}
