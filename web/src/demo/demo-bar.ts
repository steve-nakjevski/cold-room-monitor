import { Component, computed, inject } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { time } from '../app/shared/format';
import { DemoBackend, demoDoor, timesFaster } from './demo-backend';
import { Warehouse } from './warehouse';

const minute = 60_000;

interface Next {
  text: string;
  /** Real time until it happens, for the visitor who waits. */
  milliseconds?: number;
}

/** Says that this is a demo, on every page, and leads through what can be tried. */
@Component({
  selector: 'app-demo-bar',
  imports: [MatButton],
  template: `
    <aside aria-label="Demo">
      <p class="note">
        <b>Demo.</b> Invented data, runs only in your browser. {{ now() }}, {{ timesFaster }} times
        faster than real time.
      </p>
      <!-- The countdown stays outside, so a screen reader is not interrupted every few seconds. -->
      <p class="next">
        <span role="status">{{ next().text }}</span>
        @if (countdown(); as seconds) {
          about {{ seconds }} seconds from now.
        }
      </p>
      <div class="buttons">
        <button matButton="outlined" type="button" (click)="useDoor()">
          {{ doorOpen() ? 'Close' : 'Open' }} the door in room {{ demoDoor }}
        </button>
        <button matButton="outlined" type="button" (click)="useConnection()">
          {{ connected() ? 'Cut the connection' : 'Connect again' }}
        </button>
      </div>
    </aside>
  `,
  styleUrl: './demo-bar.scss',
})
export class DemoBar {
  private readonly backend = inject(DemoBackend);

  protected readonly timesFaster = timesFaster;
  protected readonly demoDoor = demoDoor;

  private readonly warehouse = computed(() => ({
    at: this.backend.time(),
    ...glance(this.backend.warehouse),
  }));
  protected readonly now = computed(() => time(this.warehouse().at));
  protected readonly doorOpen = computed(() => this.warehouse().doorOpen);
  protected readonly connected = computed(() => this.warehouse().connected);
  protected readonly next = computed<Next>(() => {
    const next = this.warehouse().next;
    return this.backend.loggedInAs()
      ? next
      : {
          text: 'Any email and password will do. Nothing you type here is checked, sent or kept.',
        };
  });
  protected readonly countdown = computed(() => {
    const { milliseconds } = this.next();
    return milliseconds === undefined ? null : Math.max(5, Math.ceil(milliseconds / 5000) * 5);
  });

  protected useDoor(): void {
    if (this.doorOpen()) {
      this.backend.closeDoor();
    } else {
      this.backend.openDoor();
    }
  }

  protected useConnection(): void {
    if (this.connected()) {
      this.backend.cutConnection();
    } else {
      this.backend.connectAgain();
    }
  }
}

function glance(warehouse: Warehouse): { doorOpen: boolean; connected: boolean; next: Next } {
  return {
    doorOpen: warehouse.room(demoDoor)!.doorOpen,
    connected: warehouse.connected,
    next: whatIsNext(warehouse),
  };
}

function whatIsNext(warehouse: Warehouse): Next {
  const { doorOpen, rules } = warehouse.room(demoDoor)!;
  const alarm = rules.openAlarm('temperature');
  const waiting = warehouse.alarms.map(({ raised }) => raised).filter((each) => !each.confirmedAt);

  if (!warehouse.connected) {
    return rules.openAlarm('noData')
      ? {
          text: 'No data from any room. The readings are saved at the warehouse until you connect again.',
        }
      : {
          text: 'The sensors no longer reach the server. All rooms show no data after 5 minutes,',
          milliseconds: realTimeUntil(rules.latestReadingAt!, 5, warehouse),
        };
  }

  if (alarm && !doorOpen) {
    return { text: `The door is closed. Room ${demoDoor} cools down, then the alarm ends.` };
  }
  if (alarm) {
    return alarm.confirmedAt
      ? { text: 'The alarm is confirmed. Close the door, and it ends.' }
      : { text: `Room ${demoDoor} is in alarm. Open Alarms and confirm it with a note.` };
  }
  if (doorOpen) {
    return {
      text: `The door in room ${demoDoor} is open. An alarm starts after 10 minutes outside the limits,`,
      // The room needs a little more than two minutes to get warm.
      milliseconds: rules.outsideSince
        ? realTimeUntil(rules.outsideSince, 10, warehouse)
        : realTimeUntil(warehouse.now, 12.5, warehouse),
    };
  }

  const silences = waiting.filter((each) => each.type === 'noData').length;
  if (silences > 0) {
    const alarms =
      silences === 1 ? 'One alarm is over and waits' : `The ${silences} alarms are over and wait`;
    return { text: `All saved readings arrived, none is missing. ${alarms} in Alarms.` };
  }
  if (waiting.length > 0) {
    return {
      text: `The alarm of room ${demoDoor} is over. It stays in Alarms until you confirm it.`,
    };
  }
  return {
    text: `Open the door and room ${demoDoor} goes into alarm, about 40 seconds later.`,
  };
}

function realTimeUntil(from: Date, minutes: number, warehouse: Warehouse): number {
  return (from.getTime() + minutes * minute - warehouse.now.getTime()) / timesFaster;
}
