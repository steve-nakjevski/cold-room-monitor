import { ComponentFixture } from '@angular/core/testing';

/** Lets the waiting answers arrive, then the screen follow them. */
export async function settle(fixture: ComponentFixture<unknown>): Promise<void> {
  await new Promise((resolve) => setTimeout(resolve));
  await fixture.whenStable();
}
