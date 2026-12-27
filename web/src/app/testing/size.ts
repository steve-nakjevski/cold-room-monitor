import { vi } from 'vitest';

/** Gives every measured element this width, because the test page has no layout. */
export function stubWidth(width: number): void {
  vi.stubGlobal(
    'ResizeObserver',
    class {
      constructor(private readonly measured: (entries: unknown[]) => void) {}

      observe(): void {
        this.measured([{ contentRect: { width } }]);
      }

      disconnect(): void {
        return;
      }
    },
  );
}
