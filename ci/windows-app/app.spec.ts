import * as fs from 'fs';
import * as os from 'os';
import * as path from 'path';
import { test as base, expect, chromium, Page } from '@playwright/test';
import { designReady, simulate } from '../helpers/funcEditor';
import { ProjectsPage } from '../pageobjects/ProjectsPage';
import { wait } from '../fixtures/funcTime';

/**
 * The installed Windows app, through the debugging port of its WebView2 (windows-app.yml opens it). `simulate` runs first;
 * the workflow then closes Kmila, opens it again and runs `reopen`, which reads what the first one left.
 */
const LEFT = path.join(os.tmpdir(), 'kmila-windows-app.json');

const test = base.extend<{ app: Page }>({
  app: async ({}, use, testInfo) => {
    const browser = await chromium.connectOverCDP('http://127.0.0.1:9222');
    const page = browser.contexts()[0].pages()[0];
    if (!page) throw new Error('the WebView2 of Kmila has no page: did the app open its window?');
    const errors: string[] = [];
    page.on('pageerror', (e) => errors.push(`page error: ${e.message}`));
    page.on('console', (m) => {
      // Monaco's AMD loader notice, also allowed by fixtures/func.ts.
      if (m.type() === 'error' && !/Can only have one anonymous define call/.test(m.text())) errors.push(`console.error: ${m.text()}`);
    });
    await page.setViewportSize({ width: 1440, height: 900 });
    await page.addInitScript(() => localStorage.setItem('kmila-ui-mode', 'advanced'));
    await page.addLocatorHandler(page.locator('.satisfaction-prompt'), async (prompt) => {
      await prompt.locator('.satisfaction-prompt__close').click();
    }, { noWaitAfter: false });
    // The app is served from a virtual host of its own, so the helpers' «/projects» is resolved against it.
    const origin = new URL(page.url()).origin;
    const goto = page.goto.bind(page);
    page.goto = (url, options) => goto(new URL(url, origin).href, options);
    await use(page);
    await page.screenshot({ path: `windows-app-shots/${testInfo.title.split(' ')[0]}.png` });
    expect(errors, `«${testInfo.title}»: the app reported errors`).toEqual([]);
  },
});

/** Every file under `dir`, or none if it does not exist yet. */
const filesIn = (dir: string) => (fs.existsSync(dir) ? fs.readdirSync(dir) : []);

test('simulate a design, and export its log to Documents', async ({ app }) => {
  const logs = path.join(os.homedir(), 'Documents', 'Kmila', 'Logs');
  const before = filesIn(logs);
  const ctx = await designReady(app, 'windows');
  await simulate(app, ctx, 's');
  await expect.poll(() => app.evaluate(() => typeof (window as any).kmilaMermaidRun),
    { message: 'Mermaid (kmila-mermaid.mjs) should have loaded: the flow and lesson diagrams need it', timeout: wait(10_000) }).toBe('function');

  await ctx.editor.openDockTab('Output');
  await app.getByTestId('output-export').click();
  await expect.poll(() => filesIn(logs).length, { message: `the export should leave a file in ${logs}`, timeout: wait(15_000) })
    .toBe(before.length + 1);
  const file = path.join(logs, filesIn(logs).find((f) => !before.includes(f))!);
  expect(fs.readFileSync(file, 'utf8'), `${file} should hold the lines of the run`).toMatch(/Simulation completed|Simulación completada/);
  fs.writeFileSync(LEFT, JSON.stringify({ project: ctx.name, file: ctx.file }));
});

test('reopen the app and find the project with its file', async ({ app }) => {
  const left = JSON.parse(fs.readFileSync(LEFT, 'utf8'));
  await new ProjectsPage(app).goto();
  await new ProjectsPage(app).openProject(left.project);
  await expect(app.getByText(left.file).first(), `«${left.project}» should still hold «${left.file}»`).toBeVisible({ timeout: wait(20_000) });
});
