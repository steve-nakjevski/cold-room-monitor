import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Auth } from '../data/auth';
import { Backend, NoAnswerError } from '../data/backend';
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
});
