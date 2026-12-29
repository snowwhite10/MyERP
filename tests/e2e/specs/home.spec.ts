import { expect, openHome, test } from '../support/fixtures';

test.describe('首頁冒煙測試', () => {
  test('載入主框架與首頁，預設繁體中文', async ({ page }) => {
    await openHome(page);

    await expect(page).toHaveTitle('MyERP');
    await expect(page.locator('html')).toHaveAttribute('lang', 'zh-Hant');
    await expect(page.getByTestId('home-title')).toHaveText('歡迎使用 MyERP');
    await expect(page.getByTestId('layout-sider')).toBeVisible();
    await expect(page.getByTestId('layout-menu')).toBeVisible();
  });

  test('首頁顯示帳號與個人入口，不放示範圖表', async ({ page }) => {
    await openHome(page);

    await expect(page.getByTestId('home-identity')).toContainText('admin');
    await expect(page.getByTestId('home-change-password')).toHaveAttribute('href', '/change-password');
    await expect(page.getByTestId('home-personal-settings')).toHaveAttribute('href', '/personal-settings');
    await expect(page.getByText('示範資料')).toHaveCount(0);
    await expect(page.locator('erp-kpi-card, erp-line-chart, erp-column-chart, erp-pie-chart')).toHaveCount(0);
  });

  test('側欄可收合與展開', async ({ page }) => {
    await openHome(page);
    const sider = page.getByTestId('layout-sider');
    const expandedWidth = (await sider.boundingBox())?.width ?? 0;

    await page.getByTestId('layout-menu-toggle').click();
    await expect.poll(async () => (await sider.boundingBox())?.width ?? 0).toBeLessThan(expandedWidth);

    await page.getByTestId('layout-menu-toggle').click();
    await expect.poll(async () => (await sider.boundingBox())?.width ?? 0).toBe(expandedWidth);
  });
});
