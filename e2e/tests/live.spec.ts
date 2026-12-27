import type { WebSocketRoute } from '@playwright/test';
import { expect, logIn, roomInList, sendNow, test } from './app';

test('A new reading appears without loading the page again', async ({ page, rooms }) => {
  const room = rooms.live;
  sendNow(room, room.normal);
  await logIn(page);
  const cell = roomInList(page, room);
  await expect(cell).toContainText(shown(room.normal));

  sendNow(room, room.normal + 0.3);

  await expect(cell).toContainText(shown(room.normal + 0.3));
});

test('After a lost connection the page says so and then catches up', async ({ page, rooms }) => {
  const room = rooms.live;
  let away = false;
  let connection: WebSocketRoute | undefined;
  await page.routeWebSocket(/\/hubs\/live/, (socket) => {
    connection = socket;
    socket.connectToServer();
  });
  // Without this the page would get through on one of the other ways SignalR knows.
  await page.route(/\/hubs\/live/, (route) => (away ? route.abort() : route.continue()));

  sendNow(room, room.normal + 0.5);
  await logIn(page);
  const cell = roomInList(page, room);
  await expect(cell).toContainText(shown(room.normal + 0.5));
  const bar = page.getByText('Live connection lost.');
  await expect(bar).toBeHidden();

  away = true;
  await connection?.close();
  await expect(bar).toBeVisible();

  // The page never gets the message for this one. Only loading everything again can show it.
  sendNow(room, room.normal + 0.8);
  await expect
    .poll(async () => {
      const answer = await page.request.get(`/api/rooms/${room.id}`);
      return (await answer.json()).currentTemperature;
    })
    .toBeCloseTo(room.normal + 0.8);
  await expect(cell).toContainText(shown(room.normal + 0.5));

  away = false;
  await expect(bar).toBeHidden();
  await expect(cell).toContainText(shown(room.normal + 0.8));
});

/** The way the app writes it, with a real minus sign. */
function shown(temperature: number): string {
  return `${temperature.toFixed(1).replace('-', '\u2212')}°C`;
}
