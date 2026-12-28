import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Reading } from '../data/reading.model';
import { stubWidth } from '../testing/size';
import { TemperatureChart } from './temperature-chart';

describe('TemperatureChart', () => {
  let fixture: ComponentFixture<TemperatureChart>;
  let chart: HTMLElement;

  afterEach(() => vi.unstubAllGlobals());

  function reading(hour: number, minute: number, temperature: number): Reading {
    return { measuredAt: new Date(2026, 11, 27, hour, minute), temperature };
  }

  function yesterday(hour: number, minute: number, temperature: number): Reading {
    return { measuredAt: new Date(2026, 11, 26, hour, minute), temperature };
  }

  async function draw(readings: Reading[], width = 856): Promise<void> {
    stubWidth(width);
    fixture = TestBed.createComponent(TemperatureChart);
    fixture.componentRef.setInput('readings', readings);
    fixture.componentRef.setInput('lowestAllowed', -1);
    fixture.componentRef.setInput('highestAllowed', 3);
    fixture.componentRef.setInput('until', new Date(2026, 11, 27, 14, 32, 10));
    await fixture.whenStable();
    chart = fixture.nativeElement as HTMLElement;
  }

  function texts(selector: string): string[] {
    return Array.from(chart.querySelectorAll(selector)).map((text) => text.textContent.trim());
  }

  function number(element: Element | null, name: string): number {
    return Number(element?.getAttribute(name));
  }

  const morning = [
    reading(3, 10, 1.2),
    reading(3, 14, 0.5),
    reading(3, 18, 1.4),
    reading(14, 28, 5.9),
    reading(14, 32, 6.8),
  ];

  it('names both limits in words on their lines', async () => {
    await draw(morning);

    expect(texts('.limit-label')).toEqual([
      'Highest allowed 3.0 °C',
      'Lowest allowed \u22121.0 °C',
    ]);
  });

  it('draws the band exactly between the two limit lines', async () => {
    await draw(morning);

    const [highest, lowest] = Array.from(chart.querySelectorAll('.limit'));
    const band = chart.querySelector('.band');
    expect(number(band, 'y')).toBeCloseTo(number(highest, 'y1'));
    expect(number(band, 'y') + number(band, 'height')).toBeCloseTo(number(lowest, 'y1'));
    expect(number(band, 'height')).toBeGreaterThan(0);
  });

  it('draws the band from edge to edge, wider than the plot', async () => {
    await draw(morning);

    const band = chart.querySelector('.band');
    expect(number(band, 'x')).toBe(0);
    expect(number(band, 'width')).toBe(856);
  });

  it('puts the mark at the newest reading', async () => {
    await draw(morning);
    expect(chart.querySelector('.mark')).toBeNull();

    fixture.componentRef.setInput('mark', 'alarm');
    await fixture.whenStable();

    const mark = chart.querySelector<HTMLElement>('.mark');
    const [two, four, six, eight] = Array.from(chart.querySelectorAll('.grid'))
      .slice(2)
      .map((line) => number(line, 'y1'));
    const edge = number(chart.querySelector('.grid'), 'x2');
    expect(two).toBeGreaterThan(four);
    expect(parseFloat(mark?.style.top ?? '')).toBeCloseTo(six + (eight - six) * 0.4);
    expect(parseFloat(mark?.style.left ?? '')).toBeCloseTo(edge, 0);
  });

  it('writes the temperatures and the hours on the axes', async () => {
    await draw(morning);

    expect(texts('.temperature-tick')).toEqual(['\u22122', '0', '2', '4', '6', '8']);
    expect(texts('.hour-tick')).toEqual([
      '15:00',
      '18:00',
      '21:00',
      '00:00',
      '03:00',
      '06:00',
      '09:00',
      '12:00',
    ]);
  });

  it('leaves out a temperature that the line of a limit would cross', async () => {
    await draw([reading(14, 30, 1.2), reading(14, 32, -1.4)]);

    expect(texts('.temperature-tick')).toEqual(['\u22122', '0', '1', '2', '4']);
  });

  it('writes fewer hours when it is narrow', async () => {
    await draw(morning, 311);

    expect(texts('.hour-tick')).toEqual(['18:00', '00:00', '06:00', '12:00']);
  });

  it('gives the lowest and the highest value and the gap in one sentence each', async () => {
    await draw(morning);

    expect(chart.querySelector('p')?.textContent.trim()).toBe(
      'Lowest 0.5 °C at 03:14. Highest 6.8 °C at 14:32. No readings from 03:18 to 14:28.',
    );
  });

  it('gives the day of a reading and of a gap from yesterday', async () => {
    await draw([
      yesterday(22, 10, 0.5),
      yesterday(22, 14, 6.8),
      reading(3, 0, 1.2),
      reading(3, 4, 1.4),
    ]);

    expect(chart.querySelector('p')?.textContent.trim()).toBe(
      'Lowest 0.5 °C at 26 Dec 22:10. Highest 6.8 °C at 26 Dec 22:14. No readings from 26 Dec 22:14 to 03:00.',
    );
  });

  it('gives the day of the longest gap when it was yesterday', async () => {
    await draw([
      yesterday(16, 0, 1),
      yesterday(20, 0, 1),
      yesterday(21, 0, 1),
      yesterday(22, 0, 1),
      yesterday(23, 0, 1),
    ]);

    expect(chart.querySelector('p')?.textContent).toContain(
      'the longest from 26 Dec 16:00 to 26 Dec 20:00.',
    );
  });

  it('gives a screen reader the same sentences', async () => {
    await draw(morning);

    const drawing = chart.querySelector('svg');
    expect(drawing?.getAttribute('role')).toBe('img');
    expect(drawing?.getAttribute('aria-label')).toBe(
      'Temperature in the last 24 hours. Lowest 0.5 °C at 03:14. Highest 6.8 °C at 14:32. No readings from 03:18 to 14:28.',
    );
  });

  it('counts the gaps when there are many and names the longest', async () => {
    await draw([
      reading(1, 0, 1),
      reading(2, 0, 1),
      reading(3, 0, 1),
      reading(5, 30, 1),
      reading(6, 0, 1),
    ]);

    expect(chart.querySelector('p')?.textContent).toContain(
      'No readings for 5 minutes or more 4 times, the longest from 03:00 to 05:30.',
    );
  });

  it('shades a gap and keeps a short one wide enough to see', async () => {
    await draw([reading(3, 0, 1), reading(3, 5, 1)], 311);

    expect(chart.querySelectorAll('.gap')).toHaveLength(1);
    expect(number(chart.querySelector('.gap'), 'width')).toBe(3);
  });

  it('draws the line once inside and once outside the limits', async () => {
    await draw(morning);

    const inside = chart.querySelector('.line.inside');
    const outside = chart.querySelector('.line.outside');
    expect(inside?.getAttribute('d')).toMatch(/^M[^M]+ZM[^M]+Z$/);
    expect(outside?.getAttribute('d')).toBe(inside?.getAttribute('d'));
    expect(inside?.getAttribute('clip-path')).not.toBe(outside?.getAttribute('clip-path'));
  });

  it('still shows a reading that is a little ahead of the clock of this computer', async () => {
    await draw([reading(14, 32, 1.1), reading(14, 33, 7.2)]);

    expect(chart.querySelector('p')?.textContent).toContain('Highest 7.2 °C at 14:33.');
  });

  it('says so when there are no readings', async () => {
    await draw([]);

    expect(chart.textContent.trim()).toBe('No readings in the last 24 hours.');
    expect(chart.querySelector('svg')).toBeNull();
  });
});
