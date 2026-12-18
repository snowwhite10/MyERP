import { Page } from '@playwright/test';
import { chooseTheme, E2E_AUTHORIZATION, expect, test } from '../support/fixtures';

const out = '../qa/MD/screenshots';
const row = { id: 7, code: 'MACHINE', name: '機器', isActive: true, version: 1 };

async function capture(page: Page, state: string, theme: 'light' | 'dark'): Promise<void> {
  await expect(page.locator('.ant-spin-spinning')).toHaveCount(0);
  await page.waitForTimeout(350);
  await page.screenshot({ path: `${out}/8.asset-class-${state}-${theme}-zh-Hant.png`, fullPage: true });
}

for (const theme of ['light', 'dark'] as const) {
  test(`FI-FA-CLASS-UI edit dialog and network failure QA ${theme}`, async ({ page, pageErrors }) => {
    pageErrors.allow(/Failed to load resource: net::ERR_/);
    let networkFailure = false;
    await page.route('**/api/v1/md/asset-classes**', route => networkFailure
      ? route.abort('timedout')
      : route.fulfill({ json: { items: [row], page: 1, pageSize: 20, totalCount: 1 } }));
    await page.goto('/md/asset-classes');
    if (theme === 'dark') await chooseTheme(page, 'dark');
    await page.getByTestId('md-category-edit-MACHINE').click();
    await expect(page.getByTestId('md-category-code')).toBeDisabled();
    await expect(page.getByTestId('md-category-name')).toHaveValue('機器');
    await capture(page, 'edit', theme);
    await page.getByRole('button', { name: '取消' }).click();
    networkFailure = true;
    await page.getByTestId('md-category-search').press('Enter');
    await expect(page.getByTestId('md-category-load-error')).toContainText('無法連線到伺服器');
    await capture(page, 'timeout', theme);
    networkFailure = false;
    await page.getByTestId('md-category-retry').click();
    await expect(page.getByTestId('md-category-row-MACHINE')).toBeVisible();
  });
}

test.describe('FI-FA-CLASS-UI read only', () => {
  test.use({ authorization: { ...E2E_AUTHORIZATION, isFullAccess: false,
    permissions: [{ code: 'MD.ASSET_CLASS.VIEW', dataScope: 'Company' }] } });
  for (const theme of ['light', 'dark'] as const) {
    test(`view grant hides maintenance actions ${theme}`, async ({ page }) => {
      await page.route('**/api/v1/md/asset-classes**', route => route.fulfill({
        json: { items: [row], page: 1, pageSize: 20, totalCount: 1 },
      }));
      await page.goto('/md/asset-classes');
      if (theme === 'dark') await chooseTheme(page, 'dark');
      await expect(page.getByTestId('md-category-row-MACHINE')).toBeVisible();
      await expect(page.getByTestId('md-category-create')).toHaveCount(0);
      await expect(page.getByTestId('md-category-edit-MACHINE')).toHaveCount(0);
      await expect(page.getByTestId('md-category-actions-header')).toHaveCount(0);
      await expect(page.getByTestId('md-category-row-MACHINE').locator('td')).toHaveCount(3);
      await capture(page, 'read-only', theme);
    });
  }
});

for (const theme of ['light', 'dark'] as const) {
  test(`FI-FA-CLASS-UI empty, errors and form QA ${theme}`, async ({ page, pageErrors }) => {
    pageErrors.allow(/Failed to load resource: the server responded with a status of (400|409|500)/);
    pageErrors.allowApi5xx(/\/api\/v1\/md\/asset-classes(?:\?.*)?$/, 500);
    let mode: 'normal' | 'empty' | 'bad' | 'server' = 'normal';
    let saveStatus = 409;
    const rows = [row];
    await page.route('**/api/v1/md/asset-classes**', route => {
      if (route.request().method() === 'POST') {
        return route.fulfill({ status: saveStatus, json: saveStatus === 409
          ? { errorCode: 'MD.ASSET_CLASS.DUPLICATE_CODE' }
          : { traceId: 'trace-asset-save-500' } });
      }
      if (mode === 'bad') return route.fulfill({ status: 400, json: { errorCode: 'COMMON.REQUEST.INVALID' } });
      if (mode === 'server') return route.fulfill({ status: 500, json: { traceId: 'trace-asset-list-500' } });
      const keyword = new URL(route.request().url()).searchParams.get('keyword');
      const items = mode === 'empty' || keyword ? [] : rows;
      return route.fulfill({ json: { items, page: 1, pageSize: 20, totalCount: items.length } });
    });
    await page.goto('/md/asset-classes');
    if (theme === 'dark') await chooseTheme(page, 'dark');
    await expect(page.getByTestId('md-category-row-MACHINE')).toBeVisible();

    mode = 'empty';
    await page.getByTestId('md-category-search').press('Enter');
    await expect(page.getByTestId('md-category-table')).toContainText('沒有資產類別');
    expect(rows).toHaveLength(1);
    await capture(page, 'empty', theme);

    mode = 'normal';
    await page.getByTestId('md-category-search').fill('missing');
    await page.getByTestId('md-category-search').press('Enter');
    await expect(page.getByTestId('md-category-table')).toContainText('沒有符合搜尋的資產類別');
    await expect(page.getByTestId('md-category-row-MACHINE')).toHaveCount(0);
    expect(rows).toHaveLength(1);
    await capture(page, 'no-results', theme);

    mode = 'bad';
    await page.getByTestId('md-category-search').press('Enter');
    await expect(page.getByTestId('md-category-load-error')).toBeVisible();
    await capture(page, 'error400', theme);

    mode = 'server';
    await page.getByTestId('md-category-retry').click();
    await expect(page.getByTestId('md-category-load-error')).toContainText('trace-asset-list-500');
    await capture(page, 'error500', theme);

    mode = 'normal';
    await page.getByTestId('md-category-retry').click();
    await expect(page.getByTestId('md-category-load-error')).toHaveCount(0);
    await page.getByTestId('md-category-create').click();
    await page.locator('.ant-modal-footer .ant-btn-primary').click();
    await expect(page.locator('.category-form [role="alert"]')).toHaveCount(2);
    await capture(page, 'validation', theme);

    await page.getByTestId('md-category-code').fill('MACHINE');
    await page.getByTestId('md-category-name').fill('另一台機器');
    await page.locator('.ant-modal-footer .ant-btn-primary').click();
    await expect(page.getByTestId('md-category-save-error')).toContainText('此公司已使用該資產類別代碼');
    await expect(page.getByTestId('md-category-name')).toHaveValue('另一台機器');
    expect(rows).toEqual([row]);
    await capture(page, 'duplicate409', theme);

    saveStatus = 500;
    await page.locator('.ant-modal-footer .ant-btn-primary').click();
    await expect(page.getByTestId('md-category-save-error')).toContainText('trace-asset-save-500');
    await expect(page.getByTestId('md-category-name')).toHaveValue('另一台機器');
    expect(rows).toEqual([row]);
    await capture(page, 'save500', theme);
  });
}
