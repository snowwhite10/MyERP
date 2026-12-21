// Seeded, real API screenshots for WU-DOC-P1-UI-SHOTS. This is an artifact
// capture command, not an E2E test. The launcher supplies credentials in env.
import { chromium } from 'playwright';
import { mkdir } from 'node:fs/promises';
import { resolve } from 'node:path';

const base = process.env.MYERP_DOC_SHOT_URL;
const username = process.env.MYERP_DOC_SHOT_USER;
const password = process.env.MYERP_DOC_SHOT_PASSWORD;
if (!base || !username || !password) throw new Error('Screenshot URL and seed credentials are required.');

const output = resolve('../../docs/05-doc-sources/ui-shots/system');
await mkdir(output, { recursive: true });
const browser = await chromium.launch();
try {
  const context = await browser.newContext({ locale: 'en-US', viewport: { width: 1280, height: 800 }, timezoneId: 'Asia/Taipei' });
  const page = await context.newPage();
  const serverErrors = [];
  page.on('response', response => {
    if (response.url().includes('/api/') && response.status() >= 500) {
      serverErrors.push(`${response.status()} ${new URL(response.url()).pathname}`);
    }
  });

  async function capture(id, path, marker, theme) {
    const target = marker.startsWith('css:') ? page.locator(marker.slice(4)).first() : page.getByTestId(marker);
    await page.goto(`${base}${path}`);
    await target.waitFor({ state: 'visible', timeout: 15000 });
    await page.waitForFunction(() => document.documentElement.lang === 'en');
    if (theme === 'dark') {
      await page.evaluate(() => localStorage.setItem('myerp.theme', 'dark'));
      await page.reload();
      await target.waitFor({ state: 'visible', timeout: 15000 });
      await page.waitForFunction(() => document.documentElement.classList.contains('erp-dark') &&
        !!document.querySelector('link#erp-theme-dark')?.sheet);
    } else {
      await page.evaluate(() => localStorage.setItem('myerp.theme', 'light'));
      await page.reload();
      await target.waitFor({ state: 'visible', timeout: 15000 });
      await page.waitForFunction(() => !document.documentElement.classList.contains('erp-dark'));
    }
    await page.screenshot({ path: resolve(output, `${id}-normal-${theme}-en.png`), fullPage: true, animations: 'disabled' });
    console.log(`${id} ${theme}`);
  }

  await capture('8.62', '/login', 'login-page', 'light');
  await capture('8.62', '/login', 'login-page', 'dark');
  await page.evaluate(() => localStorage.setItem('myerp.theme', 'light'));
  await page.goto(`${base}/login`);
  await page.getByTestId('captcha-image').waitFor({ state: 'visible' });
  await page.getByTestId('login-username').fill(username);
  await page.getByTestId('login-password').fill(password);
  await page.getByTestId('captcha-input').fill('123456');
  await page.getByTestId('login-submit').click();
  await page.getByTestId('home-title').waitFor({ state: 'visible', timeout: 15000 });

  const screens = [
    ['1.2', '/', 'home-title'],
    ['1.3', '/change-password', 'password-current'],
    ['1.4', '/personal-settings', 'personal-settings-page'],
    ['8.58', '/sys/companies', 'sys-organization-row-TW01'],
    ['8.59', '/sys/branches', 'sys-organization-row-TPE'],
    ['8.60', '/sys/departments', 'sys-organization-row-ADM'],
    ['8.64', '/sys/roles', 'sys-role-row-ADMIN'],
    ['8.67', '/sys/number-rules', 'css:tr[data-testid^="sys-number-rule-row-"]'],
  ];
  for (const [id, path, marker] of screens) {
    await capture(id, path, marker, 'light');
    await capture(id, path, marker, 'dark');
  }
  if (serverErrors.length) throw new Error(`API failures during capture: ${serverErrors.join(', ')}`);
  await context.close();
} finally {
  await browser.close();
}
