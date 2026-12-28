import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Auth } from '../data/auth';
import { Backend, NoAnswerError, NotLoggedInError } from '../data/backend';
import { Reading } from '../data/reading.model';
import { holdClock, pass, releaseClock } from '../testing/clock';
import { FakeBackend } from '../testing/fake-backend';
import { anAlarm, aRoom } from '../testing/samples';
import { settle } from '../testing/settle';
import { stubWidth } from '../testing/size';
import { RoomPage } from './room-page';

@Component({ template: '' })
class Blank {}

describe('RoomPage', () => {
  let backend: FakeBackend;
  let harness: RouterTestingHarness;
  let page: HTMLElement;

  const fish = aRoom({
    id: 4,
    name: 'Fish',
    lowestAllowed: -1,
    highestAllowed: 3,
    currentTemperature: 6.8,
    state: 'alarm',
  });

  beforeEach(async () => {
    stubWidth(912);
    backend = new FakeBackend();
    backend.roomList = [fish];
    backend.openAlarms = [anAlarm()];
    backend.readingsByRoom.set(4, [reading(14, 32, 0, 6.7), reading(14, 32, 10, 6.8)]);
    TestBed.configureTestingModule({
      providers: [
        { provide: Backend, useValue: backend },
        provideRouter([
          { path: 'rooms/:id', component: RoomPage },
          { path: 'alarms', component: Blank },
          { path: 'login', component: Blank },
          { path: '', component: Blank },
        ]),
      ],
    });
    await TestBed.inject(Auth).load();
  });

  afterEach(() => {
    releaseClock();
    vi.unstubAllGlobals();
  });

  function reading(hours: number, minutes: number, seconds: number, temperature: number): Reading {
    return { measuredAt: new Date(2026, 11, 27, hours, minutes, seconds), temperature };
  }

  async function open(url = '/rooms/4'): Promise<void> {
    harness = await RouterTestingHarness.create(url);
    page = harness.fixture.nativeElement as HTMLElement;
    await harness.fixture.whenStable();
  }

  function words(element: Element | null | undefined): string {
    return element?.textContent.replace(/\s+/g, ' ').trim() ?? '';
  }

  function fact(name: string): HTMLElement | null {
    const term = Array.from(page.querySelectorAll('dt')).find((each) => words(each) === name);
    return (term?.nextElementSibling as HTMLElement | null | undefined) ?? null;
  }

  function summary(): string {
    return words(page.querySelector('app-temperature-chart p'));
  }

  function link(text: string): HTMLAnchorElement | undefined {
    return Array.from(page.querySelectorAll('a')).find((each) => words(each) === text);
  }

  describe('the facts', () => {
    it('names the room and its state', async () => {
      await open();

      expect(words(page.querySelector('h1'))).toBe('4 Fish');
      expect(words(page.querySelector('app-state-badge'))).toBe('Alarm');
    });

    it('shows the temperature, the limits and the last reading', async () => {
      await open();

      expect(words(page.querySelector('app-temperature'))).toBe('6.8°C');
      expect(words(fact('Allowed'))).toBe('−1.0 to 3.0 °C');
      expect(words(fact('Last reading'))).toBe('14:32:10');
    });

    it('says so when the room has never sent a reading', async () => {
      backend.roomList = [
        { ...fish, currentTemperature: null, latestReadingAt: null, state: 'noData' },
      ];
      backend.openAlarms = [];
      backend.readingsByRoom.clear();

      await open();

      expect(words(page.querySelector('app-temperature'))).toBe('No reading yet');
      expect(fact('Last reading')).toBeNull();
      expect(words(page.querySelector('app-temperature-chart'))).toBe(
        'No readings in the last 24 hours.',
      );
    });

    it('leads back to all rooms', async () => {
      await open();

      expect(link('Rooms')?.getAttribute('href')).toBe('/');
    });
  });

  describe('how far outside the limits', () => {
    function outside(): string | null {
      const sentence = page.querySelector('.how-far');
      return sentence && words(sentence);
    }

    it.each([
      [6.8, '3.8 °C above the highest allowed'],
      [3.1, '0.1 °C above the highest allowed'],
      [-1.4, '0.4 °C below the lowest allowed'],
    ])('says it in words at %d', async (currentTemperature, sentence) => {
      backend.roomList = [{ ...fish, currentTemperature, state: 'outsideLimits' }];

      await open();

      expect(outside()).toBe(sentence);
    });

    it.each([3, 1.2, -1])('says nothing at %d, on or between the limits', async (value) => {
      backend.roomList = [{ ...fish, currentTemperature: value, state: 'normal' }];

      await open();

      expect(outside()).toBeNull();
    });

    it('says nothing about an old temperature', async () => {
      backend.roomList = [{ ...fish, state: 'noData' }];

      await open();

      expect(outside()).toBeNull();
    });
  });

  describe('the mark in the chart', () => {
    it.each([
      ['alarm', 6.8, 'alarm'],
      ['outsideLimits', 6.8, 'outsideLimits'],
      ['outsideLimits', -1.4, 'belowLimits'],
      ['normal', 1.2, undefined],
      ['noData', 6.8, undefined],
    ] as const)('for a room that is %s at %d', async (state, currentTemperature, icon) => {
      backend.roomList = [{ ...fish, state, currentTemperature }];

      await open();

      const mark = page.querySelector('app-temperature-chart app-icon');
      expect(mark?.getAttribute('data-icon')).toBe(icon);
    });
  });

  describe('the alarm', () => {
    it('says since when the room is too warm, and links to the alarms', async () => {
      await open();

      expect(words(fact('Alarm'))).toContain('Too warm since 14:22');
      expect(link('See alarms')?.getAttribute('href')).toBe('/alarms');
    });

    it('says since when the room is too cold', async () => {
      backend.roomList = [{ ...fish, currentTemperature: -2.5 }];

      await open();

      expect(words(fact('Alarm'))).toContain('Too cold since 14:22');
    });

    it('says since when there is no data, with the day when it was not today', async () => {
      backend.roomList = [{ ...fish, state: 'noData' }];
      backend.openAlarms = [anAlarm({ type: 'noData', startedAt: new Date(2026, 11, 26, 22, 10) })];

      await open();

      expect(words(fact('Alarm'))).toContain('No data since 26 Dec 22:10');
    });

    it('lists both alarms of a room that is too warm and went silent', async () => {
      backend.openAlarms = [
        anAlarm({ id: 2, type: 'noData', startedAt: new Date(2026, 11, 27, 14, 30) }),
        anAlarm(),
      ];

      await open();

      expect(words(fact('Alarm'))).toContain('No data since 14:30');
      expect(words(fact('Alarm'))).toContain('Too warm since 14:22');
    });

    it('leaves out alarms of other rooms and alarms that are over', async () => {
      backend.roomList = [{ ...fish, currentTemperature: 2, state: 'normal' }];
      backend.openAlarms = [
        anAlarm({ id: 2, roomId: 5, roomName: 'Poultry' }),
        anAlarm({ endedAt: new Date(2026, 11, 27, 14, 30) }),
      ];

      await open();

      expect(fact('Alarm')).toBeNull();
      expect(link('See alarms')).toBeUndefined();
    });
  });

  describe('before and without a room', () => {
    it('shows that it is loading', async () => {
      backend.hold();
      harness = await RouterTestingHarness.create('/rooms/4');
      page = harness.fixture.nativeElement as HTMLElement;
      await new Promise((resolve) => setTimeout(resolve));

      expect(page.querySelector('[aria-busy="true"]')).not.toBeNull();
      expect(words(page.querySelector('h1'))).toBe('Room 4');

      backend.release();
      await harness.fixture.whenStable();

      expect(page.querySelector('[aria-busy="true"]')).toBeNull();
      expect(words(page.querySelector('h1'))).toBe('4 Fish');
    });

    it.each(['/rooms/99', '/rooms/abc'])('says so when there is no room at %s', async (url) => {
      await open(url);

      expect(words(page)).toContain('There is no room with this number.');
      expect(link('Rooms')?.getAttribute('href')).toBe('/');
      expect(page.querySelector('[role="alert"]')).toBeNull();
    });

    it('says so when the server did not answer, and loads on "Try again"', async () => {
      backend.failure = new NoAnswerError();
      await open();

      const problems = Array.from(page.querySelectorAll('[role="alert"]'));
      expect(problems.map((problem) => words(problem))).toEqual([
        expect.stringContaining('Could not load the room.'),
      ]);

      backend.failure = null;
      page.querySelector<HTMLButtonElement>('[role="alert"] button')?.click();
      await settle(harness.fixture);

      expect(page.querySelector('[role="alert"]')).toBeNull();
      expect(words(page.querySelector('h1'))).toBe('4 Fish');
      expect(summary()).toContain('Highest 6.8 °C');
    });

    it('keeps the facts when only the readings are missing', async () => {
      const answer = vi.spyOn(backend, 'readings').mockRejectedValue(new NoAnswerError());
      await open();

      expect(words(page.querySelector('app-temperature'))).toBe('6.8°C');
      expect(words(page.querySelector('[role="alert"]'))).toContain('Could not load the readings.');

      answer.mockRestore();
      page.querySelector<HTMLButtonElement>('[role="alert"] button')?.click();
      await settle(harness.fixture);

      expect(page.querySelector('[role="alert"]')).toBeNull();
      expect(summary()).toContain('Highest 6.8 °C');
    });

    it('shows the login page when the server says nobody is logged in', async () => {
      backend.failure = new NotLoggedInError();

      await open();
      await settle(harness.fixture);

      expect(TestBed.inject(Router).url).toBe('/login');
    });
  });

  describe('live', () => {
    function readingArrives(next: Reading): void {
      backend.clock = next.measuredAt;
      backend.roomList = [
        { ...fish, currentTemperature: next.temperature, latestReadingAt: next.measuredAt },
      ];
      backend.readingsByRoom.set(4, [...(backend.readingsByRoom.get(4) ?? []), next]);
    }

    it('adds a new reading and asks only for what is new', async () => {
      await open();
      holdClock();
      backend.calls.length = 0;

      readingArrives(reading(14, 32, 20, 7.1));
      backend.emitRoomChanged(4);
      await pass(harness.fixture, 1000);

      expect(words(page.querySelector('app-temperature'))).toBe('7.1°C');
      expect(words(fact('Last reading'))).toBe('14:32:20');
      expect(summary()).toBe('Lowest 6.7 °C at 14:32. Highest 7.1 °C at 14:32.');
      expect(backend.count('readings 4 after')).toBe(1);
      expect(backend.count('readings 4')).toBe(0);
    });

    it('drops the readings that are older than 24 hours', async () => {
      const yesterday = { measuredAt: new Date(2026, 11, 26, 14, 32, 15), temperature: 9.9 };
      backend.readingsByRoom.set(4, [yesterday, reading(14, 32, 10, 6.8)]);
      await open();
      holdClock();
      expect(summary()).toContain('Highest 9.9 °C');

      readingArrives(reading(14, 32, 20, 7.1));
      backend.emitRoomChanged(4);
      await pass(harness.fixture, 1000);

      expect(summary()).toBe('Lowest 6.8 °C at 14:32. Highest 7.1 °C at 14:32.');
    });

    it('does not load for a message about another room', async () => {
      await open();
      holdClock();
      backend.calls.length = 0;

      backend.emitRoomChanged(5);
      await pass(harness.fixture, 1000);

      expect(backend.calls).toEqual([]);
    });

    it('loads all readings again when the connection is back', async () => {
      await open();
      holdClock();
      backend.dropConnection();
      backend.calls.length = 0;

      // A reading the collector held back, older than the newest one on the screen.
      backend.readingsByRoom.set(4, [reading(13, 0, 0, 1.2), reading(14, 32, 10, 6.8)]);
      await pass(harness.fixture, 1000);

      expect(backend.count('readings 4')).toBe(1);
      expect(backend.count('readings 4 after')).toBe(0);
      expect(summary()).toContain('Lowest 1.2 °C at 13:00.');
    });

    it('stays with the full load when a smaller one was still on its way', async () => {
      await open();
      holdClock();
      backend.hold();
      backend.emitRoomChanged(4);
      await vi.advanceTimersByTimeAsync(1020);
      expect(backend.count('readings 4 after')).toBe(1);

      backend.dropConnection();
      backend.readingsByRoom.set(4, [reading(13, 0, 0, 1.2), reading(14, 32, 10, 6.8)]);
      await vi.advanceTimersByTimeAsync(1020);
      backend.release();
      await pass(harness.fixture, 0);

      expect(summary()).toContain('Lowest 1.2 °C at 13:00.');
    });
  });
});
