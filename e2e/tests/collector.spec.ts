import type { Page } from '@playwright/test';
import { startBroker, startCollector, stopBroker } from '../stack';
import { expect, logIn, test } from './app';

const roomIds = Array.from({ length: 12 }, (_, index) => index + 1);
const secondsWithoutBroker = 25;

test('Every room gets its readings, also the ones measured while the broker was away', async ({
  page,
}) => {
  test.setTimeout(240_000);
  await logIn(page);
  const start = new Date();
  startCollector();
  await expect.poll(() => roomsWithReadings(page, start), { timeout: 60_000 }).toEqual(roomIds);

  stopBroker();
  const stopped = new Date();
  await page.waitForTimeout(secondsWithoutBroker * 1000);
  expect(await roomsWithReadings(page, stopped)).toEqual([]);
  startBroker();
  const started = new Date();
  await expect.poll(() => roomsWithReadings(page, started), { timeout: 60_000 }).toEqual(roomIds);

  // The collector measures every 10 seconds.
  for (const id of roomIds) {
    expect(longestGap(await measuredTimes(page, id, start)), `Room ${id}`).toBeLessThan(15);
  }
});

async function roomsWithReadings(page: Page, after: Date): Promise<number[]> {
  const times = await Promise.all(roomIds.map((id) => measuredTimes(page, id, after)));
  return roomIds.filter((_, index) => times[index].length > 0);
}

async function measuredTimes(page: Page, roomId: number, after: Date): Promise<number[]> {
  const answer = await page.request.get(`/api/rooms/${roomId}/readings`, {
    params: { after: after.toISOString() },
  });
  const readings: { measuredAt: string }[] = await answer.json();
  return readings.map((reading) => Date.parse(reading.measuredAt)).sort((a, b) => a - b);
}

function longestGap(times: number[]): number {
  return Math.max(...times.slice(1).map((time, index) => (time - times[index]) / 1000));
}
