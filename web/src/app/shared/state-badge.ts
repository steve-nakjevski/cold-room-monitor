import { Component, computed, input } from '@angular/core';
import { RoomState } from '../data/room.model';
import { Icon } from './icon';

export const stateWords: Record<RoomState, string> = {
  normal: 'Normal',
  outsideLimits: 'Outside limits',
  alarm: 'Alarm',
  noData: 'No data',
};

@Component({
  selector: 'app-state-badge',
  imports: [Icon],
  host: { '[attr.data-state]': 'state()' },
  template: `<app-icon [name]="state()" />{{ word() }}`,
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
  readonly state = input.required<RoomState>();

  protected readonly word = computed(() => stateWords[this.state()]);
}
