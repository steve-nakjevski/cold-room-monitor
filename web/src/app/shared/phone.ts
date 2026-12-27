import { BreakpointObserver } from '@angular/cdk/layout';
import { inject, Signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { map } from 'rxjs';

/** True on a screen as narrow as a phone. The styles change at the same width. */
export function onPhone(): Signal<boolean> {
  return toSignal(
    inject(BreakpointObserver)
      .observe('(max-width: 700px)')
      .pipe(map((screen) => screen.matches)),
    { initialValue: false },
  );
}
