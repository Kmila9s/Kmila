import { defineConfig } from '@playwright/test';

/** windows-app.yml copies this folder into Tests/Playwright: the installed app is driven with the helpers of the functional suite. */
export default defineConfig({
  testDir: './windows-app',
  workers: 1,
  retries: 0,
  timeout: 240_000,
  reporter: [['list']],
  outputDir: './windows-app-results',
});
