import { TestBed } from '@angular/core/testing';
import { RoomState } from '../data/room.model';
import { StateBadge } from './state-badge';

describe('StateBadge', () => {
  it.each<[RoomState, string]>([
    ['normal', 'Normal'],
    ['outsideLimits', 'Outside limits'],
    ['alarm', 'Alarm'],
    ['noData', 'No data'],
  ])('shows the state %s as a word and with its own icon', async (state, word) => {
    const fixture = TestBed.createComponent(StateBadge);
    fixture.componentRef.setInput('state', state);
    await fixture.whenStable();

    const badge: HTMLElement = fixture.nativeElement;
    expect(badge.textContent?.trim()).toBe(word);
    expect(badge.querySelector('app-icon')?.getAttribute('data-icon')).toBe(state);
    expect(badge.querySelector('app-icon svg')?.childElementCount).toBeGreaterThan(0);
  });

  it('draws a different icon for each state', async () => {
    const drawings = new Set<string>();
    for (const state of ['normal', 'outsideLimits', 'alarm', 'noData']) {
      const fixture = TestBed.createComponent(StateBadge);
      fixture.componentRef.setInput('state', state);
      await fixture.whenStable();
      drawings.add(fixture.nativeElement.querySelector('app-icon svg').innerHTML);
    }

    expect(drawings.size).toBe(4);
  });
});
