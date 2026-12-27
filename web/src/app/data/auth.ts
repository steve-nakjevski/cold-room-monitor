import { inject, Service, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Backend, NotLoggedInError } from './backend';
import { Session } from './session.model';

/** Who is logged in. The live connection is open exactly as long as somebody is. */
@Service()
export class Auth {
  private readonly backend = inject(Backend);
  private readonly router = inject(Router);

  private readonly current = signal<Session | null>(null);
  readonly session = this.current.asReadonly();

  private asked: Promise<void> | null = null;

  /** Asks the server once who is logged in. An ask that failed is made again the next time. */
  load(): Promise<void> {
    this.asked ??= this.backend.session().then(
      (session) => this.start(session),
      (error: unknown) => {
        this.asked = null;
        throw error;
      },
    );
    return this.asked;
  }

  /** False when the email or the password is wrong. */
  async logIn(email: string, password: string): Promise<boolean> {
    // The server refuses a login without the antiforgery token, and the session answer brings it.
    await this.load();

    const session = await this.backend.login(email, password);
    this.start(session);
    return session !== null;
  }

  /** False when the server did not answer. The user stays logged in then. */
  async logOut(): Promise<boolean> {
    await this.backend.disconnect();
    try {
      await this.backend.logout();
    } catch (error) {
      if (!(error instanceof NotLoggedInError)) {
        void this.backend.connect();
        return false;
      }
    }
    await this.end();
    return true;
  }

  /** Passes the answer on. On "not logged in" it also shows the login page. */
  async whileLoggedIn<T>(answer: Promise<T>): Promise<T> {
    try {
      return await answer;
    } catch (error) {
      if (error instanceof NotLoggedInError) {
        await this.backend.disconnect();
        await this.end();
      }
      throw error;
    }
  }

  /** Asks the server again. When nobody is logged in any more, it shows the login page. */
  async stillLoggedIn(): Promise<boolean> {
    if (await this.backend.session()) {
      return true;
    }
    await this.backend.disconnect();
    await this.end();
    return false;
  }

  private start(session: Session | null): void {
    this.current.set(session);
    if (session) {
      void this.backend.connect();
    }
  }

  private async end(): Promise<void> {
    this.current.set(null);
    this.asked = Promise.resolve();
    await this.router.navigateByUrl('/login');
  }
}
