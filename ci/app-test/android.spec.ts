import * as fs from 'fs';
import { test, expect, _android as android, AndroidDevice } from '@playwright/test';
import { designReady, simulate } from '../helpers/funcEditor';
import { ProjectsPage } from '../pageobjects/ProjectsPage';
import { wait } from '../fixtures/funcTime';
import { noErrors, prepare } from './app';

const APP = 'mx.com.kmila';

/** Opens the installed app and returns its page. An app that closes when it opens never shows a web view. */
async function open(device: AndroidDevice) {
  await device.shell(`monkey -p ${APP} -c android.intent.category.LAUNCHER 1`);
  const view = await device.webView({ pkg: APP }, { timeout: wait(60_000) }).catch((e) => {
    throw new Error(`${APP} showed no web view after being opened: did it close? See app-shots/logcat.txt. ${e.message}`);
  });
  const page = await view.page();
  await expect(page.locator('a[href="projects"], a[href="/projects"]').first(), 'the app should draw its navigation').toBeVisible({ timeout: wait(60_000) });
  return { page, errors: await prepare(page) };
}

/** The installed APK, through the debugging port an emulator's web view has (ci/android-app/run.sh installs it). */
test('simulate a design, close the app and find the project again', async () => {
  const [device] = await android.devices();
  if (!device) throw new Error('adb lists no device: is the emulator running?');
  fs.mkdirSync('app-shots', { recursive: true });
  const shot = (name: string) => device.screenshot({ path: `app-shots/${name}.png` });
  try {
    const first = await open(device);
    await shot('open');
    const ctx = await designReady(first.page, 'android');
    await simulate(first.page, ctx, 's');
    await shot('simulated');
    noErrors(first.errors, 'simulate');

    await device.shell(`am force-stop ${APP}`);
    const again = await open(device);
    await new ProjectsPage(again.page).goto();
    await new ProjectsPage(again.page).openProject(ctx.name);
    await expect(again.page.getByText(ctx.file).first(), `«${ctx.name}» should still hold «${ctx.file}»`).toBeVisible({ timeout: wait(20_000) });
    await shot('reopened');
    noErrors(again.errors, 'reopen');
  } finally {
    await shot('last').catch((e) => console.log(`no last screenshot: ${e.message}`));
    await device.close();
  }
});
