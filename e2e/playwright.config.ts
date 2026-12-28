import { defineConfig, devices } from '@playwright/test';
import { ports, project } from './stack';

const compose = `docker compose -p ${project}`;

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
    baseURL: `http://localhost:${ports.web}`,
    trace: 'retain-on-failure',
  },
  projects: [
    { name: 'desktop', use: { ...devices['Desktop Chrome'] } },
    {
      name: 'phone',
      use: {
        ...devices['Desktop Chrome'],
        viewport: { width: 375, height: 812 },
        isMobile: true,
        hasTouch: true,
      },
    },
  ],
  webServer: [
    {
      name: 'server',
      // A run that was cut short may have left its data behind.
      command: `${compose} down -v && ${compose} up -d --wait && dotnet run --project src/ColdRoom.Api --no-launch-profile`,
      cwd: '..',
      env: {
        BROKER_PORT: `${ports.broker}`,
        DATABASE_PORT: `${ports.database}`,
        ASPNETCORE_ENVIRONMENT: 'Development',
        ASPNETCORE_URLS: `http://localhost:${ports.server}`,
        Broker__Port: `${ports.broker}`,
        ConnectionStrings__Database: `Host=127.0.0.1;Port=${ports.database};Database=coldroom;Username=coldroom;Password=coldroom-local`,
      },
      url: `http://localhost:${ports.server}/api/auth/session`,
      timeout: 180_000,
    },
    {
      name: 'web',
      command: `npm start -- --configuration production --port ${ports.web} --proxy-config ../e2e/proxy.conf.json`,
      cwd: '../web',
      url: `http://localhost:${ports.web}`,
      timeout: 120_000,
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
