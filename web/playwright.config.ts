import { defineConfig } from '@playwright/test'

/**
 * Design screenshots: starts Vite on :5183 and walks the screens, saving PNGs to docs/screens.
 * Uses the installed Chrome (channel "chrome"), so Playwright downloads no browser.
 */
export default defineConfig({
  testDir: './e2e',
  workers: 1,
  retries: 0,
  reporter: 'list',
  outputDir: './test-results',
  webServer: { command: 'yarn dev --port 5183 --strictPort', url: 'http://localhost:5183', reuseExistingServer: true },
  use: {
    baseURL: 'http://localhost:5183',
    channel: 'chrome',
    viewport: { width: 1600, height: 960 },
    locale: 'en-GB',
    timezoneId: 'Europe/Warsaw',
  },
})
