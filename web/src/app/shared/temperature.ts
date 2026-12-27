import { Component, computed, input } from '@angular/core';
import { temperature } from './format';

/**
 * A temperature in the heavy, narrow cut. The font size of the element sets how big.
 * Where the unit stands elsewhere, `--unit: none` leaves it out.
 */
@Component({
  selector: 'app-temperature',
  template: `
    @if (text(); as text) {
      {{ text }}<small>°C</small>
    } @else {
      <span class="none"><span>No reading yet</span></span>
    }
  `,
  styles: `
    :host {
      display: block;
      font-size: 2.5rem;
      font-weight: 700;
      font-stretch: 84%;
      line-height: 1;
      white-space: nowrap;
    }

    small {
      display: var(--unit, inline);
      margin-left: 0.2em;
      font-size: 0.45em;
      font-weight: 600;
      font-stretch: 90%;
    }

    // The words take the height of the number, so nothing moves when the first reading comes.
    .none {
      display: flex;
      align-items: center;
      height: 1em;
      color: var(--ink-2);

      span {
        flex: 1;
        font-size: max(0.3em, 0.8125rem);
        font-weight: 600;
        font-stretch: 88%;
        letter-spacing: 0;
        line-height: 1.15;
        white-space: normal;
      }
    }
  `,
})
export class Temperature {
  readonly value = input.required<number | null>();

  protected readonly text = computed(() => {
    const value = this.value();
    return value === null ? null : temperature(value);
  });
}
