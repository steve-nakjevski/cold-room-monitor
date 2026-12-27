import { Component } from '@angular/core';

/** The printed strip on top of every screen. What stands next to the name is up to the screen. */
@Component({
  selector: 'app-top-bar',
  template: `
    <header>
      <span class="brand">Cold Room Monitor</span>
      <ng-content />
    </header>
  `,
  styles: `
    header {
      display: flex;
      align-items: center;
      gap: 32px;
      min-height: 56px;
      padding: 0 24px;
      border-bottom: 3px solid var(--kraft);
      background: var(--shell);
      color: var(--on-shell);
    }

    .brand {
      font-size: 1.25rem;
      font-weight: 800;
      font-stretch: 72%;
      letter-spacing: 0.03em;
      text-transform: uppercase;
      white-space: nowrap;
    }

    @media (max-width: 700px) {
      header {
        padding: 0 16px;
      }
    }
  `,
})
export class TopBar {}
