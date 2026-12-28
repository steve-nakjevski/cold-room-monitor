import { test as base, expect, type Locator, type Page } from '@playwright/test';
import { send } from '../stack';

export { expect };

export interface Room {
  id: number;
  name: string;
  normal: number;
  tooWarm: number;
}

// These four show one state each. Every test may use them, no test changes their state.
export const normalRoom = { id: 1, name: 'Dairy', normal: 4.2, tooWarm: 8.5 };
export const outsideRoom = { id: 2, name: 'Meat', normal: 3.1, tooWarm: 6.3 };
export const quietRoom = { id: 3, name: 'Cheese', normal: 5.5, tooWarm: 10.2 };
export const alarmRoom = { id: 4, name: 'Fish', normal: 1.2, tooWarm: 7.4 };

/** Rooms a test may change. Each project has its own, because an alarm is confirmed only once. */
interface OwnRooms {
  confirm: Room;
  keyboard: Room;
  live: Room;
  shared: Room;
}

const ownRooms: Record<string, OwnRooms> = {
  desktop: {
    confirm: { id: 5, name: 'Poultry', normal: 0.4, tooWarm: 5.1 },
    keyboard: { id: 6, name: 'Fruit', normal: 7.0, tooWarm: 12.6 },
    live: { id: 7, name: 'Vegetables', normal: 9.8, tooWarm: 15.3 },
    shared: { id: 8, name: 'Bananas', normal: 12.1, tooWarm: 17.9 },
  },
  phone: {
    confirm: { id: 9, name: 'Frozen vegetables', normal: -20.5, tooWarm: -12.4 },
    keyboard: { id: 10, name: 'Frozen meat', normal: -21.6, tooWarm: -13.8 },
    live: { id: 11, name: 'Ice cream', normal: -20.1, tooWarm: -11.7 },
    shared: { id: 12, name: 'Frozen fish', normal: -24.3, tooWarm: -15.2 },
  },
};

export const test = base.extend<{ rooms: OwnRooms; nothingBlocked: void }>({
  // Playwright wants the first argument to be a pattern, even an empty one.
  rooms: async ({}, use, testInfo) => use(ownRooms[testInfo.project.name]),

  // The server tells the browser what a page may load. A page that needs more fails its test.
  nothingBlocked: [
    async ({ page }, use) => {
      const blocked: string[] = [];
      page.on('console', (message) => {
        if (message.text().includes('Content Security Policy')) {
          blocked.push(message.text());
        }
      });
      await use();
      expect(blocked).toEqual([]);
    },
    { auto: true },
  ],
});

export async function logIn(page: Page, email = 'maria@example.com'): Promise<void> {
  await page.goto('/login');
  await page.getByLabel('Email').fill(email);
  await page.getByLabel('Password').fill('ColdRoom-demo-1');
  await page.getByRole('button', { name: 'Log in' }).click();
  await expect(page.getByRole('heading', { name: 'Rooms' })).toBeVisible();
}

/** The room in the list of all rooms. */
export function roomInList(page: Page, room: Room): Locator {
  return page
    .getByRole('main')
    .getByRole('listitem')
    .getByRole('link', { name: `Room ${room.id}, ${room.name}, ` });
}

/** The alarm of a room in one of the two lists. */
export function alarmIn(page: Page, list: string, room: Room): Locator {
  // One rowgroup for each alarm, so its form is in it too.
  return page
    .getByRole('table', { name: list })
    .getByRole('rowgroup')
    .filter({ has: page.getByRole('link', { name: `${room.id} ${room.name}`, exact: true }) });
}

export function sendNow(room: Room, temperature: number): void {
  send(room.id, [{ measuredAt: new Date(), temperature }]);
}

/** Twelve warm minutes at once, so nobody has to wait for the alarm. */
export function raiseAlarm(room: Room): void {
  send(
    room.id,
    [12, 9, 6, 3, 0].map((minutes) => ({
      measuredAt: minutesAgo(minutes),
      temperature: room.tooWarm,
    })),
  );
}

/** Brings the four rooms into their states. It may be called again at any time. */
export function sendAllStates(): void {
  sendNow(normalRoom, normalRoom.normal);
  // The normal reading keeps the ten minutes from running out during a long test run.
  sendNow(outsideRoom, outsideRoom.normal);
  sendNow(outsideRoom, outsideRoom.tooWarm);
  raiseAlarm(alarmRoom);
}

export function minutesAgo(minutes: number): Date {
  return new Date(Date.now() - minutes * 60_000);
}
