import {
  afterNextRender,
  Component,
  computed,
  DestroyRef,
  ElementRef,
  inject,
  input,
  signal,
} from '@angular/core';
import { Reading } from '../data/reading.model';
import { temperature, time, timeOrDay } from '../shared/format';
import { Icon, IconName } from '../shared/icon';
import { onPhone } from '../shared/phone';
import { hourTicks, temperatureAxis } from './chart-axes';
import { ChartColumns, chartColumns, Column, Gap } from './chart-columns';

const day = 24 * 60 * 60 * 1000;
// Room around the plot for the numbers on the axes, and for the mark at the right.
const desktop = { height: 440, left: 76, right: 24, top: 10, bottom: 36 };
const smallScreen = { height: 268, left: 40, right: 18, top: 10, bottom: 36 };
const narrowestGap = 3;
// Closer to the line of a limit, a number on the axis could not be read.
const nearLimit = 9;
// Half of the line. A reading exactly on a limit is allowed and keeps the normal colour.
const overlap = 1;

/** The last 24 hours of one room, with the allowed band behind the line, from edge to edge. */
@Component({
  selector: 'app-temperature-chart',
  imports: [Icon],
  templateUrl: './temperature-chart.html',
  styleUrl: './temperature-chart.scss',
})
export class TemperatureChart {
  /** Oldest first. */
  readonly readings = input.required<readonly Reading[]>();
  readonly lowestAllowed = input.required<number>();
  readonly highestAllowed = input.required<number>();
  /** The right edge of the chart. */
  readonly until = input.required<Date>();
  /** The icon at the newest reading, for a room that is outside its limits. */
  readonly mark = input<IconName | null>(null);

  protected readonly overlap = overlap;
  protected readonly temperature = temperature;
  protected readonly width = signal(0);
  protected readonly phone = onPhone();
  protected readonly plot = computed(() => {
    const { height, left, right, top, bottom } = this.phone() ? smallScreen : desktop;
    return {
      left,
      top,
      right: this.width() - right,
      bottom: height - bottom,
      width: Math.max(1, this.width() - left - right),
      height: height - top - bottom,
    };
  });

  private readonly span = computed(() => {
    // The clock of this computer may be behind the clock that dated the newest reading.
    const newest = this.readings().at(-1)?.measuredAt.getTime() ?? 0;
    const end = Math.max(this.until().getTime(), newest);
    return { from: new Date(end - day), to: new Date(end) };
  });
  private readonly columns = computed(() =>
    chartColumns(this.readings(), this.span().from, this.span().to, this.plot().width),
  );
  private readonly axis = computed(() => {
    const { lowest, highest } = this.columns();
    return temperatureAxis(
      Math.min(this.lowestAllowed(), lowest?.temperature ?? Infinity),
      Math.max(this.highestAllowed(), highest?.temperature ?? -Infinity),
    );
  });

  protected readonly summary = computed(() => summary(this.columns(), this.until()));

  protected readonly temperatureTicks = computed(() =>
    this.axis()
      .ticks.map((value) => ({
        y: this.y(value),
        text: temperature(value).replace('.0', ''),
        onBand: value > this.lowestAllowed() && value < this.highestAllowed(),
      }))
      .filter(({ y }) => {
        const { top, bottom } = this.limits();
        return Math.abs(y - top) > nearLimit && Math.abs(y - bottom) > nearLimit;
      }),
  );
  protected readonly hours = computed(() => {
    const { from, to } = this.span();
    return hourTicks(from, to, this.plot().width < 500 ? 6 : 3).map((at) => ({
      x: this.x(at),
      text: time(at),
    }));
  });
  protected readonly limits = computed(() => {
    const top = this.y(this.highestAllowed());
    const bottom = this.y(this.lowestAllowed());
    return { top, bottom, height: bottom - top };
  });
  protected readonly inside = computed(() => {
    const { top, height } = this.limits();
    return { top: top - overlap, height: height + 2 * overlap };
  });
  protected readonly outside = computed(() => {
    const above = this.limits().top - overlap;
    const below = this.limits().bottom + overlap;
    return { above: above - this.plot().top, below, belowHeight: this.plot().bottom - below };
  });
  protected readonly gaps = computed(() =>
    this.columns().gaps.map((gap) => ({
      x: this.x(gap.from),
      width: Math.max(narrowestGap, this.x(gap.to) - this.x(gap.from)),
    })),
  );
  protected readonly newest = computed(() => {
    const newest = this.readings().at(-1);
    return newest && { x: this.x(newest.measuredAt), y: this.y(newest.temperature) };
  });
  protected readonly line = computed(() =>
    this.columns()
      .pieces.map((piece) => this.outline(piece))
      .join(''),
  );

  constructor() {
    const element = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    const destroyed = inject(DestroyRef);
    afterNextRender(() => {
      const sizes = new ResizeObserver(([entry]) =>
        this.width.set(Math.floor(entry.contentRect.width)),
      );
      sizes.observe(element);
      destroyed.onDestroy(() => sizes.disconnect());
    });
  }

  private x(at: Date): number {
    const { from } = this.span();
    return this.plot().left + ((at.getTime() - from.getTime()) / day) * this.plot().width;
  }

  private y(value: number): number {
    const { lowest, highest } = this.axis();
    return this.plot().top + ((highest - value) / (highest - lowest)) * this.plot().height;
  }

  /** Along the highest values and back along the lowest. */
  private outline(piece: Column[]): string {
    const point = (x: number, value: number): string =>
      `${this.plot().left + x + 0.5},${this.y(value).toFixed(1)}`;
    const there = piece.map((column) => point(column.x, column.highest));
    const back = piece.map((column) => point(column.x, column.lowest)).reverse();
    return `M${[...there, ...back].join('L')}Z`;
  }
}

function summary({ lowest, highest, gaps }: ChartColumns, now: Date): string | null {
  if (!lowest || !highest) {
    return null;
  }
  const sentences = [
    `Lowest ${temperature(lowest.temperature)} °C at ${timeOrDay(lowest.measuredAt, now)}.`,
    `Highest ${temperature(highest.temperature)} °C at ${timeOrDay(highest.measuredAt, now)}.`,
  ];
  if (gaps.length > 3) {
    const longest = gaps.reduce((longer, gap) => (length(gap) > length(longer) ? gap : longer));
    sentences.push(
      `No readings for 5 minutes or more ${gaps.length} times, the longest ${spoken(longest, now)}.`,
    );
  } else if (gaps.length > 0) {
    sentences.push(`No readings ${gaps.map((gap) => spoken(gap, now)).join(' and ')}.`);
  }
  return sentences.join(' ');
}

function length(gap: Gap): number {
  return gap.to.getTime() - gap.from.getTime();
}

function spoken(gap: Gap, now: Date): string {
  return `from ${timeOrDay(gap.from, now)} to ${timeOrDay(gap.to, now)}`;
}
