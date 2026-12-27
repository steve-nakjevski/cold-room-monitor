import {
  afterNextRender,
  Component,
  computed,
  ElementRef,
  inject,
  Injector,
  linkedSignal,
  resource,
  signal,
  viewChild,
} from '@angular/core';
import { MatTab, MatTabGroup, MatTabLabel } from '@angular/material/tabs';
import { Alarm } from '../data/alarm.model';
import { Auth } from '../data/auth';
import { Backend } from '../data/backend';
import { Live, reloading } from '../data/live';
import { timeWithSeconds } from '../shared/format';
import { LoadProblem } from '../shared/load-problem';
import { AlarmTable } from './alarm-table';

interface Lists {
  open: Alarm[];
  past: Alarm[];
  at: Date;
}

/** The server sends no more past alarms than this. */
const mostPast = 100;
const placeholders = [1, 2, 3];

/** All alarms: the ones that still need somebody, and the past ones. */
@Component({
  selector: 'app-alarms-page',
  imports: [AlarmTable, LoadProblem, MatTab, MatTabGroup, MatTabLabel],
  templateUrl: './alarms-page.html',
  styleUrl: './alarms-page.scss',
  host: { class: 'page' },
})
export class AlarmsPage {
  private readonly auth = inject(Auth);
  private readonly backend = inject(Backend);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly title = viewChild.required<ElementRef<HTMLElement>>('title');

  protected readonly loaded = resource({
    loader: async (): Promise<Lists> => {
      const [open, past] = await this.auth.whileLoggedIn(
        Promise.all([this.backend.alarms('open'), this.backend.alarms('past')]),
      );
      return { open, past, at: this.backend.now() };
    },
  });
  /** The last lists that arrived. A reload that fails must not take an open form away. */
  protected readonly lists = linkedSignal<Lists | null, Lists | null>({
    source: () => (this.loaded.hasValue() ? this.loaded.value() : null),
    computation: (arrived, previous) => arrived ?? previous?.value ?? null,
  });

  protected readonly placeholders = placeholders;
  protected readonly mostPast = mostPast;
  protected readonly updated = computed(() => {
    const lists = this.lists();
    return lists && timeWithSeconds(lists.at);
  });

  /** The alarms somebody is writing a note for, as they were when the form opened. */
  protected readonly confirming = signal<Alarm[]>([]);
  /** The open alarms, and those that left the list while their form is still open. */
  protected readonly open = computed(() => {
    const { open, past } = this.lists() ?? { open: [], past: [] };
    const kept = this.confirming()
      .filter((alarm) => !open.some(({ id }) => id === alarm.id))
      .map((alarm) => past.find(({ id }) => id === alarm.id) ?? alarm);
    return kept.length === 0 ? open : [...open, ...kept].sort(newestFirst);
  });
  protected readonly done = signal('');

  private readonly fresh = reloading(this.loaded);

  constructor() {
    inject(Live).watchAlarms(this.fresh);
  }

  protected loadAgain(): void {
    this.fresh.changed();
  }

  protected openForm(alarm: Alarm): void {
    this.done.set('');
    this.confirming.update((alarms) => [...alarms, alarm]);
  }

  protected closeForm({ id }: Alarm): void {
    this.confirming.update((alarms) => alarms.filter((alarm) => alarm.id !== id));

    // The focused button is gone with the form.
    afterNextRender(
      () => {
        const button = this.host.nativeElement.querySelector<HTMLElement>(`#confirm-${id}`);
        (button ?? this.title().nativeElement).focus();
      },
      { injector: this.injector },
    );
  }

  protected showConfirmed(confirmed: Alarm): void {
    this.lists.update(
      (lists) =>
        lists && {
          ...lists,
          open: lists.open.map((alarm) => (alarm.id === confirmed.id ? confirmed : alarm)),
        },
    );
    this.closeForm(confirmed);
    this.loadAgain();

    const where = confirmed.endedAt
      ? 'It is now under Past.'
      : 'It stays under Open until it ends.';
    this.done.set(`Alarm in room ${confirmed.roomId} ${confirmed.roomName} confirmed. ${where}`);
  }
}

function newestFirst(one: Alarm, other: Alarm): number {
  return other.startedAt.getTime() - one.startedAt.getTime() || other.id - one.id;
}
