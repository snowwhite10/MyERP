import { mkdir } from 'node:fs/promises';
import { resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import type { Locator, Page, Route } from '@playwright/test';
import { mockInventoryOptions } from '../support/inventory-selection';
import { chooseLanguage, chooseTheme, expect, test } from '../support/fixtures';

const screenshots = resolve(fileURLToPath(new URL('.', import.meta.url)), '../../qa/INV/screenshots');
async function capture(page: Page, name: string): Promise<void> {
  await mkdir(screenshots, { recursive: true });
  await page.screenshot({ path: resolve(screenshots, `5.20-${name}.png`), fullPage: true, animations: 'disabled' });
}

test('INV-SEL-B3 transfer keeps cancelled choices, shows inactive history and MD guard reason', async ({ page, pageErrors }) => {
  pageErrors.allow(/Failed to load resource: the server responded with a status of 422/);
  await mockInventoryOptions(page, { items: [{ id: 9, code: 'NEW', name: 'Current item', trackingMode: 'None' }],
    warehouses: [{ id: 4, code: 'WH', name: 'Main' }], locations: [] });
  let writes = 0;
  await page.route('**/api/v1/inv/transfers/7**', route => {
    const path = new URL(route.request().url()).pathname;
    if (path.endsWith('/saved-references')) return route.fulfill({ json: {
      items: [{ id: 3, code: 'OLD', name: 'Inactive item', trackingMode: 'Lot', isActive: false }],
      warehouses: [{ id: 4, code: 'WH', name: 'Main' }, { id: 6, code: 'OUT', name: 'Out' }], locations: [] } });
    if (route.request().method() === 'PUT') { writes++;
      return route.fulfill({ status: 422, json: { errorCode: 'MD.ITEM.INACTIVE' } }); }
    return route.fulfill({ json: { id: 7, businessDate: '2026-10-14', remark: '', version: 1,
      lines: [{ itemId: 3, sourceWarehouseId: 4, sourceLocationId: null, destinationWarehouseId: 6,
        destinationLocationId: null, quantity: 1, tracking: [] }] } });
  });
  await page.goto('/inv/transfers/7/edit');
  const line = page.getByTestId('inv-transfer-line-0');
  await expect(line.getByRole('button', { name: '物料' })).toContainText('OLD · Inactive item (已停用)');
  await line.getByRole('button', { name: '物料' }).click();
  await expect(page.getByTestId('erp-select-row-3')).toHaveCount(0);
  await page.getByTestId('erp-select-row-9').click();
  await page.keyboard.press('Escape');
  await expect(line.getByRole('button', { name: '物料' })).toContainText('OLD · Inactive item');
  await page.getByTestId('inv-transfer-save').click();
  await expect(page.getByTestId('inv-transfer-error')).toContainText('此物料已停用');
  expect(writes).toBe(1);
  await capture(page, 'transfer-inactive-error-light-zh-Hant');
});

async function mockBoltOptions(page: Page): Promise<void> {
  await mockInventoryOptions(page, { items: [{ id: 3, code: 'ITEM', name: 'Bolt', trackingMode: 'None' }],
    warehouses: [{ id: 4, code: 'WH', name: 'Main' }], locations: [] });
}

/** 以英文與指定主題開啟期初建立頁，打開物料選擇框並輸入關鍵字；重新載入頁面以套用已保存的偏好。 */
async function openOpeningItemSelect(page: Page, theme: 'light' | 'dark'): Promise<Locator> {
  await mockBoltOptions(page);
  await page.goto('/inv/opening-stocks/new');
  await chooseLanguage(page, 'en');
  await chooseTheme(page, theme);
  await page.goto('/inv/opening-stocks/new');
  const itemButton = page.getByTestId('inv-opening-line-0').getByRole('button', { name: 'Item', exact: true });
  await itemButton.click();
  await page.getByTestId('erp-select-keyword').fill('NO_MATCH');
  return itemButton;
}

// 按頁面、狀態與主題拆為獨立案例：合成一案時需 26～29 秒，貼近 30 秒時限（WU-P0-E2E-FLAKE-INVSEL）。
for (const [path, name] of [['/inv/transfers/new', 'transfer'], ['/inv/opening-stocks/new', 'opening']] as const) {
  test(`INV-SEL-B3 ${name} selection stays legible in three languages and dark mode`, async ({ page }) => {
    await mockBoltOptions(page);
    await page.goto(path);
    const line = page.getByTestId(name === 'transfer' ? 'inv-transfer-line-0' : 'inv-opening-line-0');
    await expect(line.getByRole('button', { name: name === 'transfer' ? '調出儲位' : '儲位', exact: true })).toBeDisabled();
    await line.getByRole('button', { name: '物料' }).click();
    await expect(page.getByTestId('erp-select-title')).toHaveText('選擇物料');
    await capture(page, `${name}-normal-light-zh-Hant`);
    await page.getByTestId('erp-select-cancel').click();
    await chooseTheme(page, 'dark');
    await line.getByRole('button', { name: '物料' }).click();
    await capture(page, `${name}-normal-dark-zh-Hant`);
    await page.getByTestId('erp-select-cancel').click();
    await chooseLanguage(page, 'zh-Hans');
    await line.getByRole('button', { name: '物料' }).click();
    await expect(page.getByTestId('erp-select-title')).toHaveText('选择物料');
    await capture(page, `${name}-normal-dark-zh-Hans`);
    await page.getByTestId('erp-select-cancel').click();
    await chooseLanguage(page, 'en');
    await line.getByRole('button', { name: 'Item', exact: true }).click();
    await expect(page.getByTestId('erp-select-title')).toHaveText('Select item');
    await capture(page, `${name}-normal-dark-en`);
    await page.getByTestId('erp-select-cancel').click();
    await chooseLanguage(page, 'zh-Hant');
    await chooseTheme(page, 'light');
  });
}

for (const theme of ['light', 'dark'] as const) {
  test(`INV-SEL-B3 opening selection explains empty result and server error in ${theme} mode`, async ({ page, pageErrors }) => {
    pageErrors.allow(/Failed to load resource: the server responded with a status of 500/);
    pageErrors.allowApi5xx(/\/api\/v1\/inv\/selection-options\/items/, 500);
    await openOpeningItemSelect(page, theme);
    const emptyOptions = (route: Route) => route.fulfill({ json: { items: [], totalCount: 0 } });
    await page.route('**/api/v1/inv/selection-options/items?**', emptyOptions);
    await page.getByTestId('erp-select-search').click();
    await expect(page.getByTestId('erp-select-row-3')).toHaveCount(0);
    await expect(page.getByTestId('erp-select-table')).toContainText('No options match this search');
    await capture(page, `opening-empty-${theme}-en`);
    await page.unroute('**/api/v1/inv/selection-options/items?**', emptyOptions);

    const serverError = (route: Route) => route.fulfill({ status: 500,
      json: { errorCode: 'COMMON.INTERNAL', traceId: 'inv-select-qa-trace' } });
    await page.route('**/api/v1/inv/selection-options/items?**', serverError);
    await page.getByTestId('erp-select-search').click();
    await expect(page.getByTestId('erp-select-error')).toBeVisible();
    await expect(page.getByTestId('erp-select-trace')).toContainText('inv-select-qa-trace');
    await expect(page.getByTestId('erp-select-table')).toContainText('Options could not be loaded');
    await capture(page, `opening-error500-${theme}-en`);
    await page.unroute('**/api/v1/inv/selection-options/items?**', serverError);
  });

  test(`INV-SEL-B3 opening selection recovers from timeout, then cancels and confirms in ${theme} mode`, async ({ page, pageErrors }) => {
    pageErrors.allow(/Failed to load resource: net::ERR_TIMED_OUT/);
    const itemButton = await openOpeningItemSelect(page, theme);
    const timedOut = (route: Route) => route.abort('timedout');
    await page.route('**/api/v1/inv/selection-options/items?**', timedOut);
    await page.getByTestId('erp-select-search').click();
    await expect(page.getByTestId('erp-select-error')).toContainText('Unable to reach the server');
    await expect(page.getByTestId('erp-select-table')).toContainText('Options could not be loaded');
    await capture(page, `opening-timeout-${theme}-en`);
    await page.unroute('**/api/v1/inv/selection-options/items?**', timedOut);
    await page.getByTestId('erp-select-keyword').fill('');
    await page.getByTestId('erp-select-search').click();
    await expect(page.getByTestId('erp-select-row-3')).toBeVisible();
    await page.getByTestId('erp-select-row-3').click();
    await capture(page, `opening-selected-${theme}-en`);
    await page.getByTestId('erp-select-cancel').click();
    await expect(itemButton).not.toContainText('ITEM · Bolt');
    await capture(page, `opening-cancelled-${theme}-en`);
    await itemButton.click();
    await page.getByTestId('erp-select-row-3').click();
    await page.getByTestId('erp-select-confirm').click();
    await expect(itemButton).toContainText('ITEM · Bolt');
    await capture(page, `opening-confirmed-${theme}-en`);
  });
}
