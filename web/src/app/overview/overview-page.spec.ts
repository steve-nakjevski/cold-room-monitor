import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Auth } from '../data/auth';
import { Backend, NoAnswerError, NotLoggedInError } from '../data/backend';
import { holdClock, pass, releaseClock } from '../testing/clock';
import { FakeBackend } from '../testing/fake-backend';
import { aRoom } from '../testing/samples';
import { settle } from '../testing/settle';
import { OverviewPage } from './overview-page';

@Component({ template: '' })
class Blank {}

describe('OverviewPage', () => {
  let backend: FakeBackend;
  let harness: RouterTestingHarness;
  let page: HTMLElement;

  const dairy = aRoom();
  const fish = aRoom({
    id: 4,
    name: 'Fish',
    lowestAllowed: -1,
    highestAllowed: 3,
    currentTemperature: 6.8,
    state: 'alarm',
  });
  const fruit = aRoom({
    id: 6,
    name: 'Fruit',
    lowestAllowed: 5,
    highestAllowed: 9,
    currentTemperature: 9.4,
    state: 'outsideLimits',
  });
  const frozen = aRoom({
    id: 9,
    name: 'Frozen vegetables',
    lowestAllowed: -23,
    highestAllowed: -18,
    currentTemperature: -20.5,
    latestReadingAt: new Date(2026, 11, 27, 14, 19, 40),
    state: 'noData',
  });

  beforeEach(async () => {
    backend = new FakeBackend();
    backend.roomList = [dairy, fish, fruit, frozen];
    TestBed.configureTestingModule({
      providers: [
        { provide: Backend, useValue: backend },
        provideRouter([
          { path: '', component: OverviewPage },
          { path: 'rooms/:id', component: Blank },
          { path: 'login', component: Blank },
        ]),
      ],
    });
    await TestBed.inject(Auth).load();
  });

  afterEach(() => {
    releaseClock();
    vi.unstubAllGlobals();
  });

  async function open(): Promise<void> {
    harness = await RouterTestingHarness.create('/');
    page = harness.fixture.nativeElement as HTMLElement;
    await harness.fixture.whenStable();
  }

  function words(element: Element | null | undefined): string {
    return element?.textContent.replace(/\s+/g, ' ').trim() ?? '';
  }

  function cells(): HTMLAnchorElement[] {
    return Array.from(page.querySelectorAll<HTMLAnchorElement>('.rooms a'));
  }

  function cell(name: string): HTMLAnchorElement | undefined {
    return cells().find((link) => words(link).includes(name));
  }

  function links(): HTMLAnchorElement[] {
    return Array.from(page.querySelectorAll<HTMLAnchorElement>('.attention a'));
  }

  it('shows every room with its number, name, temperature and last reading', async () => {
    await open();

    expect(cells().map((link) => words(link.querySelector('.name')))).toEqual([
      '1 Dairy',
      '4 Fish',
      '6 Fruit',
      '9 Frozen vegetables',
    ]);
    expect(words(cell('Fish'))).toContain('6.8°C');
    expect(words(cell('Fish'))).toContain('Last reading 14:32:10');
    expect(words(cell('Frozen'))).toContain('−20.5°C');
    expect(words(cell('Frozen'))).toContain('Last reading 14:19:40');
  });

  it.each([
    ['Dairy', 'normal', 'Normal'],
    ['Fruit', 'outsideLimits', 'Outside limits'],
    ['Fish', 'alarm', 'Alarm'],
    ['Frozen', 'noData', 'No data'],
  ])('tells the state of %s with a word and an icon', async (name, state, word) => {
    await open();

    const badge = cell(name)?.querySelector('app-state-badge');
    expect(words(badge)).toBe(word);
    expect(badge?.querySelector('app-icon')?.getAttribute('data-icon')).toBe(state);
  });

  it('opens the room from its cell', async () => {
    await open();

    cell('Fish')?.click();
    await harness.fixture.whenStable();

    expect(TestBed.inject(Router).url).toBe('/rooms/4');
  });

  it('reads a room to a screen reader in one sentence', async () => {
    await open();

    expect(cell('Fish')?.getAttribute('aria-label')).toBe(
      'Room 4, Fish, 6.8 degrees, Alarm, allowed minus 1.0 to 3.0, last reading 14:32:10',
    );
  });

  it('says so when a room has never sent a reading', async () => {
    backend.roomList = [
      aRoom({ currentTemperature: null, latestReadingAt: null, state: 'noData' }),
    ];

    await open();

    expect(words(cell('Dairy'))).toContain('No reading yet');
    expect(words(cell('Dairy'))).not.toContain('Last reading');
    expect(cell('Dairy')?.getAttribute('aria-label')).toBe(
      'Room 1, Dairy, no reading yet, No data, allowed 2.0 to 6.0',
    );
  });

  it('shows the day of a last reading that is not from today', async () => {
    backend.roomList = [
      aRoom({ latestReadingAt: new Date(2026, 11, 25, 9, 5, 30), state: 'noData' }),
    ];

    await open();

    expect(words(cell('Dairy'))).toContain('Last reading 25 Dec 09:05');
  });

  it('marks each room on the band, with its limits', async () => {
    await open();

    const mark = cell('Fish')?.querySelector('app-room-mark');
    expect(mark?.getAttribute('data-side')).toBe('warm');
    expect(mark?.querySelector('app-icon')?.getAttribute('data-icon')).toBe('alarm');
    const limits = [...(mark?.querySelectorAll('.limit') ?? [])].map((limit) => limit.textContent);
    expect(limits).toEqual(['3.0', '\u22121.0']);
  });

  it('writes the allowed range next to the temperature only in a room outside its limits', async () => {
    await open();

    const ranges = cells().map((link) => link.querySelector('.range')?.textContent.trim());
    expect(ranges).toEqual([undefined, '\u22121.0 to 3.0', '5.0 to 9.0', undefined]);
  });

  it('points the arrow down everywhere for a room that is too cold', async () => {
    backend.roomList = [dairy, { ...fruit, currentTemperature: 4.6 }];

    await open();

    const icons = Array.from(page.querySelectorAll('[data-icon="belowLimits"]'));
    expect(
      icons.map((icon) => icon.parentElement?.closest('app-state-badge, .disc, .attention')),
    ).toEqual([
      page.querySelector('.attention'),
      cell('Fruit')?.querySelector('.disc'),
      cell('Fruit')?.querySelector('app-state-badge'),
    ]);
    expect(page.querySelector('[data-icon="outsideLimits"]')).toBeNull();
  });

  describe('the heading', () => {
    it('counts the rooms that need attention and links to them, alarms first', async () => {
      await open();

      expect(words(page.querySelector('h1'))).toBe('3 of 4 rooms need attention');
      expect(links().map((link) => words(link))).toEqual(['Fish', 'Frozen vegetables', 'Fruit']);
      expect(links().map((link) => link.getAttribute('href'))).toEqual([
        '/rooms/4',
        '/rooms/9',
        '/rooms/6',
      ]);
    });

    it('names the state of each of them for a screen reader', async () => {
      await open();

      expect(links().map((link) => link.getAttribute('aria-label'))).toEqual([
        'Room 4, Fish, Alarm',
        'Room 9, Frozen vegetables, No data',
        'Room 6, Fruit, Outside limits',
      ]);
      expect(
        links().map((link) => link.querySelector('app-icon')?.getAttribute('data-icon')),
      ).toEqual(['alarm', 'noData', 'outsideLimits']);
    });

    it('uses the singular for one room', async () => {
      backend.roomList = [dairy, fish];

      await open();

      expect(words(page.querySelector('h1'))).toBe('1 of 2 rooms needs attention');
    });

    it('says that all rooms are normal when they are', async () => {
      backend.roomList = [dairy, aRoom({ id: 2, name: 'Meat' })];

      await open();

      expect(words(page.querySelector('h1'))).toBe('All 2 rooms are normal.');
      expect(page.querySelector('.attention')).toBeNull();
    });

    it('shows when the list was loaded', async () => {
      await open();

      expect(words(page.querySelector('.updated'))).toBe('Updated 14:32:10');
    });
  });

  describe('before and without rooms', () => {
    it('shows that it is loading', async () => {
      backend.hold();
      harness = await RouterTestingHarness.create('/');
      page = harness.fixture.nativeElement as HTMLElement;
      await new Promise((resolve) => setTimeout(resolve));

      expect(page.querySelector('[aria-busy="true"]')).not.toBeNull();
      expect(words(page.querySelector('.visually-hidden'))).toBe('Loading the rooms');
      expect(words(page.querySelector('h1'))).toBe('Rooms');
      expect(cells()).toHaveLength(0);

      backend.release();
      await harness.fixture.whenStable();

      expect(page.querySelector('[aria-busy="true"]')).toBeNull();
      expect(cells()).toHaveLength(4);
    });

    it('says so when there are no rooms', async () => {
      backend.roomList = [];

      await open();

      expect(words(page)).toContain('No rooms yet.');
      expect(words(page.querySelector('h1'))).toBe('Rooms');
    });

    it('says so when the server did not answer, and loads on "Try again"', async () => {
      backend.failure = new NoAnswerError();
      await open();

      expect(words(page.querySelector('[role="alert"]'))).toContain('Could not load the rooms.');
      expect(words(page.querySelector('h1'))).toBe('Rooms');
      expect(cells()).toHaveLength(0);

      backend.failure = null;
      page.querySelector<HTMLButtonElement>('[role="alert"] button')?.click();
      await settle(harness.fixture);

      expect(page.querySelector('[role="alert"]')).toBeNull();
      expect(cells()).toHaveLength(4);
    });

    it('shows the login page when the server says nobody is logged in', async () => {
      backend.failure = new NotLoggedInError();

      await open();
      await settle(harness.fixture);

      expect(TestBed.inject(Router).url).toBe('/login');
    });
  });

  describe('live', () => {
    const cooled = { ...fish, currentTemperature: 2.9, state: 'normal' as const };

    it('loads the rooms again when a room changes', async () => {
      await open();
      holdClock();

      backend.roomList = [dairy, cooled, fruit, frozen];
      backend.clock = new Date(2026, 11, 27, 14, 32, 20);
      backend.emitRoomChanged(4);
      await pass(harness.fixture, 1000);

      expect(words(cell('Fish'))).toContain('2.9°C');
      expect(words(cell('Fish')?.querySelector('app-state-badge'))).toBe('Normal');
      expect(words(page.querySelector('.updated'))).toBe('Updated 14:32:20');
    });

    it('keeps the rooms on the screen while it loads them again', async () => {
      await open();
      holdClock();

      backend.roomList = [dairy, cooled, fruit, frozen];
      backend.hold();
      backend.emitRoomChanged(4);
      await vi.advanceTimersByTimeAsync(1020);

      expect(backend.count('rooms')).toBe(2);
      expect(page.querySelector('[aria-busy="true"]')).toBeNull();
      expect(words(cell('Fish'))).toContain('6.8°C');

      backend.release();
      await pass(harness.fixture, 0);

      expect(words(cell('Fish'))).toContain('2.9°C');
    });

    it('loads the rooms again when the connection is back', async () => {
      await open();
      holdClock();

      backend.dropConnection();
      backend.roomList = [dairy, cooled, fruit, frozen];
      await pass(harness.fixture, 1000);

      expect(backend.connection()).toBe('connected');
      expect(words(cell('Fish'))).toContain('2.9°C');
    });
  });
});
