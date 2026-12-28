import type { Page } from '@playwright/test';
import { ports } from '../stack';
import { expect, test } from './app';
import { textsHardToRead } from './contrast';
import { misplacedMarks } from './marks';

const start = `http://localhost:${ports.demo}/cold-room-monitor/`;

/** A test lets the seconds pass on the clock of the page, so nobody waits for the alarm. */
async function openDemo(page: Page): Promise<void> {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await page.clock.install({ time: new Date('2026-05-04T10:00:00') });
  await page.goto(start);
  await expect(rooms(page)).toHaveCount(12);
  await page.evaluate(() => document.fonts.ready);
}

function rooms(page: Page) {
  return page.getByRole('main').getByRole('listitem');
}

function room(page: Page, id: number) {
  return rooms(page).getByRole('link', { name: `Room ${id}, ` });
}

function button(page: Page, name: string) {
  return page.getByRole('complementary', { name: 'Demo' }).getByRole('button', { name });
}

test('A visitor raises an alarm and confirms it within two minutes', async ({ page }) => {
  await openDemo(page);
  await expect(page.getByText('Invented data, runs only in your browser.')).toBeVisible();

  await button(page, 'Open the door in room 4').click();
  await page.clock.runFor(50_000);
  await expect(room(page, 4)).toHaveAccessibleName(/, Alarm/);

  await page.getByRole('link', { name: /^Alarms/ }).click();
  await page.getByRole('button', { name: 'Confirm the alarm in room 4 Fish' }).click();
  await page.getByRole('textbox').fill('The door was open. I close it now.');
  await page.getByRole('button', { name: 'Confirm alarm' }).click();
  await expect(
    page.getByText('The alarm is confirmed. Close the door, and it ends.'),
  ).toBeVisible();

  await button(page, 'Close the door in room 4').click();
  await page.clock.runFor(50_000);
  await page.getByRole('link', { name: 'Rooms' }).click();
  await expect(room(page, 4)).toHaveAccessibleName(/, Normal/);
});

test('A cut connection leaves all rooms without data and loses no reading', async ({ page }) => {
  await openDemo(page);

  await button(page, 'Cut the connection').click();
  await page.clock.runFor(20_000);
  await expect(rooms(page).getByRole('link', { name: /, No data/ })).toHaveCount(12);

  await button(page, 'Connect again').click();
  await page.clock.runFor(2_000);
  await expect(rooms(page).getByRole('link', { name: /, Normal/ })).toHaveCount(12);
  await expect(page.getByText('All saved readings arrived, none is missing.')).toBeVisible();
});

test('The demo asks no server and keeps nothing in the browser', async ({ page, context }) => {
  const elsewhere: string[] = [];
  page.on('request', (request) => {
    if (!/^(data:|http:\/\/localhost:\d+\/cold-room-monitor\/)/.test(request.url())) {
      elsewhere.push(request.url());
    }
  });
  await openDemo(page);
  await page.getByRole('button', { name: 'Log out' }).click();
  await expect(page.getByText('Any email and password will do.')).toBeVisible();
  await page.getByLabel('Email').fill('anna@example.com');
  await page.getByLabel('Password').fill('anything');
  await page.getByRole('button', { name: 'Log in' }).click();
  await expect(rooms(page)).toHaveCount(12);

  expect(elsewhere).toEqual([]);
  expect(await context.cookies()).toEqual([]);
  expect(await page.evaluate(() => localStorage.length + sessionStorage.length)).toBe(0);
});

test('The desktop demo fits a window of 1366 x 650, also with 12 alarms', async ({
  page,
}, testInfo) => {
  test.skip(testInfo.project.name !== 'desktop', 'This is about the window on a desk.');
  await page.setViewportSize({ width: 1366, height: 650 });
  await openDemo(page);
  await expectToFit(page);

  await button(page, 'Open the door in room 4').click();
  await expectToFit(page);
  await page.clock.runFor(50_000);
  await expect(room(page, 4)).toHaveAccessibleName(/, Alarm/);
  await expectToFit(page);

  await button(page, 'Cut the connection').click();
  await expectToFit(page);
  await page.clock.runFor(20_000);
  await expect(rooms(page).getByRole('link', { name: /, No data/ })).toHaveCount(12);
  await expectToFit(page);

  await button(page, 'Close the door in room 4').click();
  await button(page, 'Connect again').click();
  await page.clock.runFor(2_000);
  await expectToFit(page);
});

async function expectToFit(page: Page): Promise<void> {
  const size = await page.evaluate(() => ({
    width: document.documentElement.scrollWidth,
    height: document.documentElement.scrollHeight,
  }));
  expect(size.width).toBeLessThanOrEqual(1366);
  expect(size.height).toBeLessThanOrEqual(650);
  expect(await misplacedMarks(page)).toEqual([]);
}

test('A phone shows room 4 together with the two buttons', async ({ page }, testInfo) => {
  test.skip(testInfo.project.name !== 'phone', 'This is about the screen of a phone.');
  await openDemo(page);

  await expect(button(page, 'Open the door in room 4')).toBeInViewport({ ratio: 1 });
  await expect(button(page, 'Cut the connection')).toBeInViewport({ ratio: 1 });
  await expect(room(page, 4)).toBeInViewport({ ratio: 1 });
});

for (const colorScheme of ['light', 'dark'] as const) {
  test(`The demo is easy to read in ${colorScheme} mode`, async ({ page }, testInfo) => {
    await page.emulateMedia({ colorScheme });
    await openDemo(page);
    await button(page, 'Open the door in room 4').click();
    await page.clock.runFor(10_000);
    await expect(room(page, 4)).toHaveAccessibleName(/, Outside limits/);

    const file = `demo-${testInfo.project.name}-${colorScheme}.png`;
    await page.screenshot({ path: `test-results/screens/${file}`, fullPage: true });

    const { needed, given } = await page.evaluate(() => ({
      needed: document.documentElement.scrollWidth,
      given: document.documentElement.clientWidth,
    }));
    expect(needed).toBeLessThanOrEqual(given);
    expect(await textsHardToRead(page)).toEqual([]);
  });
}
