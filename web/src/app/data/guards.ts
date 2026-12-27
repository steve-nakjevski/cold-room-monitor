import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { Auth } from './auth';

/** Lets only a logged in user through. Everybody else gets the login page. */
export const loggedIn: CanActivateFn = async () => {
  const auth = inject(Auth);
  const router = inject(Router);

  await auth.load().catch(() => undefined);
  return auth.session() ? true : router.parseUrl('/login');
};

/** The login page is only for somebody who is not logged in yet. */
export const loggedOut: CanActivateFn = async () => {
  const auth = inject(Auth);
  const router = inject(Router);

  await auth.load().catch(() => undefined);
  return auth.session() ? router.parseUrl('/') : true;
};
