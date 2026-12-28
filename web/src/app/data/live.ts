import { computed, DestroyRef, effect, inject, Service, signal, untracked } from '@angular/core';
import { Auth } from './auth';
import { Backend, ConnectionState } from './backend';

/** What a screen hands over to be kept fresh. */
export interface Watch {
  /** The server said this changed. */
  changed(): void;
  /** The connection was away, so anything may have changed. */
  reconnected(): void;
  loading(): boolean;
}

/**
 * A watch for screens that load everything again in both cases. Call it where `inject` works.
 * A resource ignores a reload while it is loading, and that load may have missed the change,
 * so such a reload is made up for when the load is over.
 */
export function reloading(...resources: { reload(): boolean; isLoading(): boolean }[]): Watch {
  const owed = signal(false);
  const busy = (): boolean => resources.some((resource) => resource.isLoading());
  const reload = (): void => {
    const started = resources.map((resource) => resource.reload());
    owed.set(started.includes(false));
  };

  effect(() => {
    if (owed() && !busy()) {
      untracked(reload);
    }
  });

  return { changed: reload, reconnected: reload, loading: () => owed() || busy() };
}

const waitsBetweenTries = [1000, 2000, 5000, 10_000];
const bundledFor = 1000;

/**
 * Keeps the screens in step with the server. It passes on the live messages, at most one
 * reload a second for each screen, and brings a lost connection back.
 */
@Service()
export class Live {
  private readonly backend = inject(Backend);
  private readonly auth = inject(Auth);

  private readonly phase = signal<'live' | 'away' | 'catchingUp'>('live');
  private readonly heardAt = signal<Date | null>(null);
  private readonly watches = new Set<Watch>();
  private nextTry: ReturnType<typeof setTimeout> | undefined;
  private wasConnected = untracked(this.backend.connection) === 'connected';

  /** True from the moment the connection drops until it is back and the screens are fresh. */
  readonly lost = computed(() => this.phase() !== 'live');
  /** When the server was last heard over the live connection. */
  readonly lastUpdate = this.heardAt.asReadonly();

  constructor() {
    this.backend.onRoomChanged(() => this.heard());
    this.backend.onAlarmChanged(() => this.heard());

    effect(() => {
      const state = this.backend.connection();
      untracked(() => this.follow(state));
    });

    effect(() => {
      const caughtUp = ![...this.watches].some((watch) => watch.loading());
      if (this.phase() === 'catchingUp' && caughtUp) {
        this.phase.set('live');
      }
    });
  }

  /** Call both where `inject` works. The watching ends with the screen. */
  watchRooms(watch: Watch, roomId?: number): void {
    this.add(watch, (changed) =>
      this.backend.onRoomChanged((id) => {
        if (roomId === undefined || id === roomId) {
          changed();
        }
      }),
    );
  }

  watchAlarms(watch: Watch): void {
    this.add(watch, (changed) => this.backend.onAlarmChanged(changed));
  }

  private add(watch: Watch, listen: (changed: () => void) => () => void): void {
    let waiting: ReturnType<typeof setTimeout> | undefined;
    const stop = listen(() => {
      // A room that sends every ten seconds, times twelve rooms, must not reload a screen
      // twelve times. The first message opens a second, the reload comes at its end.
      waiting ??= setTimeout(() => {
        waiting = undefined;
        // After a loss the reconnect reloads everything anyway.
        if (this.backend.connection() === 'connected') {
          watch.changed();
        }
      }, bundledFor);
    });

    this.watches.add(watch);
    inject(DestroyRef).onDestroy(() => {
      stop();
      clearTimeout(waiting);
      this.watches.delete(watch);
    });
  }

  private follow(state: ConnectionState): void {
    if (state === 'lost' && this.phase() !== 'away') {
      this.phase.set('away');
      this.tryLater(0);
    } else if (state === 'connected') {
      this.heard();
      if (this.phase() === 'away') {
        this.phase.set('catchingUp');
        this.watches.forEach((watch) => watch.reconnected());
      } else if (!this.wasConnected) {
        // No message told about what changed between the first load and now.
        this.watches.forEach((watch) => watch.changed());
      }
    } else if (state === 'closed') {
      clearTimeout(this.nextTry);
      this.phase.set('live');
      this.heardAt.set(null);
    }
    this.wasConnected = state === 'connected';
  }

  private tryLater(tries: number): void {
    const wait = waitsBetweenTries[Math.min(tries, waitsBetweenTries.length - 1)];
    clearTimeout(this.nextTry);
    this.nextTry = setTimeout(() => void this.tryAgain(tries + 1), wait);
  }

  private async tryAgain(tries: number): Promise<void> {
    // A login that ran out while the connection was away must lead to the login page.
    const loggedIn = await this.auth.stillLoggedIn().catch(() => null);

    // The user may have logged out while the question was on its way.
    if (this.backend.connection() !== 'lost') {
      return;
    }
    if (loggedIn) {
      await this.backend.connect();
    }
    if (this.backend.connection() === 'lost') {
      this.tryLater(tries);
    }
  }

  private heard(): void {
    this.heardAt.set(this.backend.now());
  }
}
