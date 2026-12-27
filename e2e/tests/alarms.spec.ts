import type { Locator, Page } from '@playwright/test';
import { expect, logIn, raiseAlarm, sendNow, test, type Room } from './app';

test('An alarm is confirmed with a note and is past once the room is cold again', async ({
  page,
  rooms,
}) => {
  const room = rooms.confirm;
  raiseAlarm(room);
  await logIn(page);
  await page.getByRole('link', { name: 'Alarms' }).click();

  const open = alarmIn(page, 'Open alarms', room);
  await expect(open).toContainText('Still going on');
  await open.getByRole('button', { name: /^Confirm the alarm/ }).click();
  await page.getByRole('button', { name: 'Confirm alarm' }).click();
  await expect(open).toContainText('Write what you did');

  await page.getByLabel('Note').fill('The door was open. I closed it.');
  await page.getByRole('button', { name: 'Confirm alarm' }).click();
  await expect(open).toContainText('maria@example.com');
  await expect(open).toContainText('The door was open. I closed it.');

  sendNow(room, room.normal);
  await expect(open).toBeHidden();
  await page.getByRole('tab', { name: 'Past' }).click();
  const past = alarmIn(page, 'Past alarms', room);
  await expect(past).toContainText('maria@example.com');
  await expect(past).toContainText('The door was open. I closed it.');
});

test('A note stays when somebody else confirms the alarm first', async ({
  browser,
  page,
  rooms,
}) => {
  const room = rooms.shared;
  raiseAlarm(room);
  await logIn(page);
  await page.getByRole('link', { name: 'Alarms' }).click();
  await alarmIn(page, 'Open alarms', room).getByRole('button').click();
  await page.getByLabel('Note').fill('I am on my way.');

  const other = await browser.newContext();
  const otherPage = await other.newPage();
  await logIn(otherPage, 'jonas@example.com');
  await otherPage.getByRole('link', { name: 'Alarms' }).click();
  await alarmIn(otherPage, 'Open alarms', room).getByRole('button').click();
  await otherPage.getByLabel('Note').fill('Fan restarted.');
  await otherPage.getByRole('button', { name: 'Confirm alarm' }).click();

  await expect(page.getByRole('alert')).toHaveText(
    'jonas@example.com has already confirmed this alarm. Your note is not saved.',
  );
  await expect(page.getByLabel('Note')).toHaveValue('I am on my way.');
  await other.close();
});

function alarmIn(page: Page, list: string, room: Room): Locator {
  // One rowgroup for each alarm, so its form is in it too.
  return page
    .getByRole('table', { name: list })
    .getByRole('rowgroup')
    .filter({ has: page.getByRole('link', { name: `${room.id} ${room.name}`, exact: true }) });
}
