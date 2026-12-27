import type { Page } from '@playwright/test';

/** Lists every visible text whose colour is less than 4.5 to 1 against what is behind it. */
export function textsHardToRead(page: Page): Promise<string[]> {
  return page.evaluate(() => {
    // The browser does the mixing: it paints the colours on one pixel and we read it back.
    const pixel = document.createElement('canvas').getContext('2d', { willReadFrequently: true })!;

    function paint(colours: string[]): number[] {
      pixel.clearRect(0, 0, 1, 1);
      for (const colour of colours) {
        pixel.fillStyle = colour;
        pixel.fillRect(0, 0, 1, 1);
      }
      return [...pixel.getImageData(0, 0, 1, 1).data.slice(0, 3)];
    }

    function brightness(rgb: number[]): number {
      const [red, green, blue] = rgb.map((value) => {
        const part = value / 255;
        return part <= 0.04045 ? part / 12.92 : ((part + 0.055) / 1.055) ** 2.4;
      });
      return 0.2126 * red + 0.7152 * green + 0.0722 * blue;
    }

    /** Clipped away, so only a screen reader gets it. */
    function clipped(element: Element | null): boolean {
      return (
        element !== null &&
        (getComputedStyle(element).clipPath === 'inset(50%)' || clipped(element.parentElement))
      );
    }

    /** The left end, the middle and the right end of every line of the text. */
    function pointsOn(element: Element): { x: number; y: number }[] {
      return [...element.childNodes]
        .filter((node) => node.nodeType === Node.TEXT_NODE && node.textContent?.trim())
        .flatMap((node) => {
          const range = document.createRange();
          range.selectNodeContents(node);
          return [...range.getClientRects()];
        })
        .filter((line) => line.width > 2)
        .flatMap((line) =>
          [line.left + 1, line.left + line.width / 2, line.right - 1].map((x) => ({
            x,
            y: line.top + line.height / 2,
          })),
        );
    }

    /** The colours under the text at one point, the lowest first. */
    function behind(element: Element, x: number, y: number): string[] | null {
      const stack = document.elementsFromPoint(x, y);
      const own = stack.indexOf(element);
      if (own < 0) {
        return null;
      }
      const colours = stack.slice(own).map((at) => {
        const style = getComputedStyle(at);
        return at instanceof SVGRectElement ? style.fill : style.backgroundColor;
      });
      return [...colours, getComputedStyle(document.body).backgroundColor].reverse();
    }

    /** The lowest contrast along the text, or 0 when no part of it can be seen. */
    function contrast(element: Element): number {
      element.scrollIntoView({ block: 'center', inline: 'center', behavior: 'instant' });
      const style = getComputedStyle(element);
      const colour = element instanceof SVGElement ? style.fill : style.color;
      const found = pointsOn(element)
        .map(({ x, y }) => behind(element, x, y))
        .filter((colours) => colours !== null)
        .map((colours) => {
          const levels = [paint(colours), paint([...colours, colour])].map(brightness);
          return (Math.max(...levels) + 0.05) / (Math.min(...levels) + 0.05);
        });
      return found.length > 0 ? Math.min(...found) : 0;
    }

    // Some elements let the pointer through. They would be missing from what lies at a point.
    const reachable = document.createElement('style');
    reachable.textContent = '* { pointer-events: auto !important; }';
    document.head.append(reachable);

    const elements = [...document.body.querySelectorAll('*')].filter(
      (element) =>
        element.checkVisibility({ visibilityProperty: true, opacityProperty: true }) &&
        !clipped(element) &&
        [...element.childNodes].some(
          (node) => node.nodeType === Node.TEXT_NODE && node.textContent?.trim(),
        ),
    );
    if (elements.length === 0) {
      return ['There is no text on the page.'];
    }
    const hard = elements
      .map((element) => ({ text: element.textContent?.trim(), contrast: contrast(element) }))
      .filter((found) => found.contrast < 4.5)
      .map((found) => `${found.text}: ${found.contrast.toFixed(2)}`);
    reachable.remove();
    window.scrollTo(0, 0);
    return hard;
  });
}
