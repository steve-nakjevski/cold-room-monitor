import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from './app.routes';
import { Backend, NoAnswerError } from './data/backend';
import { FakeBackend } from './testing/fake-backend';

describe('routes', () => {
  let backend: FakeBackend;

  beforeEach(() => {
    backend = new FakeBackend();
    TestBed.configureTestingModule({
      providers: [{ provide: Backend, useValue: backend }, provideRouter(routes)],
    });
  });

  async function open(url: string): Promise<HTMLElement> {
    const harness = await RouterTestingHarness.create(url);
    await harness.fixture.whenStable();
    return harness.fixture.nativeElement as HTMLElement;
  }

  it.each(['/', '/rooms/4', '/alarms'])(
    'sends a visitor who is not logged in from %s to the login page',
    async (url) => {
      backend.currentSession = null;

      const page = await open(url);

      expect(TestBed.inject(Router).url).toBe('/login');
      expect(page.querySelector('h1')?.textContent).toBe('Log in');
    },
  );

  it('sends a visitor to the login page when the server does not answer', async () => {
    backend.failure = new NoAnswerError();

    await open('/');

    expect(TestBed.inject(Router).url).toBe('/login');
  });

  it('shows the overview to a visitor who is logged in', async () => {
    const page = await open('/');

    expect(TestBed.inject(Router).url).toBe('/');
    expect(page.textContent).toContain('maria@example.com');
  });

  it('sends a visitor who is logged in from the login page to the overview', async () => {
    await open('/login');

    expect(TestBed.inject(Router).url).toBe('/');
  });

  it('sends an unknown address to the overview', async () => {
    await open('/nothing-here');

    expect(TestBed.inject(Router).url).toBe('/');
  });
});
