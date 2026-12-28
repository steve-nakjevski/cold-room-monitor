import { NgTemplateOutlet } from '@angular/common';
import { Component, computed, inject, resource } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Auth } from '../data/auth';
import { Backend } from '../data/backend';
import { Live, reloading } from '../data/live';
import { Room, RoomState } from '../data/room.model';
import { spokenTemperature, temperature, timeOrDay, timeWithSeconds } from '../shared/format';
import { Icon } from '../shared/icon';
import { LoadProblem } from '../shared/load-problem';
import { StateBadge, stateIcon, stateWords } from '../shared/state-badge';
import { Temperature } from '../shared/temperature';
import { RoomMark } from './room-mark';

interface Cell {
  room: Room;
  lastReading: string | null;
  /** Only for a room outside its limits, where the range explains the number. */
  allowed: string | null;
  /** The whole cell in one sentence, for a screen reader. */
  spoken: string;
}

const needsAttention: RoomState[] = ['alarm', 'noData', 'outsideLimits'];
const placeholders = Array.from({ length: 12 }, (_, index) => index);

/** All rooms on one band, with the ones that need somebody named on top. */
@Component({
  selector: 'app-overview-page',
  imports: [Icon, LoadProblem, NgTemplateOutlet, RoomMark, RouterLink, StateBadge, Temperature],
  templateUrl: './overview-page.html',
  styleUrl: './overview-page.scss',
  host: { class: 'page' },
})
export class OverviewPage {
  private readonly auth = inject(Auth);
  private readonly backend = inject(Backend);

  protected readonly loaded = resource({
    loader: async () => {
      const rooms = await this.auth.whileLoggedIn(this.backend.rooms());
      return { rooms, at: this.backend.now() };
    },
  });

  protected readonly placeholders = placeholders;
  protected readonly stateIcon = stateIcon;
  protected readonly stateWords = stateWords;

  protected readonly updated = computed(() =>
    this.loaded.hasValue() ? timeWithSeconds(this.loaded.value().at) : null,
  );
  protected readonly cells = computed(() => {
    if (!this.loaded.hasValue()) {
      return [];
    }
    const { rooms, at } = this.loaded.value();
    return rooms.map((room) => cell(room, at));
  });
  protected readonly attention = computed(() => {
    const rooms = this.cells().map((cell) => cell.room);
    return needsAttention.flatMap((state) => rooms.filter((room) => room.state === state));
  });
  protected readonly heading = computed(() => {
    const all = this.cells().length;
    const some = this.attention().length;
    if (all === 0) {
      return 'Rooms';
    }
    return some === 0
      ? `All ${all} rooms are normal.`
      : `${some} of ${all} rooms ${some === 1 ? 'needs' : 'need'} attention`;
  });

  constructor() {
    inject(Live).watchRooms(reloading(this.loaded));
  }
}

function cell(room: Room, now: Date): Cell {
  const at = room.latestReadingAt;
  const lastReading = at && timeOrDay(at, now, timeWithSeconds);

  const outside = room.state === 'alarm' || room.state === 'outsideLimits';
  const allowed = outside
    ? `${temperature(room.lowestAllowed)} to ${temperature(room.highestAllowed)}`
    : null;

  const reading =
    room.currentTemperature === null
      ? 'no reading yet'
      : `${spokenTemperature(room.currentTemperature)} degrees`;
  const range = `allowed ${spokenTemperature(room.lowestAllowed)} to ${spokenTemperature(room.highestAllowed)}`;
  const spoken = [`Room ${room.id}`, room.name, reading, stateWords[room.state], range];
  if (lastReading) {
    spoken.push(`last reading ${lastReading}`);
  }

  return { room, lastReading, allowed, spoken: spoken.join(', ') };
}
