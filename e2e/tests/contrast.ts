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

    function contrast(element: Element): number {
      const behind: string[] = [];
      for (let at: Element | null = element; at; at = at.parentElement) {
        behind.unshift(getComputedStyle(at).backgroundColor);
      }
      const style = getComputedStyle(element);
      const colour = element instanceof SVGElement ? style.fill : style.color;
      const levels = [paint(behind), paint([...behind, colour])].map(brightness);
      return (Math.max(...levels) + 0.05) / (Math.min(...levels) + 0.05);
    }

    const elements = [...document.body.querySelectorAll('*')].filter(
      (element) =>
        element.checkVisibility({ visibilityProperty: true, opacityProperty: true }) &&
        [...element.childNodes].some(
          (node) => node.nodeType === Node.TEXT_NODE && node.textContent?.trim(),
        ),
    );
    if (elements.length === 0) {
      return ['There is no text on the page.'];
    }
    return elements
      .map((element) => ({ text: element.textContent?.trim(), contrast: contrast(element) }))
      .filter((found) => found.contrast < 4.5)
      .map((found) => `${found.text}: ${found.contrast.toFixed(2)}`);
  });
}
