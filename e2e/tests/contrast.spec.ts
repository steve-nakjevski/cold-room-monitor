import { expect, test } from '@playwright/test';
import { textsHardToRead } from './contrast';

test('The contrast check sees what is drawn behind a text, not only what is around it', async ({
  page,
}) => {
  await page.setContent(`
    <body style="background: white; color: black">
      <div style="position: relative; height: 100px">
        <div style="position: absolute; inset: 0; background: black"></div>
        <p style="position: relative">Dark on a dark box</p>
      </div>
      <p>Dark on the light page</p>
      <svg width="200" height="50">
        <rect width="200" height="50" fill="black" />
        <text x="10" y="30" fill="black">Dark on a dark drawing</text>
      </svg>
      <div style="height: 3000px"></div>
      <p style="color: lightgrey">Pale, far down the page</p>
    </body>
  `);

  expect(await textsHardToRead(page)).toEqual([
    'Dark on a dark box: 1.00',
    'Dark on a dark drawing: 1.00',
    'Pale, far down the page: 1.50',
  ]);
});
