import type { Locator } from '@playwright/test';
import { alarmIn, expect, raiseAlarm, roomInList, test } from './app';

test('Everything on the way from login to logout works with the keyboard', async ({
  page,
  rooms,
}) => {
  const room = rooms.keyboard;
  raiseAlarm(room);
  await page.goto('/login');

  await tabTo(page.getByLabel('Email'));
  await page.keyboard.type('maria@example.com');
  await tabTo(page.getByLabel('Password'));
  await page.keyboard.type('ColdRoom-demo-1');
  await page.keyboard.press('Enter');

  await tabTo(roomInList(page, room));
  await page.keyboard.press('Enter');
  await expect(page.getByRole('heading', { level: 1, name: room.name })).toBeVisible();

  await tabTo(page.getByRole('link', { name: 'See alarms' }));
  await page.keyboard.press('Enter');

  const confirm = page.getByRole('button', { name: `Confirm the alarm in room ${room.id} ` });
  await tabTo(confirm);
  await page.keyboard.press('Enter');
  // The form opens with the cursor in the note.
  await expect(page.getByLabel('Note')).toBeFocused();
  await page.keyboard.type('Door closed.');
  await tabTo(page.getByRole('button', { name: 'Confirm alarm' }));
  await page.keyboard.press('Enter');
  await expect(
    alarmIn(page, 'Open alarms', room).getByRole('cell', { name: 'Door closed.', exact: true }),
  ).toBeVisible();

  await tabTo(page.getByRole('button', { name: 'Log out' }));
  await page.keyboard.press('Enter');
  await expect(page.getByRole('heading', { name: 'Log in' })).toBeVisible();
});

/** Presses Tab until the control has the focus. */
async function tabTo(control: Locator): Promise<void> {
  await expect(control).toBeVisible();
  for (let presses = 0; presses < 60; presses++) {
    if (await control.evaluate((element) => element === document.activeElement)) {
      return;
    }
    await control.page().keyboard.press('Tab');
  }
  throw new Error(`Tab does not reach ${control}`);
}
