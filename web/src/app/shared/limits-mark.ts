import { Component, computed, input } from '@angular/core';
import { RoomState } from '../data/room.model';
import { temperature } from './format';

// The allowed range sits between 30% and 70% of the track in every room,
// so the same place means the same thing for Dairy and for Frozen fish.
const bandStart = 30;
const bandEnd = 70;

export function pointerPosition(value: number, lowest: number, highest: number): number {
  const position = bandStart + ((value - lowest) / (highest - lowest)) * (bandEnd - bandStart);
  return Math.min(97, Math.max(3, position));
}

@Component({
  selector: 'app-limits-mark',
  host: {
    'aria-hidden': 'true',
    '[attr.data-state]': 'state()',
    '[class.small]': 'small()',
  },
  template: `
    <div class="track">
      <span class="band"></span>
      @if (position() !== null) {
        <span class="pointer" [style.left.%]="position()"></span>
      }
    </div>
    @if (!small()) {
      <div class="limits">
        <span>{{ lowestText() }}</span>
        <span>{{ highestText() }}</span>
      </div>
    }
  `,
  styleUrl: './limits-mark.scss',
})
export class LimitsMark {
  readonly lowest = input.required<number>();
  readonly highest = input.required<number>();
  readonly temperature = input.required<number | null>();
  readonly state = input.required<RoomState>();
  readonly small = input(false);

  protected readonly position = computed(() => {
    const value = this.temperature();
    return value === null ? null : pointerPosition(value, this.lowest(), this.highest());
  });
  protected readonly lowestText = computed(() => temperature(this.lowest()));
  protected readonly highestText = computed(() => temperature(this.highest()));
}
