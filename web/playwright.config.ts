import { defineConfig } from '@playwright/test'

/**
 * End-to-end tests of the front against the real app (API + SPA + PostgreSQL + S3) with the demo content.
 * `yarn e2e:stack` starts a separate docker compose project (sddwiki-e2e, app on :8090) from a clean database, so the
 * tests never touch the development data; `yarn e2e` walks the screens and saves numbered screenshots to docs/screens.
 * Uses the installed Chrome (channel "chrome"), so Playwright downloads no browser.
 */
export default defineConfig({
  testDir: './e2e',
  workers: 1,
  fullyParallel: false,
  retries: 0,
  timeout: 60_000,
  expect: { timeout: 10_000 },
  reporter: [['list'], ['html', { open: 'never', outputFolder: './playwright-report' }]],
  outputDir: './test-results',
  use: {
    baseURL: process.env.E2E_BASE_URL ?? 'http://localhost:8090',
    channel: 'chrome',
    viewport: { width: 1600, height: 960 },
    locale: 'en-GB',
    timezoneId: 'Europe/Warsaw',
    trace: 'retain-on-failure',
  },
})
