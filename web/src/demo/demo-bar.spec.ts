import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { vi } from 'vitest';
import { Backend } from '../app/data/backend';
import { DemoBackend } from './demo-backend';
import { DemoBar } from './demo-bar';

describe('DemoBar', () => {
  let backend: DemoBackend;
  let fixture: ComponentFixture<DemoBar>;
  let loader: HarnessLoader;

  beforeEach(async () => {
    vi.useFakeTimers({
      now: new Date(2026, 11, 28, 14, 32, 10),
      toFake: ['setInterval', 'clearInterval', 'Date'],
    });
    TestBed.configureTestingModule({
      providers: [{ provide: Backend, useExisting: DemoBackend }],
    });
    backend = TestBed.inject(DemoBackend);
    fixture = TestBed.createComponent(DemoBar);
    loader = TestbedHarnessEnvironment.loader(fixture);
    await fixture.whenStable();
  });

  afterEach(() => {
    TestBed.resetTestingModule();
    vi.useRealTimers();
  });

  /** Minutes in the demo. */
  async function pass(minutes: number): Promise<void> {
    vi.advanceTimersByTime(minutes * 3000);
    await fixture.whenStable();
  }

  async function press(name: string): Promise<void> {
    await (await loader.getHarness(MatButtonHarness.with({ text: name }))).click();
  }

  async function buttons(): Promise<string[]> {
    const all = await loader.getAllHarnesses(MatButtonHarness);
    return Promise.all(all.map((button) => button.getText()));
  }

  async function confirmAll(): Promise<void> {
    for (const alarm of await backend.alarms('open')) {
      await backend.confirmAlarm(alarm.id, 'A note.');
    }
    await fixture.whenStable();
  }

  function text(selector: string): string {
    const element = fixture.nativeElement as HTMLElement;
    return element.querySelector(selector)!.textContent!.replace(/\s+/g, ' ').trim();
  }

  const next = (): string => text('.next');

  it('says that this is a demo, and what time it is there', async () => {
    expect(text('.note')).toBe(
      'Demo. Invented data, runs only in your browser. 14:32, 20 times faster than real time.',
    );

    await pass(3);
    expect(text('.note')).toContain('14:35');
  });

  it('says what the first button does', async () => {
    expect(await buttons()).toEqual(['Open the door in room 4', 'Cut the connection']);
    expect(next()).toBe('Open the door and room 4 goes into alarm, about 40 seconds later.');
  });

  it('leads through the alarm of room 4', async () => {
    await press('Open the door in room 4');
    expect(await buttons()).toEqual(['Close the door in room 4', 'Cut the connection']);
    expect(next()).toBe(
      'The door in room 4 is open. An alarm starts after 10 minutes outside the limits, about 40 seconds from now.',
    );

    await pass(6);
    expect(next()).toMatch(/outside the limits, about (20|25) seconds from now\.$/);

    await pass(9);
    expect(next()).toBe('Room 4 is in alarm. Open Alarms and confirm it with a note.');

    await confirmAll();
    expect(next()).toBe('The alarm is confirmed. Close the door, and it ends.');

    await press('Close the door in room 4');
    expect(await buttons()).toEqual(['Open the door in room 4', 'Cut the connection']);
    expect(next()).toBe('The door is closed. Room 4 cools down, then the alarm ends.');

    await pass(8);
    expect(next()).toBe('Open the door and room 4 goes into alarm, about 40 seconds later.');
  });

  it('says that an alarm that is over still waits for a confirmation', async () => {
    await press('Open the door in room 4');
    await pass(15);
    await press('Close the door in room 4');
    await pass(8);
    expect(next()).toBe('The alarm of room 4 is over. It stays in Alarms until you confirm it.');

    await confirmAll();
    expect(next()).toBe('Open the door and room 4 goes into alarm, about 40 seconds later.');
  });

  it('leads through a cut connection', async () => {
    await press('Cut the connection');
    expect(await buttons()).toEqual(['Open the door in room 4', 'Connect again']);
    expect(next()).toBe(
      'The sensors no longer reach the server. All rooms show no data after 5 minutes, about 15 seconds from now.',
    );

    await pass(6);
    expect(next()).toBe(
      'No data from any room. The readings are saved at the warehouse until you connect again.',
    );

    await press('Connect again');
    await pass(1);
    expect(await buttons()).toEqual(['Open the door in room 4', 'Cut the connection']);
    expect(next()).toBe(
      'All saved readings arrived, none is missing. The 12 alarms are over and wait in Alarms.',
    );

    await confirmAll();
    expect(next()).toBe('Open the door and room 4 goes into alarm, about 40 seconds later.');
  });

  it('tells a screen reader about every new step, but not about every second', async () => {
    await press('Cut the connection');

    expect(text('[role=status]')).toBe(
      'The sensors no longer reach the server. All rooms show no data after 5 minutes,',
    );
  });

  it('says that any login works', async () => {
    await backend.logout();
    await fixture.whenStable();

    expect(next()).toBe(
      'Any email and password will do. Nothing you type here is checked, sent or kept.',
    );
  });
});
