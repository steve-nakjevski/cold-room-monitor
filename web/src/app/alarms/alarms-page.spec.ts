import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MatTabGroupHarness } from '@angular/material/tabs/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Auth } from '../data/auth';
import { Backend, NoAnswerError, NotLoggedInError } from '../data/backend';
import { holdClock, pass, releaseClock } from '../testing/clock';
import { FakeBackend } from '../testing/fake-backend';
import { anAlarm } from '../testing/samples';
import { settle } from '../testing/settle';
import { AlarmsPage } from './alarms-page';

@Component({ template: '' })
class Blank {}

describe('AlarmsPage', () => {
  let backend: FakeBackend;
  let harness: RouterTestingHarness;
  let loader: HarnessLoader;
  let page: HTMLElement;

  const fish = anAlarm();
  const vegetables = anAlarm({
    id: 2,
    roomId: 7,
    roomName: 'Vegetables',
    startedAt: new Date(2026, 11, 27, 9, 41),
    endedAt: new Date(2026, 11, 27, 10, 3),
  });
  const meat = anAlarm({
    id: 3,
    roomId: 2,
    roomName: 'Meat',
    type: 'noData',
    startedAt: new Date(2026, 11, 26, 22, 10),
    endedAt: new Date(2026, 11, 26, 22, 41),
    confirmedAt: new Date(2026, 11, 26, 22, 45),
    confirmedBy: 'jonas@example.com',
    note: 'Sensor cable was unplugged.',
  });
  const byJonas = {
    confirmedAt: new Date(2026, 11, 27, 14, 30),
    confirmedBy: 'jonas@example.com',
    note: 'Closed the door.',
  };
  const typed = 'Door was left open. Closed it, checked the stock.';

  beforeEach(async () => {
    backend = new FakeBackend();
    backend.openAlarms = [fish, vegetables];
    backend.pastAlarms = [meat];
    TestBed.configureTestingModule({
      providers: [
        { provide: Backend, useValue: backend },
        provideRouter([
          { path: 'alarms', component: AlarmsPage },
          { path: 'rooms/:id', component: Blank },
          { path: 'login', component: Blank },
        ]),
      ],
    });
    await TestBed.inject(Auth).load();
  });

  afterEach(releaseClock);

  async function open(): Promise<void> {
    harness = await RouterTestingHarness.create('/alarms');
    page = harness.fixture.nativeElement as HTMLElement;
    loader = TestbedHarnessEnvironment.loader(harness.fixture);
    await harness.fixture.whenStable();
  }

  function words(element: Element | null | undefined): string {
    return element?.textContent.replace(/\s+/g, ' ').trim() ?? '';
  }

  /** The block of one alarm in the tab that is shown: its row and, when open, its form. */
  function block(room: string): HTMLElement | null {
    const shown = page.querySelector('.mat-mdc-tab-body-active');
    const blocks = Array.from(shown?.querySelectorAll('tbody') ?? []);
    return blocks.find((each) => words(each).includes(room)) ?? null;
  }

  function cells(room: string): string[] {
    return Array.from(block(room)?.querySelectorAll('tr:first-child td') ?? []).map((cell) =>
      words(cell.querySelector('.value') ?? cell),
    );
  }

  function form(room = 'Fish'): HTMLFormElement | null {
    return block(room)?.querySelector('form') ?? null;
  }

  function note(room = 'Fish'): HTMLTextAreaElement | null {
    return form(room)?.querySelector('textarea') ?? null;
  }

  function button(text: string, room = 'Fish'): HTMLButtonElement | null {
    const buttons = Array.from(block(room)?.querySelectorAll('button') ?? []);
    return buttons.find((each) => words(each) === text) ?? null;
  }

  async function click(text: string, room = 'Fish'): Promise<void> {
    button(text, room)?.click();
    await harness.fixture.whenStable();
  }

  async function type(text: string, room = 'Fish'): Promise<void> {
    const area = note(room);
    if (area) {
      area.value = text;
      area.dispatchEvent(new Event('input'));
    }
    await harness.fixture.whenStable();
  }

  async function send(text: string, room = 'Fish'): Promise<void> {
    await click('Confirm', room);
    await type(text, room);
    await click('Confirm alarm', room);
    await settle(harness.fixture);
  }

  async function showTab(label: RegExp): Promise<void> {
    await (await loader.getHarness(MatTabGroupHarness)).selectTab({ label });
  }

  async function tabs(): Promise<string[]> {
    const all = await (await loader.getHarness(MatTabGroupHarness)).getTabs();
    return Promise.all(all.map(async (tab) => (await tab.getLabel()).replace(/\s+/g, ' ').trim()));
  }

  describe('the lists', () => {
    it('shows the open alarms first, with their number', async () => {
      await open();

      expect(await tabs()).toEqual(['Open (2)', 'Past']);
      expect(cells('Fish').slice(0, 5)).toEqual([
        '4 Fish',
        'Temperature',
        'Today 14:22',
        'Still going on',
        'Not yet',
      ]);
      expect(cells('Vegetables')[3]).toBe('Today 10:03');
      expect(block('Meat')).toBeNull();
    });

    it('shows the past alarms with who confirmed them and the note', async () => {
      await open();

      await showTab(/Past/);

      expect(cells('Meat')).toEqual([
        '2 Meat',
        'No data',
        '26 Dec 22:10',
        '26 Dec 22:41',
        'jonas@example.com, 26 Dec 22:45',
        'Sensor cable was unplugged.',
      ]);
      expect(block('Fish')).toBeNull();
    });

    it('leads to the room', async () => {
      await open();

      expect(block('Fish')?.querySelector('a')?.getAttribute('href')).toBe('/rooms/4');
    });

    it('shows a confirmed alarm that still goes on under Open, with its note', async () => {
      backend.openAlarms = [{ ...fish, ...byJonas }];

      await open();

      expect(cells('Fish').slice(3)).toEqual([
        'Still going on',
        'jonas@example.com, Today 14:30',
        'Closed the door.',
      ]);
      expect(button('Confirm')).toBeNull();
    });

    it('says so when a list is empty', async () => {
      backend.openAlarms = [];
      backend.pastAlarms = [];

      await open();
      expect(words(page.querySelector('.mat-mdc-tab-body-active'))).toBe('No open alarms.');

      await showTab(/Past/);
      expect(words(page.querySelector('.mat-mdc-tab-body-active'))).toBe('No past alarms.');
    });

    it('says so when older alarms are left out', async () => {
      backend.pastAlarms = Array.from({ length: 100 }, (_, index) => ({ ...meat, id: 3 + index }));

      await open();
      await showTab(/Past/);

      expect(words(page.querySelector('.mat-mdc-tab-body-active'))).toContain(
        'Only the newest 100 alarms are shown.',
      );
    });
  });

  describe('loading', () => {
    it('says that it loads', async () => {
      backend.hold();
      const opened = open();
      await vi.waitFor(() => {
        const busy = document.querySelector('[aria-busy="true"]');
        expect(words(busy)).toBe('Loading the alarms');
      });

      backend.release();
      await opened;

      expect(page.querySelector('[aria-busy="true"]')).toBeNull();
    });

    it('says when it did not work, and tries again', async () => {
      backend.failure = new NoAnswerError();
      await open();
      expect(words(page.querySelector('[role="alert"]'))).toContain('Could not load the alarms.');

      backend.failure = null;
      await (await loader.getHarness(MatButtonHarness.with({ text: 'Try again' }))).click();
      await settle(harness.fixture);

      expect(page.querySelector('[role="alert"]')).toBeNull();
      expect(cells('Fish')[0]).toBe('4 Fish');
    });

    it('leads to the login page when the login ran out', async () => {
      backend.failure = new NotLoggedInError();

      await open();
      await settle(harness.fixture);

      expect(TestBed.inject(Router).url).toBe('/login');
    });
  });

  describe('confirming', () => {
    it('opens the form in the row, with the cursor in the note', async () => {
      await open();

      await click('Confirm');

      expect(document.activeElement).toBe(note());
      expect(words(form()?.querySelector('label'))).toBe('Note');
      expect(button('Confirm')).toBeNull();
      expect(form('Vegetables')).toBeNull();
    });

    it('counts what is typed', async () => {
      await open();
      await click('Confirm');

      await type(` ${typed} `);

      expect(words(form()?.querySelector('.count'))).toBe(`${typed.length} / 500`);
    });

    it('sends the note, closes the form and shows who confirmed', async () => {
      await open();

      await send(typed);

      expect(form()).toBeNull();
      expect(cells('Fish').slice(4)).toEqual(['maria@example.com, Today 14:32', typed]);
      expect(words(page.querySelector('[role="status"]'))).toBe(
        'Alarm in room 4 Fish confirmed. It stays under Open until it ends.',
      );
    });

    it('moves an alarm that has ended to the past ones', async () => {
      await open();

      await send(typed, 'Vegetables');

      expect(block('Vegetables')).toBeNull();
      expect(await tabs()).toEqual(['Open (1)', 'Past']);
      expect(words(page.querySelector('[role="status"]'))).toBe(
        'Alarm in room 7 Vegetables confirmed. It is now under Past.',
      );
      await showTab(/Past/);
      expect(cells('Vegetables')[5]).toBe(typed);
    });

    it.each(['', '   '])(
      'asks for a note when it is "%s", without asking the server',
      async (empty) => {
        await open();

        await send(empty);

        expect(words(form())).toContain('Write what you did before you confirm the alarm.');
        expect(backend.count('confirm 1')).toBe(0);
      },
    );

    it('refuses more than 500 characters and keeps them', async () => {
      await open();

      await send('a'.repeat(501));

      expect(words(form())).toContain('The note can be 500 characters at most.');
      expect(note()?.value).toHaveLength(501);
      expect(backend.count('confirm 1')).toBe(0);
    });

    it('keeps the form and the text when the server does not answer', async () => {
      await open();
      await click('Confirm');
      await type(typed);
      backend.failure = new NoAnswerError();

      await click('Confirm alarm');
      await settle(harness.fixture);

      expect(words(form()?.querySelector('[role="alert"]'))).toBe(
        'The server did not answer. Try again.',
      );
      expect(note()?.value).toBe(typed);
    });

    it('sends once, however often the button is pressed', async () => {
      await open();
      await click('Confirm');
      await type(typed);
      backend.hold();

      button('Confirm alarm')?.click();
      form()?.dispatchEvent(new Event('submit'));
      backend.release();
      await settle(harness.fixture);

      expect(backend.count('confirm 1')).toBe(1);
    });

    it('goes back to the button on Cancel, and sends nothing', async () => {
      await open();
      await click('Confirm');
      await type(typed);

      await click('Cancel');

      expect(form()).toBeNull();
      expect(document.activeElement).toBe(button('Confirm'));
      expect(backend.count('confirm 1')).toBe(0);
    });

    it('can have two forms open, each with its own text', async () => {
      await open();
      await click('Confirm');
      await type('About the fish.');
      await click('Confirm', 'Vegetables');
      await type('About the vegetables.', 'Vegetables');

      expect(note('Fish')?.value).toBe('About the fish.');
      expect(note('Vegetables')?.value).toBe('About the vegetables.');
    });
  });

  describe('live updates', () => {
    async function writeANote(): Promise<void> {
      await open();
      await click('Confirm');
      await type(typed);
      holdClock();
    }

    async function reconnect(): Promise<void> {
      backend.dropConnection();
      await pass(harness.fixture, 1000);
    }

    async function liveMessage(): Promise<void> {
      backend.emitAlarmChanged(1);
      await pass(harness.fixture, 1000);
    }

    it('loads both lists again when an alarm changed', async () => {
      await open();
      holdClock();
      backend.replaceOpenAlarm({ ...vegetables, ...byJonas });

      await liveMessage();

      expect(block('Vegetables')).toBeNull();
      releaseClock();
      await showTab(/Past/);
      expect(cells('Vegetables')[5]).toBe('Closed the door.');
    });

    it('loads both lists again when the connection is back', async () => {
      await open();
      holdClock();
      backend.openAlarms = [
        anAlarm({ id: 9, roomId: 6, roomName: 'Fruit' }),
        ...backend.openAlarms,
      ];

      await reconnect();

      expect(cells('Fruit')[0]).toBe('6 Fruit');
    });

    it.each([
      ['a live message', liveMessage],
      ['a reconnect', reconnect],
    ])('keeps the form and the text through %s', async (_, reload) => {
      await writeANote();
      const before = note();
      const asked = backend.count('alarms open');
      backend.replaceOpenAlarm({ ...fish, endedAt: new Date(2026, 11, 27, 14, 31) });

      await reload();

      expect(backend.count('alarms open')).toBeGreaterThan(asked);
      expect(cells('Fish')[3]).toBe('Today 14:31');
      // The same field, so the cursor stays where it is too.
      expect(note()).toBe(before);
      expect(note()?.value).toBe(typed);
      expect(document.activeElement).toBe(before);
    });

    it('keeps the form and the text when the reload fails', async () => {
      await writeANote();
      const before = note();
      backend.failure = new NoAnswerError();

      await liveMessage();

      expect(words(page.querySelector('[role="alert"]'))).toContain('Could not load the alarms.');
      expect(note()).toBe(before);
      expect(note()?.value).toBe(typed);

      backend.failure = null;
      await liveMessage();
      expect(page.querySelector('[role="alert"]')).toBeNull();
      expect(note()).toBe(before);
    });

    it('keeps the text while the other tab is shown', async () => {
      await open();
      await click('Confirm');
      await type(typed);

      await showTab(/Past/);
      await showTab(/Open/);

      expect(note()?.value).toBe(typed);
    });

    it.each([
      ['still goes on', liveMessage, fish],
      ['has ended', liveMessage, { ...fish, endedAt: new Date(2026, 11, 27, 14, 31) }],
      ['still goes on, after a reconnect', reconnect, fish],
      [
        'has ended, after a reconnect',
        reconnect,
        { ...fish, endedAt: new Date(2026, 11, 27, 14, 31) },
      ],
    ])(
      'says who else confirmed the alarm that %s, and keeps the text',
      async (_, reload, alarm) => {
        await writeANote();
        backend.replaceOpenAlarm({ ...alarm, ...byJonas });

        await reload();

        expect(words(form()?.querySelector('[role="alert"]'))).toBe(
          'jonas@example.com has already confirmed this alarm. Your note is not saved.',
        );
        expect(cells('Fish')[4]).toBe('jonas@example.com, Today 14:30');
        expect(cells('Fish')[5]).toBe('Closed the door.');
        expect(note()?.value).toBe(typed);
        expect(note()?.readOnly).toBe(true);
        expect(button('Confirm alarm')).toBeNull();

        releaseClock();
        await click('Close');
        expect(form()).toBeNull();
      },
    );

    it('says so as well when the server refuses because somebody was faster', async () => {
      await open();
      await click('Confirm');
      await type(typed);
      backend.replaceOpenAlarm({ ...fish, ...byJonas });

      await click('Confirm alarm');
      await settle(harness.fixture);

      expect(words(form()?.querySelector('[role="alert"]'))).toBe(
        'jonas@example.com has already confirmed this alarm. Your note is not saved.',
      );
      expect(note()?.value).toBe(typed);
    });

    it('does not call the own confirmation somebody else’s when its answer got lost', async () => {
      await writeANote();
      backend.replaceOpenAlarm({
        ...fish,
        confirmedAt: new Date(2026, 11, 27, 14, 32),
        confirmedBy: 'maria@example.com',
        note: typed,
      });

      await reconnect();

      expect(words(form()?.querySelector('[role="alert"]'))).toBe('');
      expect(words(form()?.querySelector('[role="status"]'))).toBe('Your note is saved.');
    });
  });
});
