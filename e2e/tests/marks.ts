import type { Page } from '@playwright/test';

/** Every text under a mark, and every mark that leaves the column or the row of its room. */
export function misplacedMarks(page: Page): Promise<string[]> {
  return page.evaluate(() => {
    const main = document.querySelector('main')!;
    const texts: { text: string; box: DOMRect }[] = [];
    const walker = document.createTreeWalker(main, NodeFilter.SHOW_TEXT);
    while (walker.nextNode()) {
      const range = document.createRange();
      range.selectNodeContents(walker.currentNode);
      const text = walker.currentNode.textContent!.trim();
      if (text) {
        texts.push(...[...range.getClientRects()].map((box) => ({ text, box })));
      }
    }

    const marks = [...main.querySelectorAll('app-room-mark .mark')];
    if (marks.length !== 12) {
      return [`There are ${marks.length} marks.`];
    }
    return marks.flatMap((mark) => {
      const room = mark.closest('li')!;
      const name = room.querySelector('a')!.getAttribute('aria-label');
      const at = mark.getBoundingClientRect();
      const around = room.getBoundingClientRect();
      const inside =
        at.left >= around.left &&
        at.right <= around.right &&
        at.top >= around.top &&
        at.bottom <= around.bottom;
      const covered = texts.filter(
        ({ box }) =>
          at.left < box.right && at.right > box.left && at.top < box.bottom && at.bottom > box.top,
      );
      return [
        ...(inside ? [] : [`${name}: the mark leaves the room`]),
        ...covered.map(({ text }) => `${name}: the mark covers "${text}"`),
      ];
    });
  });
}
