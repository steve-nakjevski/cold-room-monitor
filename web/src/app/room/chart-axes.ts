export interface TemperatureAxis {
  lowest: number;
  highest: number;
  ticks: number[];
}

const steps = [1, 2, 5, 10, 20, 50];
const mostSteps = 6;
// Space above and below the values, as a part of their range. The labels of the limits need it.
const space = 0.12;

/** An axis from one round number to another that covers both values with some space around. */
export function temperatureAxis(lowest: number, highest: number): TemperatureAxis {
  const around = (highest - lowest) * space;
  const bottom = lowest - around;
  const top = highest + around;
  const step = steps.find((size) => (top - bottom) / size <= mostSteps) ?? steps[steps.length - 1];

  const first = Math.floor(bottom / step);
  const last = Math.ceil(top / step);
  const ticks = Array.from({ length: last - first + 1 }, (_, index) => (first + index) * step);
  return { lowest: first * step, highest: last * step, ticks };
}

/** The full hours of the day that divide by `every`, in the time zone of the browser. */
export function hourTicks(from: Date, to: Date, every: number): Date[] {
  const ticks: Date[] = [];
  for (let hour = 0; ; hour += every) {
    const tick = new Date(from.getFullYear(), from.getMonth(), from.getDate(), hour);
    if (tick > to) {
      return ticks;
    }
    if (tick >= from) {
      ticks.push(tick);
    }
  }
}
