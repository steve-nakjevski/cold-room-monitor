import { Component } from '@angular/core';

/** The line on top of every screen. What stands next to the name is up to the screen. */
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
      height: 64px;
      padding: 0 var(--side);
    }

    .brand {
      font-size: 1.0625rem;
      font-weight: 700;
      font-stretch: 112%;
      white-space: nowrap;
    }

    @media (max-width: 700px) {
      header {
        height: 52px;
      }

      .brand {
        font-size: 1rem;
      }
    }
  `,
})
export class TopBar {}
