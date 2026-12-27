export type AlarmType = 'temperature' | 'noData';

export interface Alarm {
  id: number;
  roomId: number;
  roomName: string;
  type: AlarmType;
  startedAt: Date;
  endedAt: Date | null;
  confirmedAt: Date | null;
  confirmedBy: string | null;
  note: string | null;
}
