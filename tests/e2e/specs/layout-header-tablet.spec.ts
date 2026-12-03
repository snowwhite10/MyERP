import { chooseLanguage, chooseTheme, expect, openHome, test } from '../support/fixtures';

test('SYS-LAYOUT-768-001: English tablet header fits and all actions remain usable', async ({ page }) => {
  await page.setViewportSize({ width: 768, height: 1000 });
  await openHome(page);
  await chooseLanguage(page, 'en');
  await expect(page.getByTestId('layout-menu-toggle')).toHaveAttribute('aria-label', 'Expand menu');
  await expect(page.getByTestId('layout-company-select')).toContainText('TW01 Taipei');

  for (const id of ['layout-company-select', 'layout-language', 'layout-theme', 'layout-change-password', 'layout-personal-settings', 'layout-logout']) {
    const box = await page.getByTestId(id).boundingBox();
    expect(box, id).not.toBeNull();
    expect(box!.x + box!.width, id).toBeLessThanOrEqual(768);
  }
  expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBeLessThanOrEqual(0);
  await expect(page.getByTestId('layout-change-password')).toHaveAttribute('href', '/change-password');
  await expect(page.getByTestId('layout-personal-settings')).toHaveAttribute('href', '/personal-settings');
  await page.getByTestId('layout-personal-settings').hover();
  await expect(page.locator('.ant-tooltip-inner')).toContainText('Personal settings');
  await page.mouse.move(0, 500);
  await expect(page.locator('.ant-tooltip')).toBeHidden();
  await page.evaluate(() => window.scrollTo(0, 0));
  await page.screenshot({ path: '../../tests/qa/SYS/screenshots/header-768-normal-light-en.png' });
  await chooseTheme(page, 'dark');
  await page.evaluate(() => window.scrollTo(0, 0));
  await page.screenshot({ path: '../../tests/qa/SYS/screenshots/header-768-normal-dark-en.png' });
  await chooseLanguage(page, 'zh-Hant');
  await page.evaluate(() => window.scrollTo(0, 0));
  await page.screenshot({ path: '../../tests/qa/SYS/screenshots/header-768-normal-dark-zh-Hant.png' });
  await chooseTheme(page, 'light');
  await page.evaluate(() => window.scrollTo(0, 0));
  await page.screenshot({ path: '../../tests/qa/SYS/screenshots/header-768-normal-light-zh-Hant.png' });
  await chooseLanguage(page, 'zh-Hans');
  await page.evaluate(() => window.scrollTo(0, 0));
  await page.screenshot({ path: '../../tests/qa/SYS/screenshots/header-768-normal-light-zh-Hans.png' });
});
