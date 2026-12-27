export type RoomState = 'normal' | 'outsideLimits' | 'alarm' | 'noData';

export interface Room {
  id: number;
  name: string;
  lowestAllowed: number;
  highestAllowed: number;
  currentTemperature: number | null;
  latestReadingAt: Date | null;
  state: RoomState;
}
