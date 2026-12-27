import { Component, inject, signal } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { isActive, Router, RouterLink, RouterOutlet } from '@angular/router';
import { Auth } from '../data/auth';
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

  protected readonly session = this.auth.session;
  protected readonly onAlarms = isActive('/alarms', inject(Router));
  protected readonly logOutFailed = signal(false);

  protected async logOut(): Promise<void> {
    this.logOutFailed.set(false);
    this.logOutFailed.set(!(await this.auth.logOut()));
  }
}
