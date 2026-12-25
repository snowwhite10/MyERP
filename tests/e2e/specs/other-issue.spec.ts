import { mkdir } from 'node:fs/promises';
import { resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { mockInventoryOptions, pickInventoryOption } from '../support/inventory-selection';
import { E2E_AUTHORIZATION, chooseLanguage, chooseTheme, expect, test } from '../support/fixtures';

const row = { id: 7, documentNo: 'II-0007', businessDate: '2026-10-13', status: 'Draft',
  remark: 'Opening', lineCount: 1, totalQuantity: 1, totalAmount: 2, version: 1 };
const qaScreenshots = resolve(fileURLToPath(new URL('.', import.meta.url)), '../../qa/INV/screenshots');

test('INV-ISS-004 creates a draft from MD selections and submits the saved row', async ({ page, pageErrors }) => {
  test.setTimeout(60_000);
  pageErrors.allow(/Failed to load resource: the server responded with a status of (422|500)/);
  pageErrors.allow(/Failed to load resource: net::ERR_TIMED_OUT/);
  pageErrors.allowApi5xx(/\/api\/v1\/inv\/other-issues$/, 500);
  pageErrors.allowApi5xx(/\/api\/v1\/inv\/other-issues\/7$/, 500);
  await page.route('**/api/v1/md/items?**', route => route.fulfill({ json: { items: [
    { id: 3, code: 'ITEM', name: 'Bolt', isActive: true }], totalCount: 1 } }));
  await page.route('**/api/v1/md/warehouses?**', route => route.fulfill({ json: { items: [
    { id: 4, code: 'WH', name: 'Main', isActive: true }], totalCount: 1 } }));
  await page.route('**/api/v1/md/warehouses/4/locations?**', route => route.fulfill({ json: { items: [
    { id: 5, code: 'A1', name: 'Shelf A1', isActive: true }], totalCount: 1 } }));
  await mockInventoryOptions(page, { items: [{ id: 3, code: 'ITEM', name: 'Bolt' }], warehouses: [{ id: 4, code: 'WH', name: 'Main' }], locations: [{ id: 5, code: 'A1', name: 'Shelf A1' }] });
  let saved: Record<string, unknown> | null = null;
  let submitted: Record<string, unknown> | null = null;
  let createError: 422 | 500 | null = null;
  let createTimeout = false;
  let detailError = false;
  await page.route('**/api/v1/inv/other-issues**', route => {
    const request = route.request(); const path = new URL(request.url()).pathname;
    if (request.method() === 'POST' && path.endsWith('/submit')) {
      submitted = request.postDataJSON() as Record<string, unknown>; return route.fulfill({ json: { ...row, status: 'PendingApproval' } });
    }
    if (request.method() === 'POST') {
      if (createTimeout) return route.abort('timedout');
      if (createError) return route.fulfill({ status: createError, json: {
        errorCode: createError === 422 ? 'MD.ITEM.INACTIVE' : 'COMMON.SERVER_ERROR',
        ...(createError === 500 ? { traceId: 'ISS-CREATE-QA-500' } : {}),
      } });
      saved = request.postDataJSON() as Record<string, unknown>;
      return route.fulfill({ status: 201, json: { ...row, lines: [] } }); }
    if (path.endsWith('/7')) return detailError
      ? route.fulfill({ status: 500, json: { errorCode: 'COMMON.SERVER_ERROR', traceId: 'ISS-DETAIL-QA-500' } })
      : route.fulfill({ json: { ...row, lines: [] } });
    return route.fulfill({ json: { items: [row], totalCount: 1, page: 1, pageSize: 20 } });
  });
  await page.goto('/inv/other-issues');
  await expect(page.getByTestId('inv-issue-row-7')).toBeVisible();
  await mkdir(qaScreenshots, { recursive: true });
  await chooseLanguage(page, 'en');
  await page.screenshot({ path: resolve(qaScreenshots, '5.6-normal-light-en.png'), fullPage: true, animations: 'disabled' });
  await chooseTheme(page, 'dark');
  await page.screenshot({ path: resolve(qaScreenshots, '5.6-normal-dark-en.png'), fullPage: true, animations: 'disabled' });
  detailError = true;
  for (const theme of ['dark', 'light'] as const) {
    await chooseTheme(page, theme);
    await page.getByTestId('inv-issue-row-7').getByRole('button', { name: 'II-0007' }).click();
    await expect(page.locator('nz-alert')).toContainText('ISS-DETAIL-QA-500');
    await expect(page.getByTestId('inv-issue-detail')).toHaveCount(0);
    await page.screenshot({ path: resolve(qaScreenshots, `5.6-detail500-${theme}-en.png`), fullPage: true, animations: 'disabled' });
  }
  detailError = false;
  await page.getByTestId('inv-issue-row-7').getByRole('button', { name: 'II-0007' }).click();
  await expect(page.getByTestId('inv-issue-detail')).toBeVisible();
  await expect(page.locator('nz-alert')).toHaveCount(0);
  await page.getByTestId('inv-issue-detail').getByRole('button', { name: 'Close' }).click();
  await chooseTheme(page, 'light');
  await chooseLanguage(page, 'zh-Hant');
  await page.getByTestId('inv-issue-new').click();
  await page.getByTestId('inv-issue-date').fill('2026-10-13');
  const line = page.getByTestId('inv-issue-line-0');
  await pickInventoryOption(page, line, '物料', 3);
  await pickInventoryOption(page, line, '倉庫', 4);
  await pickInventoryOption(page, line, '儲位', 5);
  await line.getByRole('textbox', { name: '數量' }).fill('1.000001');
  await line.getByRole('textbox', { name: '估算單價' }).fill('2.500001');
  await chooseLanguage(page, 'en');
  await expect(page.getByTestId('inv-issue-line-0')).toContainText('ITEM');
  await page.screenshot({ path: resolve(qaScreenshots, '5.5-normal-light-en.png'), fullPage: true, animations: 'disabled' });
  await chooseTheme(page, 'dark');
  await page.screenshot({ path: resolve(qaScreenshots, '5.5-normal-dark-en.png'), fullPage: true, animations: 'disabled' });
  await chooseTheme(page, 'light');
  await page.getByTestId('inv-issue-date').fill('');
  await line.getByRole('textbox', { name: 'Quantity' }).fill('');
  await line.getByRole('textbox', { name: 'Estimated unit cost' }).fill('bad');
  await page.getByRole('button', { name: 'Add line' }).click();
  await page.getByTestId('inv-issue-save').click();
  await expect(page.getByTestId('inv-issue-error')).toBeVisible();
  await page.screenshot({ path: resolve(qaScreenshots, '5.5-validation-light-en.png'), fullPage: true, animations: 'disabled' });
  await chooseTheme(page, 'dark');
  await page.screenshot({ path: resolve(qaScreenshots, '5.5-validation-dark-en.png'), fullPage: true, animations: 'disabled' });
  await page.getByTestId('inv-issue-line-1').getByRole('button', { name: 'Remove line' }).click();
  await page.getByTestId('inv-issue-date').fill('2026-10-13');
  await line.getByRole('textbox', { name: 'Quantity' }).fill('1.000001');
  await line.getByRole('textbox', { name: 'Estimated unit cost' }).fill('2.500001');
  await chooseTheme(page, 'light');
  await page.getByRole('link', { name: 'Back to issues' }).click();
  await expect(page.getByText('Leave without saving?')).toBeVisible();
  await page.screenshot({ path: resolve(qaScreenshots, '5.5-unsaved-light-en.png'), fullPage: true, animations: 'disabled' });
  await page.getByRole('button', { name: 'Keep editing' }).click();
  await chooseTheme(page, 'dark');
  await page.getByRole('link', { name: 'Back to issues' }).click();
  await expect(page.getByText('Leave without saving?')).toBeVisible();
  await page.screenshot({ path: resolve(qaScreenshots, '5.5-unsaved-dark-en.png'), fullPage: true, animations: 'disabled' });
  await page.getByRole('button', { name: 'Keep editing' }).click();
  await expect(page.getByTestId('inv-issue-date')).toHaveValue('2026-10-13');
  await chooseTheme(page, 'light');
  for (const status of [422, 500] as const) {
    createError = status;
    for (const theme of ['light', 'dark'] as const) {
      await chooseTheme(page, theme);
      await page.getByTestId('inv-issue-save').click();
      await expect(page.getByTestId('inv-issue-error')).toBeVisible();
      if (status === 500) await expect(page.getByTestId('inv-issue-error')).toContainText('ISS-CREATE-QA-500');
      await expect(page.getByTestId('inv-issue-line-0').getByRole('textbox', { name: 'Quantity' })).toHaveValue('1.000001');
      await page.screenshot({ path: resolve(qaScreenshots, `5.5-error${status}-${theme}-en.png`), fullPage: true, animations: 'disabled' });
    }
  }
  createError = null;
  createTimeout = true;
  for (const theme of ['light', 'dark'] as const) {
    await chooseTheme(page, theme);
    await page.getByTestId('inv-issue-save').click();
    await expect(page.getByTestId('inv-issue-error')).toBeVisible();
    await expect(page.getByTestId('inv-issue-error')).toContainText('Please check your network and try again.');
    await expect(page.getByTestId('inv-issue-line-0').getByRole('textbox', { name: 'Quantity' })).toHaveValue('1.000001');
    await page.screenshot({ path: resolve(qaScreenshots, `5.5-timeout-${theme}-en.png`), fullPage: true, animations: 'disabled' });
  }
  createTimeout = false;
  await chooseTheme(page, 'light');
  await chooseLanguage(page, 'zh-Hant');
  await page.getByTestId('inv-issue-save').click();
  await expect.poll(() => saved).toMatchObject({ businessDate: '2026-10-13',
    lines: [{ itemId: 3, warehouseId: 4, locationId: 5, quantity: '1.000001', unitCost: '2.500001' }] });
  await expect(page.getByTestId('inv-issue-row-7')).toBeVisible();
  await page.getByTestId('inv-issue-row-7').getByRole('button', { name: '送審' }).click();
  await expect.poll(() => submitted).toEqual({ version: 1 });
});

test.describe('INV-ISS-004 read only access', () => {
  test.use({ authorization: { ...E2E_AUTHORIZATION, isFullAccess: false,
    permissions: [{ code: 'INV.OTHER_ISSUE.VIEW', dataScope: 'Company' }] } });
  test('hides draft actions and guards create route', async ({ page }) => {
    await page.route('**/api/v1/inv/other-issues**', route => route.fulfill({ json: { items: [row], totalCount: 1 } }));
    await page.goto('/inv/other-issues');
    await expect(page.getByTestId('inv-issue-row-7')).toBeVisible();
    await expect(page.getByTestId('inv-issue-new')).toHaveCount(0);
    await expect(page.getByTestId('inv-issue-row-7').getByRole('button', { name: '送審' })).toHaveCount(0);
    await expect(page.getByTestId('inv-issue-row-7').getByRole('button', { name: '刪除' })).toHaveCount(0);
    await expect(page.getByTestId('inv-issue-row-7').getByRole('link', { name: '編輯出庫單' })).toHaveCount(0);
    await expect(page.getByRole('button', { name: '匯出供 Excel 使用' })).toBeVisible();
    await chooseLanguage(page, 'en');
    await page.screenshot({ path: resolve(qaScreenshots, '5.6-readonly-light-en.png'), fullPage: true, animations: 'disabled' });
    await chooseTheme(page, 'dark');
    await page.screenshot({ path: resolve(qaScreenshots, '5.6-readonly-dark-en.png'), fullPage: true, animations: 'disabled' });
    await page.goto('/inv/other-issues/new');
    await expect(page.getByTestId('error-page-403')).toBeVisible();
    await page.screenshot({ path: resolve(qaScreenshots, '5.5-forbidden-dark-en.png'), fullPage: true, animations: 'disabled' });
    await chooseTheme(page, 'light');
    await page.screenshot({ path: resolve(qaScreenshots, '5.5-forbidden-light-en.png'), fullPage: true, animations: 'disabled' });
    await page.goto('/inv/other-issues/7/edit');
    await expect(page.getByTestId('error-page-403')).toBeVisible();
    await page.screenshot({ path: resolve(qaScreenshots, '5.7-forbidden-light-en.png'), fullPage: true, animations: 'disabled' });
    await chooseTheme(page, 'dark');
    await page.screenshot({ path: resolve(qaScreenshots, '5.7-forbidden-dark-en.png'), fullPage: true, animations: 'disabled' });
  });
});

test('INV-ISS-004 edits a rejected issue and exports the filtered register', async ({ page, pageErrors }) => {
  test.setTimeout(60_000);
  pageErrors.allow(/Failed to load resource: the server responded with a status of (409|422|500)/);
  pageErrors.allow(/Failed to load resource: net::ERR_TIMED_OUT/);
  pageErrors.allowApi5xx(/\/api\/v1\/inv\/other-issues\/7$/, 500);
  await page.addInitScript(() => { window.print = () => sessionStorage.setItem('issue-printed', 'yes'); });
  await page.route('**/api/v1/md/items?**', route => route.fulfill({ json: { items: [
    { id: 3, code: 'ITEM', name: 'Bolt', isActive: true }], totalCount: 1 } }));
  await page.route('**/api/v1/md/warehouses?**', route => route.fulfill({ json: { items: [
    { id: 4, code: 'WH', name: 'Main', isActive: true }], totalCount: 1 } }));
  await page.route('**/api/v1/md/warehouses/4/locations?**', route => route.fulfill({ json: { items: [], totalCount: 0 } }));
  let updated: Record<string, unknown> | null = null;
  let activeReferences = false;
  let saveError: 409 | 422 | 500 | null = null;
  let saveTimeout = false;
  const rejected = { ...row, status: 'Rejected', version: 4 };
  await page.route('**/api/v1/inv/other-issues**', route => {
    const request = route.request(); const path = new URL(request.url()).pathname;
    if (path.endsWith('/saved-references')) return route.fulfill({ json: { items: [{ id: 3, code: 'ITEM', name: 'Bolt', trackingMode: 'None', isActive: activeReferences }], warehouses: [{ id: 4, code: 'WH', name: 'Main', isActive: activeReferences }], locations: [] } });
    if (request.method() === 'PUT') {
      if (saveTimeout) return route.abort('timedout');
      if (saveError) return route.fulfill({ status: saveError, json: {
        errorCode: saveError === 409 ? 'COMMON.CONCURRENCY.CONFLICT' : saveError === 422 ? 'INV.OTHER_ISSUE.NOT_DRAFT' : 'COMMON.SERVER_ERROR',
        ...(saveError === 500 ? { traceId: 'ISS-FORM-QA-500' } : {}),
      } });
      updated = request.postDataJSON() as Record<string, unknown>;
      activeReferences = true;
      return route.fulfill({ json: { ...rejected, status: 'Draft', version: 5, lines: [] } }); }
    if (path.endsWith('/7')) return route.fulfill({ json: { ...rejected,
      lines: [{ id: 9, lineNo: 1, itemId: 3, warehouseId: 4, locationId: null, quantity: 1, unitCost: 2, amount: 2 }] } });
    return route.fulfill({ json: { items: [rejected], totalCount: 1, page: 1, pageSize: 20 } });
  });
  await page.goto('/inv/other-issues');
  await expect(page.getByTestId('inv-issue-row-7')).toContainText('已駁回');
  const downloadPromise = page.waitForEvent('download');
  await page.getByRole('button', { name: '匯出供 Excel 使用' }).click();
  const download = await downloadPromise;
  expect(download.suggestedFilename()).toBe('other-issues.csv');
  await page.getByTestId('inv-issue-row-7').getByRole('button', { name: '列印' }).click();
  await expect(page.getByTestId('inv-issue-detail')).toContainText('ITEM · Bolt');
  await expect.poll(() => page.evaluate(() => sessionStorage.getItem('issue-printed'))).toBe('yes');
  await page.getByTestId('inv-issue-row-7').getByRole('link', { name: '編輯出庫單' }).click();
  const quantity = page.getByTestId('inv-issue-line-0').getByRole('textbox', { name: '數量' });
  await expect(quantity).toHaveValue('1');
  await quantity.fill('3');
  await expect(quantity).toHaveValue('3');
  await chooseLanguage(page, 'en');
  await page.screenshot({ path: resolve(qaScreenshots, '5.7-saved-inactive-light-en.png'), fullPage: true, animations: 'disabled' });
  await chooseTheme(page, 'dark');
  await page.screenshot({ path: resolve(qaScreenshots, '5.7-saved-inactive-dark-en.png'), fullPage: true, animations: 'disabled' });
  await chooseTheme(page, 'light');
  await chooseLanguage(page, 'zh-Hant');
  await page.getByTestId('inv-issue-save').click();
  await expect.poll(() => updated).toMatchObject({ version: 4, lines: [{ quantity: '3', itemId: 3, warehouseId: 4 }] });
  await expect(page.getByTestId('inv-issue-row-7')).toBeVisible();
  await page.getByTestId('inv-issue-row-7').getByRole('link', { name: '編輯出庫單' }).click();
  await expect(page.getByTestId('inv-issue-line-0')).toContainText('ITEM');
  await chooseLanguage(page, 'en');
  await page.screenshot({ path: resolve(qaScreenshots, '5.7-normal-light-en.png'), fullPage: true, animations: 'disabled' });
  await chooseTheme(page, 'dark');
  await page.screenshot({ path: resolve(qaScreenshots, '5.7-normal-dark-en.png'), fullPage: true, animations: 'disabled' });
  await chooseTheme(page, 'light');
  await page.getByTestId('inv-issue-date').fill('');
  await page.getByTestId('inv-issue-line-0').getByRole('textbox', { name: 'Quantity' }).fill('');
  await page.getByTestId('inv-issue-save').click();
  await expect(page.getByTestId('inv-issue-error')).toBeVisible();
  await page.screenshot({ path: resolve(qaScreenshots, '5.7-validation-light-en.png'), fullPage: true, animations: 'disabled' });
  await chooseTheme(page, 'dark');
  await page.screenshot({ path: resolve(qaScreenshots, '5.7-validation-dark-en.png'), fullPage: true, animations: 'disabled' });
  await page.getByTestId('inv-issue-date').fill('2026-10-13');
  await page.getByTestId('inv-issue-line-0').getByRole('textbox', { name: 'Quantity' }).fill('3');
  await chooseTheme(page, 'light');
  await page.evaluate(() => window.scrollTo(0, 0));
  await page.getByRole('link', { name: 'Back to issues' }).click();
  await expect(page.getByText('Leave without saving?')).toBeVisible();
  await page.screenshot({ path: resolve(qaScreenshots, '5.7-unsaved-light-en.png'), animations: 'disabled' });
  await page.getByRole('button', { name: 'Keep editing' }).click();
  await chooseTheme(page, 'dark');
  await page.evaluate(() => window.scrollTo(0, 0));
  await page.getByRole('link', { name: 'Back to issues' }).click();
  await expect(page.getByText('Leave without saving?')).toBeVisible();
  await page.screenshot({ path: resolve(qaScreenshots, '5.7-unsaved-dark-en.png'), animations: 'disabled' });
  await page.getByRole('button', { name: 'Keep editing' }).click();
  await expect(page.getByTestId('inv-issue-line-0').getByRole('textbox', { name: 'Quantity' })).toHaveValue('3');
  for (const status of [409, 422, 500] as const) {
    saveError = status;
    for (const theme of ['light', 'dark'] as const) {
      await chooseTheme(page, theme);
      await page.getByTestId('inv-issue-save').click();
      await expect(page.getByTestId('inv-issue-error')).toBeVisible();
      if (status === 500) await expect(page.getByTestId('inv-issue-error')).toContainText('ISS-FORM-QA-500');
      await expect(page.getByTestId('inv-issue-line-0').getByRole('textbox', { name: 'Quantity' })).toHaveValue('3');
      await page.screenshot({ path: resolve(qaScreenshots, `5.7-error${status}-${theme}-en.png`), fullPage: true, animations: 'disabled' });
    }
  }
  saveError = null;
  saveTimeout = true;
  for (const theme of ['light', 'dark'] as const) {
    await chooseTheme(page, theme);
    await page.getByTestId('inv-issue-save').click();
    await expect(page.getByTestId('inv-issue-error')).toBeVisible();
    await expect(page.getByTestId('inv-issue-error')).toContainText('Please check your network and try again.');
    await expect(page.getByTestId('inv-issue-line-0').getByRole('textbox', { name: 'Quantity' })).toHaveValue('3');
    await page.screenshot({ path: resolve(qaScreenshots, `5.7-timeout-${theme}-en.png`), fullPage: true, animations: 'disabled' });
  }
});

test('INV-ISS-004 keeps labels readable in three languages and dark mode', async ({ page, pageErrors }) => {
  pageErrors.allow(/Failed to load resource: the server responded with a status of 500/);
  pageErrors.allow(/Failed to load resource: net::ERR_FAILED/);
  pageErrors.allowApi5xx(/\/api\/v1\/inv\/other-issues(?:\?.*)?$/, 500);
  let fail: 'none' | 'server' | 'network' = 'none';
  await page.route('**/api/v1/inv/other-issues**', route => fail === 'network' ? route.abort('failed')
    : fail === 'server' ? route.fulfill({ status: 500, json: { errorCode: 'COMMON.SERVER_ERROR', traceId: 'ISS-QA-500' } })
    : route.fulfill({ json: { items: [], totalCount: 0 } }));
  await page.goto('/inv/other-issues');
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('其他出庫');
  await chooseLanguage(page, 'en');
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Other issues');
  await page.screenshot({ path: resolve(qaScreenshots, '5.6-empty-light-en.png'), fullPage: true, animations: 'disabled' });
  await chooseTheme(page, 'dark');
  await page.screenshot({ path: resolve(qaScreenshots, '5.6-empty-dark-en.png'), fullPage: true, animations: 'disabled' });
  await chooseTheme(page, 'light');
  await chooseLanguage(page, 'zh-Hans');
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('其他出库');
  await chooseTheme(page, 'dark');
  await expect(page.locator('link#erp-theme-dark')).toHaveAttribute('href', 'theme-dark.css');
  await expect(page.getByTestId('inv-issue-table')).toBeVisible();
  await chooseLanguage(page, 'en');
  await page.getByTestId('inv-issue-search').fill('missing');
  await page.getByRole('button', { name: 'Search' }).click();
  await expect(page.getByTestId('inv-issue-table')).toContainText('No issues match these filters.');
  await page.screenshot({ path: resolve(qaScreenshots, '5.6-no-results-dark-en.png'), fullPage: true, animations: 'disabled' });
  await chooseTheme(page, 'light');
  await page.screenshot({ path: resolve(qaScreenshots, '5.6-no-results-light-en.png'), fullPage: true, animations: 'disabled' });
  await page.getByLabel('From').fill('2026-10-14');
  await page.getByLabel('To').fill('2026-10-13');
  await page.getByRole('button', { name: 'Search' }).click();
  await expect(page.locator('#inv-issue-date-error')).toContainText('The end date cannot be before the start date.');
  await page.screenshot({ path: resolve(qaScreenshots, '5.6-validation-light-en.png'), fullPage: true, animations: 'disabled' });
  await chooseTheme(page, 'dark');
  await page.screenshot({ path: resolve(qaScreenshots, '5.6-validation-dark-en.png'), fullPage: true, animations: 'disabled' });
  await page.getByLabel('To').fill('2026-10-15');
  fail = 'server';
  await page.getByRole('button', { name: 'Search' }).click();
  await expect(page.locator('nz-alert')).toContainText('ISS-QA-500');
  await page.screenshot({ path: resolve(qaScreenshots, '5.6-error500-dark-en.png'), fullPage: true, animations: 'disabled' });
  await chooseTheme(page, 'light');
  await page.screenshot({ path: resolve(qaScreenshots, '5.6-error500-light-en.png'), fullPage: true, animations: 'disabled' });
  fail = 'network';
  await page.getByRole('button', { name: 'Search' }).click();
  await expect(page.locator('nz-alert')).toContainText('Unable to reach the server. Please check your network and try again.');
  await expect(page.getByTestId('inv-issue-table')).toContainText('Could not load issues');
  await expect(page.locator('nz-alert')).not.toContainText('ISS-QA-500');
  await page.screenshot({ path: resolve(qaScreenshots, '5.6-network-light-en.png'), fullPage: true, animations: 'disabled' });
  await chooseTheme(page, 'dark');
  await page.screenshot({ path: resolve(qaScreenshots, '5.6-network-dark-en.png'), fullPage: true, animations: 'disabled' });
  fail = 'none';
  await page.getByRole('button', { name: 'Search' }).click();
  await expect(page.locator('nz-alert')).toHaveCount(0);
  await expect(page.getByTestId('inv-issue-table')).toContainText('No issues match these filters.');
});

test('INV-SEL-005 issue selection is readable in light and dark modes', async ({ page }) => {
  await mockInventoryOptions(page, { items: [{ id: 3, code: 'ITEM', name: 'Bolt', trackingMode: 'None' }], warehouses: [] });
  await mkdir(qaScreenshots, { recursive: true });
  await page.goto('/inv/other-issues/new');
  const item = page.getByTestId('inv-issue-line-0').locator('button').first();
  await item.click();
  await expect(page.getByTestId('erp-select-title')).toHaveText('選擇物料');
  await page.screenshot({ path: resolve(qaScreenshots, '5.18-issue-normal-light-zh-Hant.png'), fullPage: true, animations: 'disabled' });
  await page.getByTestId('erp-select-cancel').click();
  await chooseTheme(page, 'dark');
  await item.click();
  await expect.poll(() => page.getByTestId('erp-select-dialog').evaluate(el => getComputedStyle(el).color)).toBe('rgb(230, 230, 230)');
  await page.screenshot({ path: resolve(qaScreenshots, '5.18-issue-normal-dark-zh-Hant.png'), fullPage: true, animations: 'disabled' });
});

test('INV-ISS-004 keeps the draft after insufficient stock on submit', async ({ page, pageErrors }) => {
  pageErrors.allow(/Failed to load resource: the server responded with a status of (409|422)/);
  pageErrors.allow(/Failed to load resource: net::ERR_TIMED_OUT/);
  let submitStatus: 409 | 422 = 422;
  let deleteStatus: 204 | 409 | 422 = 409;
  let deleteAttempts = 0;
  let deleted = false;
  let failAction: 'none' | 'submit' | 'delete' = 'none';
  await page.route('**/api/v1/inv/other-issues**', route => {
    const request = route.request();
    if (request.method() === 'POST' && new URL(request.url()).pathname.endsWith('/submit')) {
      if (failAction === 'submit') return route.abort('timedout');
      return route.fulfill({ status: submitStatus, json: { errorCode: submitStatus === 422 ? 'INV.STOCK.INSUFFICIENT' : 'COMMON.CONCURRENCY.CONFLICT' } });
    }
    if (request.method() === 'DELETE') {
      deleteAttempts++;
      if (failAction === 'delete') return route.abort('timedout');
      if (deleteStatus === 204) { deleted = true; return route.fulfill({ status: 204 }); }
      return route.fulfill({ status: deleteStatus, json: {
        errorCode: deleteStatus === 409 ? 'COMMON.CONCURRENCY.CONFLICT' : 'INV.OTHER_ISSUE.NOT_DRAFT' } });
    }
    return route.fulfill({ json: { items: deleted ? [] : [row], totalCount: deleted ? 0 : 1 } });
  });
  await page.goto('/inv/other-issues');
  await chooseLanguage(page, 'en');
  await page.getByTestId('inv-issue-row-7').getByRole('button', { name: 'Submit' }).click();
  await expect(page.locator('nz-alert')).toContainText('Insufficient stock');
  await expect(page.getByTestId('inv-issue-row-7')).toContainText('Draft');
  await expect(page.getByTestId('inv-issue-row-7').getByRole('button', { name: 'Submit' })).toBeEnabled();
  for (const theme of ['light', 'dark'] as const) {
    await chooseTheme(page, theme);
    await page.screenshot({ path: resolve(qaScreenshots, `5.6-submit422-${theme}-en.png`), fullPage: true, animations: 'disabled' });
  }
  submitStatus = 409;
  await page.getByTestId('inv-issue-row-7').getByRole('button', { name: 'Submit' }).click();
  await expect(page.locator('nz-alert')).toContainText('Someone else changed this record');
  for (const theme of ['dark', 'light'] as const) {
    await chooseTheme(page, theme);
    await page.screenshot({ path: resolve(qaScreenshots, `5.6-submit409-${theme}-en.png`), fullPage: true, animations: 'disabled' });
  }
  for (const status of [409, 422] as const) {
    deleteStatus = status;
    await page.getByTestId('inv-issue-row-7').getByRole('button', { name: 'Delete' }).click();
    await page.getByRole('button', { name: 'Delete', exact: true }).last().click();
    await expect.poll(() => deleteAttempts).toBe(status === 409 ? 1 : 2);
    await expect(page.locator('nz-alert')).toContainText(status === 409
      ? 'Someone else changed this record' : 'This issue can no longer be changed as a draft');
    await expect(page.getByTestId('inv-issue-row-7')).toContainText('Draft');
    for (const theme of ['light', 'dark'] as const) {
      await chooseTheme(page, theme);
      await page.screenshot({ path: resolve(qaScreenshots, `5.6-delete${status}-${theme}-en.png`), fullPage: true, animations: 'disabled' });
    }
  }
  failAction = 'submit';
  await page.getByTestId('inv-issue-row-7').getByRole('button', { name: 'Submit' }).click();
  await expect(page.locator('nz-alert')).toContainText('Unable to reach the server. Please check your network and try again.');
  await expect(page.getByTestId('inv-issue-row-7')).toContainText('Draft');
  for (const theme of ['light', 'dark'] as const) {
    await chooseTheme(page, theme);
    await page.screenshot({ path: resolve(qaScreenshots, `5.6-submit-timeout-${theme}-en.png`), fullPage: true, animations: 'disabled' });
  }
  failAction = 'delete';
  await page.getByTestId('inv-issue-row-7').getByRole('button', { name: 'Delete' }).click();
  await page.getByRole('button', { name: 'Delete', exact: true }).last().click();
  await expect.poll(() => deleteAttempts).toBe(3);
  await expect(page.locator('nz-alert')).toContainText('Unable to reach the server. Please check your network and try again.');
  await expect(page.getByTestId('inv-issue-row-7')).toContainText('Draft');
  for (const theme of ['dark', 'light'] as const) {
    await chooseTheme(page, theme);
    await page.screenshot({ path: resolve(qaScreenshots, `5.6-delete-timeout-${theme}-en.png`), fullPage: true, animations: 'disabled' });
  }
  failAction = 'none';
  deleteStatus = 204;
  await page.getByTestId('inv-issue-row-7').getByRole('button', { name: 'Delete' }).click();
  await expect(page.getByText('Delete this draft?')).toBeVisible();
  await page.getByRole('button', { name: 'Delete', exact: true }).last().click();
  await expect.poll(() => deleteAttempts).toBe(4);
  await expect(page.getByTestId('inv-issue-row-7')).toHaveCount(0);
  await expect(page.locator('nz-alert')).toHaveCount(0);
  await expect(page.getByText('No issues', { exact: true })).toBeVisible();
  for (const theme of ['light', 'dark'] as const) {
    await chooseTheme(page, theme);
    await page.screenshot({ path: resolve(qaScreenshots, `5.6-delete-success-${theme}-en.png`), fullPage: true, animations: 'disabled' });
  }
});
