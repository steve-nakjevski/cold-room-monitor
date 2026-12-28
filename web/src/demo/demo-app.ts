import { Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { DemoBar } from './demo-bar';

/** The same screens as in the real app, below the bar of the demo. */
@Component({
  selector: 'app-root',
  imports: [DemoBar, RouterOutlet],
  template: `
    <app-demo-bar />
    <router-outlet />
  `,
  styles: `
    // The height of the bar, which the overview leaves free.
    @media (min-width: 1100px) {
      :host {
        --above: 52px;
      }
    }
  `,
})
export class DemoApp {}
