import type { Page } from '@playwright/test';
import { send } from '../stack';
import { alarmRoom, expect, logIn, minutesAgo, roomInList, sendAllStates, test } from './app';
import { textsHardToRead } from './contrast';

const screens: { name: string; open: (page: Page) => Promise<void> }[] = [
  {
    name: 'login',
    open: async (page) => {
      await page.goto('/login');
      await page.getByRole('button', { name: 'Log in' }).click();
      await expect(page.getByText('Enter your email')).toBeVisible();
    },
  },
  {
    name: 'overview',
    open: async (page) => {
      await logIn(page);
      await expect(roomInList(page, alarmRoom)).toBeVisible();
    },
  },
  {
    name: 'room',
    open: async (page) => {
      await logIn(page);
      // The alarm comes last, so all readings are stored when it shows.
      await expect(roomInList(page, alarmRoom)).toHaveAccessibleName(/, Alarm/);
      await page.goto(`/rooms/${alarmRoom.id}`);
      await expect(page.getByRole('img', { name: /Highest 7\.4 °C/ })).toBeVisible();
    },
  },
  {
    name: 'alarms',
    open: async (page) => {
      await logIn(page);
      await page.goto('/alarms');
      await page.getByRole('button', { name: 'Confirm the alarm in room 4 Fish' }).click();
      await page.getByRole('button', { name: 'Confirm alarm' }).click();
      await expect(page.getByText('Write what you did')).toBeVisible();
    },
  },
];

test.beforeAll(() => {
  // A day of readings for the chart, up to the moment the warm ones start.
  const minutes = Array.from({ length: 470 }, (_, index) => 24 * 60 - 2 - index * 3);
  send(
    alarmRoom.id,
    minutes.map((ago) => ({
      measuredAt: minutesAgo(ago),
      temperature: Number((alarmRoom.normal + Math.sin(ago / 40)).toFixed(1)),
    })),
  );
  sendAllStates();
});

for (const colorScheme of ['light', 'dark'] as const) {
  for (const { name, open } of screens) {
    test(`The ${name} screen fits and is easy to read in ${colorScheme} mode`, async ({
      page,
    }, testInfo) => {
      await page.emulateMedia({ colorScheme, reducedMotion: 'reduce' });
      await open(page);

      const file = `${name}-${testInfo.project.name}-${colorScheme}.png`;
      await page.screenshot({ path: `test-results/screens/${file}`, fullPage: true });

      const { needed, given } = await page.evaluate(() => ({
        needed: document.documentElement.scrollWidth,
        given: document.documentElement.clientWidth,
      }));
      expect(needed).toBeLessThanOrEqual(given);
      expect(await textsHardToRead(page)).toEqual([]);
    });
  }
}
