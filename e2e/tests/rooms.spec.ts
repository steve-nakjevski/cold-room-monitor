import { alarmRoom, expect, logIn, roomInList, sendAllStates, test } from './app';

test.beforeEach(async ({ page }) => {
  sendAllStates();
  await logIn(page);
});

test('The overview says in words how each room is doing', async ({ page }) => {
  const rooms = page.getByRole('main').getByRole('listitem').getByRole('link');

  await expect(rooms).toHaveCount(12);
  await expect(rooms.nth(0)).toHaveAccessibleName(
    /^Room 1, Dairy, 4\.2 degrees, Normal, allowed 2\.0 to 6\.0, last reading/,
  );
  await expect(rooms.nth(1)).toHaveAccessibleName(/^Room 2, Meat, 6\.3 degrees, Outside limits,/);
  await expect(rooms.nth(2)).toHaveAccessibleName(/^Room 3, Cheese, no reading yet, No data,/);
  await expect(rooms.nth(3)).toHaveAccessibleName(/^Room 4, Fish, 7\.4 degrees, Alarm,/);

  for (const word of ['Normal', 'Outside limits', 'No data', 'Alarm']) {
    await expect(rooms.getByText(word, { exact: true }).first()).toBeVisible();
  }
});

test('A room shows its last 24 hours', async ({ page }) => {
  await roomInList(page, alarmRoom).click();

  await expect(page.getByRole('heading', { level: 1, name: '4 Fish' })).toBeVisible();
  await expect(page.getByRole('region', { name: 'Now' })).toContainText('7.4°C');
  await expect(page.getByRole('img', { name: /last 24 hours.*Highest 7\.4 °C/ })).toBeVisible();

  await page.getByRole('link', { name: 'See alarms' }).click();
  await expect(page.getByRole('heading', { name: 'Alarms' })).toBeVisible();
});
