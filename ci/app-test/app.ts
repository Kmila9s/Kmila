import { expect, Page } from '@playwright/test';

/** An installed app has one page, its web view. Makes it usable by the helpers of the functional suite; `errors` fills with what it reports. */
export async function prepare(page: Page): Promise<string[]> {
  const errors: string[] = [];
  page.on('pageerror', (e) => errors.push(`page error: ${e.message}`));
  page.on('console', (m) => {
    // Monaco's AMD loader notice, also allowed by fixtures/func.ts.
    if (m.type() === 'error' && !/Can only have one anonymous define call/.test(m.text())) errors.push(`console.error: ${m.text()}`);
  });
  await page.addInitScript(() => localStorage.setItem('kmila-ui-mode', 'advanced'));
  await page.addLocatorHandler(page.locator('.satisfaction-prompt'), async (prompt) => {
    await prompt.locator('.satisfaction-prompt__close').click();
  }, { noWaitAfter: false });
  // The app is served from a virtual host of its own, so the helpers' «/projects» is resolved against it.
  const origin = new URL(page.url()).origin;
  const goto = page.goto.bind(page);
  page.goto = (url, options) => goto(new URL(url, origin).href, options);
  return errors;
}

export const noErrors = (errors: string[], what: string) => expect(errors, `«${what}»: the app reported errors`).toEqual([]);
