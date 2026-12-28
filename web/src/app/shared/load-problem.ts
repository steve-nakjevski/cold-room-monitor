import { Component, output } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { Icon } from './icon';

/** Says that a list could not be loaded. The screen gives the sentence. */
@Component({
  selector: 'app-load-problem',
  imports: [Icon, MatButton],
  template: `
    <div role="alert">
      <p><app-icon name="noData" /><ng-content /></p>
      <button matButton="outlined" type="button" (click)="again.emit()">Try again</button>
    </div>
  `,
  styles: `
    div {
      display: flex;
      flex-direction: column;
      align-items: flex-start;
      gap: 14px;
      padding: 12px 0;
    }

    p {
      display: flex;
      gap: 8px;
      font-weight: 600;
    }
  `,
})
export class LoadProblem {
  readonly again = output();
}
