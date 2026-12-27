import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { FakeBackend } from '../testing/fake-backend';
import { Auth } from './auth';
import { Backend, NoAnswerError, NotLoggedInError } from './backend';

@Component({ template: '' })
class Blank {}

describe('Auth', () => {
  let backend: FakeBackend;
  let auth: Auth;
  let router: Router;

  beforeEach(async () => {
    backend = new FakeBackend();
    TestBed.configureTestingModule({
      providers: [
        { provide: Backend, useValue: backend },
        provideRouter([
          { path: 'login', component: Blank },
          { path: '', component: Blank },
        ]),
      ],
    });
    auth = TestBed.inject(Auth);
    router = TestBed.inject(Router);
    await router.navigateByUrl('/');
  });

  describe('load', () => {
    it('knows who is logged in and opens the live connection', async () => {
      await auth.load();

      expect(auth.session()).toEqual({ email: 'maria@example.com' });
      expect(backend.calls).toEqual(['session', 'connect']);
    });

    it('opens no live connection when nobody is logged in', async () => {
      backend.currentSession = null;

      await auth.load();

      expect(auth.session()).toBeNull();
      expect(backend.calls).toEqual(['session']);
    });

    it('asks the server only once', async () => {
      await Promise.all([auth.load(), auth.load()]);
      await auth.load();

      expect(backend.count('session')).toBe(1);
    });

    it('asks again after the server did not answer', async () => {
      backend.failure = new NoAnswerError();
      await expect(auth.load()).rejects.toBeInstanceOf(NoAnswerError);

      backend.failure = null;
      await auth.load();

      expect(auth.session()).toEqual({ email: 'maria@example.com' });
    });
  });

  describe('logIn', () => {
    beforeEach(() => {
      backend.currentSession = null;
    });

    it('asks for the session first, because that answer carries the antiforgery token', async () => {
      await auth.logIn('maria@example.com', 'right');

      expect(backend.calls).toEqual(['session', 'login maria@example.com', 'connect']);
    });

    it('keeps the session and says it worked', async () => {
      const worked = await auth.logIn('maria@example.com', 'right');

      expect(worked).toBe(true);
      expect(auth.session()).toEqual({ email: 'maria@example.com' });
    });

    it('says a wrong password did not work and opens no live connection', async () => {
      const worked = await auth.logIn('maria@example.com', 'wrong');

      expect(worked).toBe(false);
      expect(auth.session()).toBeNull();
      expect(backend.count('connect')).toBe(0);
    });

    it('passes on that the server did not answer', async () => {
      backend.failure = new NoAnswerError();

      await expect(auth.logIn('maria@example.com', 'right')).rejects.toBeInstanceOf(NoAnswerError);
      expect(auth.session()).toBeNull();
    });
  });

  describe('logOut', () => {
    beforeEach(async () => {
      await auth.load();
      backend.calls.length = 0;
    });

    it('closes the live connection before it logs out', async () => {
      await auth.logOut();

      expect(backend.calls).toEqual(['disconnect', 'logout']);
      expect(backend.connection()).toBe('closed');
    });

    it('forgets the session and shows the login page', async () => {
      const worked = await auth.logOut();

      expect(worked).toBe(true);
      expect(auth.session()).toBeNull();
      expect(router.url).toBe('/login');
    });

    it('stays logged in and connects again when the server did not answer', async () => {
      backend.failure = new NoAnswerError();

      const worked = await auth.logOut();

      expect(worked).toBe(false);
      expect(auth.session()).toEqual({ email: 'maria@example.com' });
      expect(backend.calls).toEqual(['disconnect', 'logout', 'connect']);
      expect(router.url).toBe('/');
    });

    it('shows the login page when the session had already ended', async () => {
      backend.failure = new NotLoggedInError();

      const worked = await auth.logOut();

      expect(worked).toBe(true);
      expect(auth.session()).toBeNull();
      expect(backend.count('connect')).toBe(0);
      expect(router.url).toBe('/login');
    });

    it('does not ask the server again for the session after a new login', async () => {
      await auth.logOut();
      await auth.logIn('jonas@example.com', 'right');
      await auth.load();

      expect(auth.session()).toEqual({ email: 'jonas@example.com' });
      expect(backend.count('session')).toBe(0);
    });
  });

  describe('whileLoggedIn', () => {
    beforeEach(async () => {
      await auth.load();
      backend.calls.length = 0;
    });

    it('passes the answer on', async () => {
      await expect(auth.whileLoggedIn(Promise.resolve(12))).resolves.toBe(12);
    });

    it('closes the live connection and shows the login page on "not logged in"', async () => {
      const answer = auth.whileLoggedIn(Promise.reject(new NotLoggedInError()));

      await expect(answer).rejects.toBeInstanceOf(NotLoggedInError);
      expect(backend.calls).toEqual(['disconnect']);
      expect(auth.session()).toBeNull();
      expect(router.url).toBe('/login');
    });

    it('stays logged in when the server did not answer', async () => {
      const answer = auth.whileLoggedIn(Promise.reject(new NoAnswerError()));

      await expect(answer).rejects.toBeInstanceOf(NoAnswerError);
      expect(auth.session()).toEqual({ email: 'maria@example.com' });
      expect(backend.calls).toEqual([]);
      expect(router.url).toBe('/');
    });
  });

  describe('stillLoggedIn', () => {
    beforeEach(async () => {
      await auth.load();
      backend.calls.length = 0;
    });

    it('is true while the server knows the user', async () => {
      await expect(auth.stillLoggedIn()).resolves.toBe(true);

      expect(backend.calls).toEqual(['session']);
      expect(auth.session()).toEqual({ email: 'maria@example.com' });
    });

    it('closes the live connection and shows the login page when the login is over', async () => {
      backend.currentSession = null;

      await expect(auth.stillLoggedIn()).resolves.toBe(false);

      expect(backend.calls).toEqual(['session', 'disconnect']);
      expect(auth.session()).toBeNull();
      expect(router.url).toBe('/login');
    });

    it('passes on that the server did not answer', async () => {
      backend.failure = new NoAnswerError();

      await expect(auth.stillLoggedIn()).rejects.toBeInstanceOf(NoAnswerError);

      expect(auth.session()).toEqual({ email: 'maria@example.com' });
      expect(router.url).toBe('/');
    });
  });
});
