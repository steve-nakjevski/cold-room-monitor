import { defineConfig, devices } from '@playwright/test';
import { ports, project } from './stack';

const compose = `docker compose --progress quiet -p ${project}`;
const collectorTest = 'collector.spec.ts';

export default defineConfig({
  testDir: 'tests',
  globalTeardown: './teardown.ts',
  // All tests share one server and one database, so they run one after the other.
  workers: 1,
  forbidOnly: true,
  // The containers, the server and the browser share one machine, which may be busy.
  timeout: 60_000,
  expect: { timeout: 15_000 },
  reporter: 'list',
  use: {
    baseURL: `http://localhost:${ports.server}`,
    trace: 'retain-on-failure',
  },
  projects: [
    { name: 'desktop', testIgnore: collectorTest, use: { ...devices['Desktop Chrome'] } },
    {
      name: 'phone',
      testIgnore: collectorTest,
      use: {
        ...devices['Desktop Chrome'],
        viewport: { width: 375, height: 812 },
        isMobile: true,
        hasTouch: true,
      },
    },
    // The collector writes into every room, so it starts when the other tests are done.
    { name: 'collector', testMatch: collectorTest, dependencies: ['desktop', 'phone'] },
  ],
  webServer: [
    {
      name: 'server',
      // A run that was cut short may have left its data behind.
      command: `${compose} down -v && ${compose} build && ${compose} up --attach server broker database server`,
      cwd: '..',
      env: {
        BROKER_PORT: `${ports.broker}`,
        DATABASE_PORT: `${ports.database}`,
        SERVER_PORT: `${ports.server}`,
      },
      url: `http://localhost:${ports.server}/api/auth/session`,
      // The first build of the images downloads everything.
      timeout: 600_000,
    },
    {
      name: 'demo',
      command: `npm start -- --configuration demo --port ${ports.demo}`,
      cwd: '../web',
      url: `http://localhost:${ports.demo}/cold-room-monitor/`,
      timeout: 120_000,
    },
  ],
});
