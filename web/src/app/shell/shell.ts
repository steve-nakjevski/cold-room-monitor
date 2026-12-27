import { Component, computed, inject, resource, signal } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { isActive, Router, RouterLink, RouterOutlet } from '@angular/router';
import { Auth } from '../data/auth';
import { Backend } from '../data/backend';
import { Live, reloading } from '../data/live';
import { timeWithSeconds } from '../shared/format';
import { Icon } from '../shared/icon';
import { TopBar } from '../shared/top-bar';

/** What every screen behind the login shares: the name, the two lists and the way out. */
@Component({
  selector: 'app-shell',
  imports: [Icon, MatButton, RouterLink, RouterOutlet, TopBar],
  templateUrl: './shell.html',
  styleUrl: './shell.scss',
})
export class Shell {
  private readonly auth = inject(Auth);
  private readonly backend = inject(Backend);
  private readonly live = inject(Live);

  private readonly openAlarms = resource({
    loader: () => this.auth.whileLoggedIn(this.backend.alarms('open')),
  });

  protected readonly session = this.auth.session;
  protected readonly onAlarms = isActive('/alarms', inject(Router));
  protected readonly logOutFailed = signal(false);
  protected readonly connectionLost = this.live.lost;

  /** Nothing is shown when the number is not known. The Alarms screen says what went wrong. */
  protected readonly alarmCount = computed(() =>
    this.openAlarms.hasValue() ? this.openAlarms.value().length : 0,
  );

  protected readonly lastUpdate = computed(() => {
    const at = this.live.lastUpdate();
    return at ? timeWithSeconds(at) : null;
  });

  constructor() {
    this.live.watchAlarms(reloading(this.openAlarms));
  }

  protected async logOut(): Promise<void> {
    this.logOutFailed.set(false);
    this.logOutFailed.set(!(await this.auth.logOut()));
  }
}
