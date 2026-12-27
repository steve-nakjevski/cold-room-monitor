import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MatInputHarness } from '@angular/material/input/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Backend, NoAnswerError } from '../data/backend';
import { FakeBackend } from '../testing/fake-backend';
import { settle } from '../testing/settle';
import { LoginPage } from './login-page';

@Component({ template: '' })
class Blank {}

describe('LoginPage', () => {
  let backend: FakeBackend;
  let harness: RouterTestingHarness;
  let loader: HarnessLoader;
  let page: HTMLElement;

  beforeEach(async () => {
    backend = new FakeBackend();
    backend.currentSession = null;
    TestBed.configureTestingModule({
      providers: [
        { provide: Backend, useValue: backend },
        provideRouter([
          { path: 'login', component: LoginPage },
          { path: '', component: Blank },
        ]),
      ],
    });
    harness = await RouterTestingHarness.create('/login');
    loader = TestbedHarnessEnvironment.loader(harness.fixture);
    page = harness.fixture.nativeElement as HTMLElement;
  });

  async function logIn(email: string, password: string): Promise<void> {
    const emailField = await loader.getHarness(MatInputHarness.with({ selector: '#email' }));
    const passwordField = await loader.getHarness(MatInputHarness.with({ selector: '#password' }));
    await emailField.setValue(email);
    await passwordField.setValue(password);
    await (await loader.getHarness(MatButtonHarness.with({ text: 'Log in' }))).click();
    await settle(harness.fixture);
  }

  function made(call: string): boolean {
    return backend.calls.some((made) => made.startsWith(call));
  }

  it('labels both fields and lets a password manager fill them', () => {
    const email = page.querySelector<HTMLInputElement>('#email');
    const password = page.querySelector<HTMLInputElement>('#password');

    expect(page.querySelector('label[for="email"]')?.textContent).toBe('Email');
    expect(page.querySelector('label[for="password"]')?.textContent).toBe('Password');
    expect(email?.autocomplete).toBe('username');
    expect(password?.type).toBe('password');
    expect(password?.autocomplete).toBe('current-password');
  });

  it('starts with empty fields', () => {
    expect(page.querySelector<HTMLInputElement>('#email')?.value).toBe('');
    expect(page.querySelector<HTMLInputElement>('#password')?.value).toBe('');
  });

  it('opens the overview after the right email and password', async () => {
    await logIn('maria@example.com', 'right');

    expect(TestBed.inject(Router).url).toBe('/');
    expect(made('connect')).toBe(true);
  });

  it('says so when the email or the password is wrong', async () => {
    await logIn('maria@example.com', 'wrong');

    expect(page.querySelector('[role="alert"]')?.textContent).toContain(
      'The email or password is wrong.',
    );
    expect(TestBed.inject(Router).url).toBe('/login');
    expect(page.querySelector<HTMLInputElement>('#email')?.value).toBe('maria@example.com');
  });

  it('says so when the server does not answer', async () => {
    backend.failure = new NoAnswerError();

    await logIn('maria@example.com', 'right');

    expect(page.querySelector('[role="alert"]')?.textContent).toContain(
      'The server did not answer. Try again.',
    );
    expect(TestBed.inject(Router).url).toBe('/login');
  });

  it('takes the message away when the next try works', async () => {
    await logIn('maria@example.com', 'wrong');
    await logIn('maria@example.com', 'right');

    expect(TestBed.inject(Router).url).toBe('/');
  });

  it('asks for the email and the password before it sends anything', async () => {
    await logIn('', '');

    expect(page.textContent).toContain('Enter your email.');
    expect(page.textContent).toContain('Enter your password.');
    expect(made('login')).toBe(false);
  });
});
