import { expect, logIn, test } from './app';

test('A visitor logs in and sees the rooms', async ({ page }) => {
  await page.goto('/alarms');
  await expect(page).toHaveURL('/login');

  await page.getByLabel('Email').fill('maria@example.com');
  await page.getByLabel('Password').fill('ColdRoom-demo-1');
  await page.getByRole('button', { name: 'Log in' }).click();

  await expect(page.getByRole('heading', { name: 'Rooms' })).toBeVisible();
  await expect(page).toHaveURL('/');
});

test('A wrong password is refused', async ({ page }) => {
  await page.goto('/login');
  await page.getByLabel('Email').fill('maria@example.com');
  await page.getByLabel('Password').fill('something-else');
  await page.getByRole('button', { name: 'Log in' }).click();

  await expect(page.getByRole('alert')).toHaveText('The email or password is wrong.');
  await expect(page).toHaveURL('/login');
});

test('Logging out closes the live connection and the way back', async ({ page }) => {
  // Waits for the first answer from the moment the connection opens, so it can't be missed.
  const connecting = page
    .waitForEvent('websocket', (socket) => socket.url().includes('/hubs/live'))
    .then(async (socket) => {
      await socket.waitForEvent('framereceived');
      return socket;
    });
  await logIn(page);
  const connection = await connecting;
  expect(connection.isClosed()).toBe(false);

  await page.getByRole('button', { name: 'Log out' }).click();

  await expect(page.getByRole('heading', { name: 'Log in' })).toBeVisible();
  await expect.poll(() => connection.isClosed()).toBe(true);

  await page.goBack();
  await expect(page.getByRole('heading', { name: 'Log in' })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Rooms' })).toBeHidden();
});
