import { Component, computed, inject, resource } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Alarm } from '../data/alarm.model';
import { Auth } from '../data/auth';
import { Backend } from '../data/backend';
import { Live, reloading } from '../data/live';
import { Reading } from '../data/reading.model';
import { Room } from '../data/room.model';
import { temperature, timeOrDay, timeWithSeconds } from '../shared/format';
import { Icon } from '../shared/icon';
import { LimitsMark } from '../shared/limits-mark';
import { LoadProblem } from '../shared/load-problem';
import { StateBadge } from '../shared/state-badge';
import { Temperature } from '../shared/temperature';
import { TemperatureChart } from './temperature-chart';

const day = 24 * 60 * 60 * 1000;

/** One room: how it is now and how the last 24 hours went. */
@Component({
  selector: 'app-room-page',
  imports: [Icon, LimitsMark, LoadProblem, RouterLink, StateBadge, Temperature, TemperatureChart],
  templateUrl: './room-page.html',
  styleUrl: './room-page.scss',
  host: { class: 'page' },
})
export class RoomPage {
  private readonly auth = inject(Auth);
  private readonly backend = inject(Backend);

  protected readonly number = inject(ActivatedRoute).snapshot.paramMap.get('id');
  private readonly id = Number(this.number);
  /** What the chart has so far, so a live update asks only for the readings after it. */
  private known: Reading[] = [];

  protected readonly loaded = resource({
    loader: async () => {
      const [room, alarms] = await this.auth.whileLoggedIn(
        Promise.all([this.backend.room(this.id), this.backend.alarms('open')]),
      );
      const ongoing = alarms.filter((alarm) => alarm.roomId === this.id && !alarm.endedAt);
      return { room, ongoing, at: this.backend.now() };
    },
  });
  protected readonly chart = resource({ loader: () => this.loadReadings() });

  protected readonly room = computed(() =>
    this.loaded.hasValue() ? this.loaded.value().room : null,
  );
  protected readonly facts = computed(() => {
    if (!this.loaded.hasValue()) {
      return null;
    }
    const { room, ongoing, at } = this.loaded.value();
    return (
      room && {
        allowed: `${temperature(room.lowestAllowed)} to ${temperature(room.highestAllowed)} °C`,
        lastReading: room.latestReadingAt && timeOrDay(room.latestReadingAt, at, timeWithSeconds),
        alarms: ongoing.map((alarm) => ({ id: alarm.id, text: inWords(alarm, room, at) })),
      }
    );
  });

  private readonly fresh = reloading(this.loaded, this.chart);

  constructor() {
    inject(Live).watchRooms({ ...this.fresh, reconnected: () => this.startOver() }, this.id);
  }

  protected loadAgain(): void {
    this.fresh.changed();
  }

  /** Readings the collector held back are older than the newest one here. */
  private startOver(): void {
    this.known = [];
    this.fresh.reconnected();
  }

  private async loadReadings(): Promise<{ readings: Reading[]; at: Date }> {
    const known = this.known;
    const added = await this.auth.whileLoggedIn(
      this.backend.readings(this.id, known.at(-1)?.measuredAt),
    );

    const at = this.backend.now();
    const from = new Date(at.getTime() - day);
    const readings = [...known, ...added].filter((reading) => reading.measuredAt >= from);
    // The page may have started over while this answer was on its way.
    if (this.known === known) {
      this.known = readings;
    }
    return { readings, at };
  }
}

function inWords(alarm: Alarm, room: Room, now: Date): string {
  const since = `since ${timeOrDay(alarm.startedAt, now)}`;
  if (alarm.type === 'noData') {
    return `No data ${since}`;
  }
  const cold = room.currentTemperature !== null && room.currentTemperature < room.lowestAllowed;
  return `${cold ? 'Too cold' : 'Too warm'} ${since}`;
}
