import { Component, computed, input } from '@angular/core';
import { Room } from '../data/room.model';
import { temperature } from '../shared/format';
import { Icon } from '../shared/icon';
import { stateIcon } from '../shared/state-badge';

/**
 * Where a value lies in the allowed range: 0 is the lowest allowed value, 1 the highest.
 * The same place means the same thing for Dairy and for Frozen fish.
 */
export function bandPosition(value: number, lowest: number, highest: number): number {
  return (value - lowest) / (highest - lowest);
}

/** One room on the band. The styles turn the position into a height or, in a row, into a distance. */
@Component({
  selector: 'app-room-mark',
  imports: [Icon],
  host: {
    'aria-hidden': 'true',
    '[attr.data-state]': 'room().state',
    '[attr.data-side]': 'side()',
    '[style.--at]': 'position()',
  },
  template: `
    <span class="limit highest">{{ highest() }}</span>
    <span class="limit lowest">{{ lowest() }}</span>
    @if (side()) {
      <span class="line"></span>
    }
    <span class="mark">
      @if (room().state === 'normal') {
        <span class="dot"></span>
      } @else {
        <span class="disc"><app-icon [name]="icon()" [size]="iconSize()" /></span>
      }
    </span>
  `,
  styleUrl: './room-mark.scss',
})
export class RoomMark {
  readonly room = input.required<Room>();

  protected readonly position = computed(() => {
    const { state, currentTemperature, lowestAllowed, highestAllowed } = this.room();
    // An old temperature says nothing about now, so the mark waits in the middle.
    return state === 'noData' || currentTemperature === null
      ? 0.5
      : bandPosition(currentTemperature, lowestAllowed, highestAllowed);
  });
  protected readonly side = computed(() =>
    this.position() > 1 ? 'warm' : this.position() < 0 ? 'cold' : null,
  );
  protected readonly icon = computed(() => stateIcon(this.room()));
  protected readonly iconSize = computed(() => (this.room().state === 'noData' ? 34 : 24));
  protected readonly highest = computed(() => temperature(this.room().highestAllowed));
  protected readonly lowest = computed(() => temperature(this.room().lowestAllowed));
}
