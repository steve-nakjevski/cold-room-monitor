import { TestBed } from '@angular/core/testing';
import { Room, RoomState } from '../data/room.model';
import { aRoom } from '../testing/samples';
import { bandPosition, RoomMark } from './room-mark';

describe('bandPosition', () => {
  it('puts the lowest allowed value at 0 and the highest at 1, for every room', () => {
    expect(bandPosition(-1, -1, 3)).toBe(0);
    expect(bandPosition(3, -1, 3)).toBe(1);
    expect(bandPosition(-23, -23, -18)).toBe(0);
    expect(bandPosition(-18, -23, -18)).toBe(1);
  });

  it('puts the middle of the allowed range in the middle', () => {
    expect(bandPosition(4, 2, 6)).toBe(0.5);
    expect(bandPosition(-20.5, -23, -18)).toBe(0.5);
  });

  it('goes above 1 for a room that is too warm and below 0 for one that is too cold', () => {
    expect(bandPosition(5, -1, 3)).toBe(1.5);
    expect(bandPosition(-3, -1, 3)).toBe(-0.5);
  });
});

describe('RoomMark', () => {
  async function mark(room: Room): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(RoomMark);
    fixture.componentRef.setInput('room', room);
    await fixture.whenStable();
    return fixture.nativeElement;
  }

  function icon(element: HTMLElement): string | null | undefined {
    return element.querySelector('app-icon')?.getAttribute('data-icon');
  }

  function position(element: HTMLElement): string {
    return element.style.getPropertyValue('--at');
  }

  it('is a dot in the band for a normal room', async () => {
    const shown = await mark(aRoom({ currentTemperature: 4 }));

    expect(shown.querySelector('.dot')).not.toBeNull();
    expect(icon(shown)).toBeUndefined();
    expect(shown.querySelector('.line')).toBeNull();
    expect(position(shown)).toBe('0.5');
  });

  it.each<[string, RoomState, number, string, string]>([
    ['too warm', 'alarm', 8, 'alarm', '1.5'],
    ['too warm', 'outsideLimits', 8, 'outsideLimits', '1.5'],
    ['too cold', 'alarm', 0, 'alarm', '-0.5'],
    ['too cold', 'outsideLimits', 0, 'belowLimits', '-0.5'],
  ])(
    'is a round mark with an icon and a line to the band in a room that is %s, state %s',
    async (_, state, currentTemperature, name, at) => {
      const shown = await mark(aRoom({ state, currentTemperature }));

      expect(shown.querySelector('.dot')).toBeNull();
      expect(icon(shown)).toBe(name);
      expect(shown.querySelector('.line')).not.toBeNull();
      expect(position(shown)).toBe(at);
    },
  );

  it.each([8, null])(
    'waits in the middle of the band without data, last temperature %s',
    async (currentTemperature) => {
      const shown = await mark(aRoom({ state: 'noData', currentTemperature }));

      expect(icon(shown)).toBe('noData');
      expect(shown.querySelector('.line')).toBeNull();
      expect(position(shown)).toBe('0.5');
    },
  );

  it('prints the two limits', async () => {
    const shown = await mark(aRoom({ lowestAllowed: -1, highestAllowed: 3 }));

    const limits = Array.from(shown.querySelectorAll('.limit'), (limit) => limit.textContent);
    expect(limits).toEqual(['3.0', '\u22121.0']);
  });

  it('is hidden from screen readers, the same facts are in the text', async () => {
    expect((await mark(aRoom())).getAttribute('aria-hidden')).toBe('true');
  });
});
