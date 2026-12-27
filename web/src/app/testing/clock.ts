import { ComponentFixture } from '@angular/core/testing';
import { vi } from 'vitest';

/** From here on the test moves the clock by hand, so nothing waits a real second. */
export function holdClock(): void {
  vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
}

export function releaseClock(): void {
  vi.useRealTimers();
}

/** Moves the held clock, then lets the screen follow. */
export async function pass(
  fixture: ComponentFixture<unknown>,
  milliseconds: number,
): Promise<void> {
  await vi.advanceTimersByTimeAsync(milliseconds);

  // Angular draws on a timer as well, and one drawing can ask for the next. A timer set
  // while the held clock moves is due a millisecond later, so each round moves it by one.
  for (let round = 0; round < 20 && !fixture.isStable(); round++) {
    await vi.advanceTimersByTimeAsync(1);
  }
  await fixture.whenStable();
}
