import { Component, inject, signal } from '@angular/core';
import { form, FormField, required, submit } from '@angular/forms/signals';
import { MatButton } from '@angular/material/button';
import { MatError, MatFormField } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { Router } from '@angular/router';
import { Auth } from '../data/auth';
import { Icon } from '../shared/icon';
import { TopBar } from '../shared/top-bar';

@Component({
  selector: 'app-login-page',
  imports: [FormField, Icon, MatButton, MatError, MatFormField, MatInput, TopBar],
  templateUrl: './login-page.html',
  styleUrl: './login-page.scss',
})
export class LoginPage {
  private readonly auth = inject(Auth);
  private readonly router = inject(Router);

  private readonly typed = signal({ email: '', password: '' });
  protected readonly form = form(this.typed, (path) => {
    required(path.email, { message: 'Enter your email.' });
    required(path.password, { message: 'Enter your password.' });
  });
  protected readonly problem = signal('');

  protected logIn(): void {
    if (this.form().submitting()) {
      return;
    }

    void submit(this.form, async () => {
      this.problem.set('');
      const { email, password } = this.typed();
      try {
        if (await this.auth.logIn(email.trim(), password)) {
          await this.router.navigateByUrl('/');
        } else {
          this.problem.set('The email or password is wrong.');
        }
      } catch {
        this.problem.set('The server did not answer. Try again.');
      }
    });
  }
}
