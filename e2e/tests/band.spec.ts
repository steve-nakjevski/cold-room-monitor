import type { Page } from '@playwright/test';
import { expect, logIn, test } from './app';
import { textsHardToRead } from './contrast';
import { misplacedMarks } from './marks';

type Trouble = Record<number, { state: string; difference: number }>;

const noTrouble: Trouble = {};

/** The difference is counted from the nearest limit: above the highest or below the lowest. */
const fiveInTrouble: Trouble = {
  4: { state: 'alarm', difference: 3.8 },
  5: { state: 'outsideLimits', difference: -0.1 },
  6: { state: 'outsideLimits', difference: 0.1 },
  8: { state: 'alarm', difference: -1.8 },
  9: { state: 'noData', difference: 0.4 },
};

/** The collector has stopped. */
const nothingArrives: Trouble = Object.fromEntries(
  Array.from({ length: 12 }, (_, index) => [index + 1, { state: 'noData', difference: 0 }]),
);

const farOutside: Trouble = {
  4: { state: 'alarm', difference: 30 },
  8: { state: 'alarm', difference: -30 },
};

/** The rooms of the server, all of them normal except the given ones. */
async function openOverview(page: Page, trouble: Trouble): Promise<void> {
  await page.route('**/api/rooms', async (route) => {
    const response = await route.fetch();
    const rooms: { id: number; lowestAllowed: number; highestAllowed: number }[] =
      await response.json();
    const json = rooms.map((room) => {
      const { state, difference } = trouble[room.id] ?? { state: 'normal', difference: 0 };
      const middle = (room.lowestAllowed + room.highestAllowed) / 2;
      const limit = difference > 0 ? room.highestAllowed : room.lowestAllowed;
      const temperature = difference === 0 ? middle : limit + difference;
      return {
        ...room,
        state,
        currentTemperature: Number(temperature.toFixed(1)),
        latestReadingAt: new Date(),
      };
    });
    await route.fulfill({ response, json });
  });
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await logIn(page);
  await expect(page.getByRole('main').getByRole('listitem')).toHaveCount(12);
  await page.evaluate(() => document.fonts.ready);
}

for (const [name, trouble] of [
  ['all rooms normal', noTrouble],
  ['five rooms in trouble', fiveInTrouble],
  ['no data from any room', nothingArrives],
] as const) {
  test(`The overview fits a window of 1366 x 650 with ${name}`, async ({ page }, testInfo) => {
    test.skip(testInfo.project.name !== 'desktop', 'This is about the window on a desk.');
    await page.setViewportSize({ width: 1366, height: 650 });
    await openOverview(page, trouble);

    const { width, height } = await page.evaluate(() => ({
      width: document.documentElement.scrollWidth,
      height: document.documentElement.scrollHeight,
    }));
    expect(width).toBeLessThanOrEqual(1366);
    expect(height).toBeLessThanOrEqual(650);
    expect(await misplacedMarks(page)).toEqual([]);
  });

  test(`A phone shows all twelve rooms at once with ${name}`, async ({ page }, testInfo) => {
    test.skip(testInfo.project.name !== 'phone', 'This is about the list on a phone.');
    await openOverview(page, trouble);

    const lastRoom = await page.getByRole('main').getByRole('listitem').last().boundingBox();
    const navigation = await page.getByRole('navigation').boundingBox();
    expect(lastRoom!.y + lastRoom!.height).toBeLessThanOrEqual(navigation!.y);
  });
}

test('No mark covers a text with five rooms in trouble', async ({ page }) => {
  await openOverview(page, fiveInTrouble);

  expect(await misplacedMarks(page)).toEqual([]);
});

test('A mark stays in its room, however far outside the limits it is', async ({ page }) => {
  await openOverview(page, farOutside);

  expect(await misplacedMarks(page)).toEqual([]);
});

for (const width of [768, 1100]) {
  test(`The overview fits and is easy to read at a width of ${width}`, async ({
    page,
  }, testInfo) => {
    test.skip(testInfo.project.name !== 'desktop', 'The phone has its own width.');
    await page.setViewportSize({ width, height: 900 });
    await openOverview(page, fiveInTrouble);

    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(
      width,
    );
    expect(await misplacedMarks(page)).toEqual([]);
    expect(await textsHardToRead(page)).toEqual([]);
  });
}
