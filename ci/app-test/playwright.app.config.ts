import { defineConfig } from '@playwright/test';

/** windows-app.yml and release-verify.yml copy this folder into Tests/Playwright: an installed app is driven with the helpers of the functional suite. */
export default defineConfig({
  testDir: './app-test',
  workers: 1,
  retries: 0,
  timeout: 600_000,
  reporter: [['list']],
  outputDir: './app-results',
});
