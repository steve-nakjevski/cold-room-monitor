import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Auth } from '../data/auth';
import { Alarm } from '../data/alarm.model';
import { Backend, NoAnswerError, NotLoggedInError } from '../data/backend';
import { holdClock, pass, releaseClock } from '../testing/clock';
import { FakeBackend } from '../testing/fake-backend';
import { settle } from '../testing/settle';
import { Shell } from './shell';

@Component({ template: 'A page' })
class Blank {}

describe('Shell', () => {
  let backend: FakeBackend;
  let harness: RouterTestingHarness;
  let loader: HarnessLoader;
  let page: HTMLElement;

  beforeEach(async () => {
    backend = new FakeBackend();
    TestBed.configureTestingModule({
      providers: [
        { provide: Backend, useValue: backend },
        provideRouter([
          { path: 'login', component: Blank },
          {
            path: '',
            component: Shell,
            children: [
              { path: '', component: Blank },
              { path: 'rooms/:id', component: Blank },
              { path: 'alarms', component: Blank },
            ],
          },
        ]),
      ],
    });
    await TestBed.inject(Auth).load();
    backend.calls.length = 0;
  });

  afterEach(releaseClock);

  async function open(url: string): Promise<void> {
    harness = await RouterTestingHarness.create(url);
    await harness.fixture.whenStable();
    loader = TestbedHarnessEnvironment.loader(harness.fixture);
    page = harness.fixture.nativeElement as HTMLElement;
  }

  async function logOut(): Promise<void> {
    await (await loader.getHarness(MatButtonHarness.with({ text: /Log out/ }))).click();
    await settle(harness.fixture);
  }

  function link(text: string): HTMLAnchorElement | undefined {
    return Array.from(page.querySelectorAll<HTMLAnchorElement>('nav a')).find((a) =>
      a.textContent.includes(text),
    );
  }

  it('shows who is logged in and the page inside', async () => {
    await open('/');

    expect(page.querySelector('header')?.textContent).toContain('maria@example.com');
    expect(page.querySelector('main')?.textContent).toContain('A page');
  });

  it('links to the rooms and the alarms', async () => {
    await open('/');

    expect(link('Rooms')?.getAttribute('href')).toBe('/');
    expect(link('Alarms')?.getAttribute('href')).toBe('/alarms');
  });

  it.each([
    ['/', 'Rooms'],
    ['/rooms/4', 'Rooms'],
    ['/alarms', 'Alarms'],
  ])('marks at %s that the user is under %s', async (url, current) => {
    await open(url);

    const marked = Array.from(page.querySelectorAll('nav a[aria-current="page"]'));

    expect(marked).toHaveLength(1);
    expect(marked[0].textContent).toContain(current);
  });

  it('logs out: closes the live connection, then tells the server, then shows the login page', async () => {
    await open('/');
    backend.calls.length = 0;

    await logOut();

    expect(backend.calls).toEqual(['disconnect', 'logout']);
    expect(TestBed.inject(Router).url).toBe('/login');
  });

  it('says so when logging out did not work, and stays', async () => {
    await open('/');
    backend.failure = new NoAnswerError();

    await logOut();

    expect(page.querySelector('[role="alert"]')?.textContent).toContain(
      'Could not log out. Try again.',
    );
    expect(TestBed.inject(Router).url).toBe('/');
    expect(page.querySelector('header')?.textContent).toContain('maria@example.com');
  });

  it('takes the message away when the next try works', async () => {
    await open('/');
    backend.failure = new NoAnswerError();
    await logOut();
    backend.failure = null;

    await logOut();

    expect(TestBed.inject(Router).url).toBe('/login');
  });

  describe('open alarms', () => {
    function alarm(id: number): Alarm {
      return {
        id,
        roomId: 4,
        roomName: 'Fish',
        type: 'temperature',
        startedAt: new Date(2026, 11, 27, 14, 22),
        endedAt: null,
        confirmedAt: null,
        confirmedBy: null,
        note: null,
      };
    }

    function alarmsLink(): string {
      return link('Alarms')?.textContent.replace(/\s+/g, ' ').trim() ?? '';
    }

    it('are counted next to the link', async () => {
      backend.openAlarms = [alarm(1), alarm(2)];

      await open('/');

      expect(alarmsLink()).toBe('Alarms 2 open');
    });

    it('leave the link alone when there are none', async () => {
      await open('/');

      expect(alarmsLink()).toBe('Alarms');
    });

    it('leave the link alone when the server did not answer', async () => {
      backend.failure = new NoAnswerError();

      await open('/');

      expect(alarmsLink()).toBe('Alarms');
    });

    it('are counted again when an alarm changes', async () => {
      backend.openAlarms = [alarm(1)];
      await open('/');
      holdClock();

      backend.openAlarms = [alarm(1), alarm(2)];
      backend.emitAlarmChanged(2);
      await pass(harness.fixture, 1000);

      expect(alarmsLink()).toBe('Alarms 2 open');
    });

    it('are counted again when the connection is back', async () => {
      backend.openAlarms = [alarm(1)];
      await open('/');
      holdClock();

      backend.dropConnection();
      backend.openAlarms = [];
      await pass(harness.fixture, 1000);

      expect(alarmsLink()).toBe('Alarms');
    });

    it('lead to the login page when the server says nobody is logged in', async () => {
      backend.failure = new NotLoggedInError();

      await open('/');
      await settle(harness.fixture);

      expect(TestBed.inject(Router).url).toBe('/login');
    });
  });

  describe('live connection', () => {
    function bar(): string {
      return page.querySelector('[role="status"]')?.textContent.replace(/\s+/g, ' ').trim() ?? '';
    }

    it('is not mentioned while it is open', async () => {
      await open('/');

      expect(page.querySelector('[role="status"]')).not.toBeNull();
      expect(bar()).toBe('');
    });

    it('is reported as lost at once, with the time of the last update', async () => {
      await open('/');
      holdClock();

      backend.dropConnection();
      await pass(harness.fixture, 0);

      expect(bar()).toBe(
        'Live connection lost. These numbers may be old. Last update 14:32:10. Trying to connect again.',
      );
    });

    it('is not mentioned any more when it is back and the count is fresh', async () => {
      await open('/');
      holdClock();
      backend.dropConnection();
      await pass(harness.fixture, 0);

      await pass(harness.fixture, 1000);

      expect(backend.connection()).toBe('connected');
      expect(bar()).toBe('');
    });
  });
});
