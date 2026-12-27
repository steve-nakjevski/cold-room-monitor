import { Component, computed, inject, resource } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Auth } from '../data/auth';
import { Backend } from '../data/backend';
import { Live, reloading } from '../data/live';
import { Room, RoomState } from '../data/room.model';
import { dayAndTime, spokenTemperature, timeWithSeconds } from '../shared/format';
import { Icon } from '../shared/icon';
import { LimitsMark } from '../shared/limits-mark';
import { LoadProblem } from '../shared/load-problem';
import { onPhone } from '../shared/phone';
import { StateBadge, stateWords } from '../shared/state-badge';
import { Temperature } from '../shared/temperature';

interface Cell {
  room: Room;
  lastReading: string | null;
  /** The whole cell in one sentence, for a screen reader. */
  spoken: string;
}

const needsAttention: RoomState[] = ['alarm', 'noData', 'outsideLimits'];
const placeholders = [1, 2, 3, 4, 5, 6, 7, 8];

/** All rooms at a glance, with the ones that need somebody on top. */
@Component({
  selector: 'app-overview-page',
  imports: [Icon, LimitsMark, LoadProblem, RouterLink, StateBadge, Temperature],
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

  protected readonly phone = onPhone();
  protected readonly placeholders = placeholders;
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

  constructor() {
    inject(Live).watchRooms(reloading(this.loaded));
  }
}

function cell(room: Room, now: Date): Cell {
  const at = room.latestReadingAt;
  const today = at?.toDateString() === now.toDateString();
  const lastReading = at ? (today ? timeWithSeconds(at) : dayAndTime(at, now)) : null;

  const reading =
    room.currentTemperature === null
      ? 'no reading yet'
      : `${spokenTemperature(room.currentTemperature)} degrees`;
  const allowed = `allowed ${spokenTemperature(room.lowestAllowed)} to ${spokenTemperature(room.highestAllowed)}`;
  const spoken = [`Room ${room.id}`, room.name, reading, stateWords[room.state], allowed];
  if (lastReading) {
    spoken.push(`last reading ${lastReading}`);
  }

  return { room, lastReading, spoken: spoken.join(', ') };
}
