import { TestBed } from '@angular/core/testing';
import { Room, RoomState } from '../data/room.model';
import { aRoom } from '../testing/samples';
import { StateBadge } from './state-badge';

describe('StateBadge', () => {
  async function badge(room: Room): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(StateBadge);
    fixture.componentRef.setInput('room', room);
    await fixture.whenStable();
    return fixture.nativeElement;
  }

  function icon(element: HTMLElement): string | null | undefined {
    return element.querySelector('app-icon')?.getAttribute('data-icon');
  }

  it.each<[RoomState, string]>([
    ['normal', 'Normal'],
    ['outsideLimits', 'Outside limits'],
    ['alarm', 'Alarm'],
    ['noData', 'No data'],
  ])('shows the state %s as a word and with its own icon', async (state, word) => {
    const shown = await badge(aRoom({ state }));

    expect(shown.textContent?.trim()).toBe(word);
    expect(icon(shown)).toBe(state);
    expect(shown.querySelector('app-icon svg')?.childElementCount).toBeGreaterThan(0);
  });

  it('points the arrow up in a room that is too warm and down in one that is too cold', async () => {
    const warm = await badge(aRoom({ currentTemperature: 6.1, state: 'outsideLimits' }));
    const cold = await badge(aRoom({ currentTemperature: 1.9, state: 'outsideLimits' }));

    expect(icon(warm)).toBe('outsideLimits');
    expect(icon(cold)).toBe('belowLimits');
    expect(cold.textContent?.trim()).toBe('Outside limits');
  });

  it('keeps the bell for an alarm in a cold room', async () => {
    expect(icon(await badge(aRoom({ currentTemperature: 1.9, state: 'alarm' })))).toBe('alarm');
  });

  it('draws a different icon for each of them', async () => {
    const drawings = new Set<string | undefined>();
    for (const room of [
      aRoom(),
      aRoom({ state: 'alarm' }),
      aRoom({ state: 'noData' }),
      aRoom({ currentTemperature: 6.1, state: 'outsideLimits' }),
      aRoom({ currentTemperature: 1.9, state: 'outsideLimits' }),
    ]) {
      drawings.add((await badge(room)).querySelector('app-icon svg')?.innerHTML);
    }

    expect(drawings.size).toBe(5);
  });
});
