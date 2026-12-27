import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { LoadProblem } from './load-problem';

@Component({
  imports: [LoadProblem],
  template: `<app-load-problem (again)="tries = tries + 1"
    >Could not load the rooms.</app-load-problem
  >`,
})
class Host {
  tries = 0;
}

describe('LoadProblem', () => {
  it('says what went wrong, to screen readers too', async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();

    const problem = (fixture.nativeElement as HTMLElement).querySelector('[role="alert"]');
    expect(problem?.textContent).toContain('Could not load the rooms.');
  });

  it('offers to try again', async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();

    const button = (fixture.nativeElement as HTMLElement).querySelector('button');
    button?.click();

    expect(button?.textContent.trim()).toBe('Try again');
    expect(fixture.componentInstance.tries).toBe(1);
  });
});
