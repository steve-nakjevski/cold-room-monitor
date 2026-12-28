import { Component, input } from '@angular/core';

export type IconName =
  | 'normal'
  | 'outsideLimits'
  | 'belowLimits'
  | 'alarm'
  | 'noData'
  | 'connectionLost'
  | 'back'
  | 'temperature'
  | 'rooms'
  | 'logOut';

@Component({
  selector: 'app-icon',
  host: { 'aria-hidden': 'true', '[attr.data-icon]': 'name()' },
  template: `
    <svg
      viewBox="0 0 20 20"
      fill="none"
      stroke="currentColor"
      stroke-width="1.75"
      stroke-linecap="round"
      stroke-linejoin="round"
      [attr.width]="size()"
      [attr.height]="size()"
    >
      @switch (name()) {
        @case ('normal') {
          <circle cx="10" cy="10" r="7.25" />
          <path d="M6.6 10.3l2.3 2.3 4.5-4.9" />
        }
        @case ('outsideLimits') {
          <path d="M3 13.5h14" />
          <path d="M10 17V3.5M6 7.5l4-4 4 4" />
        }
        @case ('belowLimits') {
          <path d="M3 6.5h14" />
          <path d="M10 3v13.5M6 12.5l4 4 4-4" />
        }
        @case ('alarm') {
          <path d="M5 14V9.2a5 5 0 0110 0V14l1.5 1.6h-13z" />
          <path d="M8.4 17.6a1.7 1.7 0 003.2 0" />
        }
        @case ('noData') {
          <circle cx="10" cy="10" r="7.25" stroke-dasharray="2.6 2.6" />
          <path d="M6 14l8-8" />
        }
        @case ('connectionLost') {
          <path d="M3 8.2a10 10 0 0114 0M5.6 11a6.3 6.3 0 018.8 0" />
          <circle cx="10" cy="14.4" r="1" fill="currentColor" />
          <path d="M3.5 3.5l13 13" />
        }
        @case ('back') {
          <path d="M12 4.5L6.5 10l5.5 5.5" />
        }
        @case ('temperature') {
          <path d="M8 4a2 2 0 014 0v6.6a3.6 3.6 0 11-4 0z" />
          <path d="M10 7.5v5.5" />
        }
        @case ('rooms') {
          <rect x="3.5" y="3.5" width="5.2" height="5.2" rx="1" />
          <rect x="11.3" y="3.5" width="5.2" height="5.2" rx="1" />
          <rect x="3.5" y="11.3" width="5.2" height="5.2" rx="1" />
          <rect x="11.3" y="11.3" width="5.2" height="5.2" rx="1" />
        }
        @case ('logOut') {
          <path d="M8 3.5H4.5v13H8M9 10h8M14 6.8l3.2 3.2-3.2 3.2" />
        }
      }
    </svg>
  `,
  styles: `
    :host {
      display: inline-flex;
      flex: none;
    }

    svg {
      display: block;
    }
  `,
})
export class Icon {
  readonly name = input.required<IconName>();
  readonly size = input(20);
}
