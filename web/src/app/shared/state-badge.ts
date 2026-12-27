import { Component, computed, input } from '@angular/core';
import { Room, RoomState } from '../data/room.model';
import { Icon, IconName } from './icon';

export const stateWords: Record<RoomState, string> = {
  normal: 'Normal',
  outsideLimits: 'Outside limits',
  alarm: 'Alarm',
  noData: 'No data',
};

/** The arrow of a room outside its limits points to the side it is on. */
export function stateIcon(room: Room): IconName {
  const { state, currentTemperature, lowestAllowed } = room;
  const tooCold = currentTemperature !== null && currentTemperature < lowestAllowed;
  return state === 'outsideLimits' && tooCold ? 'belowLimits' : state;
}

@Component({
  selector: 'app-state-badge',
  imports: [Icon],
  host: { '[attr.data-state]': 'room().state' },
  template: `<app-icon [name]="icon()" />{{ word() }}`,
  styles: `
    :host {
      display: inline-flex;
      align-items: center;
      gap: 6px;
      font-size: 0.875rem;
      font-weight: 600;
      white-space: nowrap;
      color: var(--ink-2);
    }

    :host([data-state='alarm']) {
      color: var(--alarm);
    }

    :host([data-state='outsideLimits']) {
      color: var(--warn);
    }
  `,
})
export class StateBadge {
  readonly room = input.required<Room>();

  protected readonly icon = computed(() => stateIcon(this.room()));
  protected readonly word = computed(() => stateWords[this.room().state]);
}
