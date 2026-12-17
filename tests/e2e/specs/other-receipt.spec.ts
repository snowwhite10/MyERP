import { mkdir } from 'node:fs/promises';
import { resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { mockInventoryOptions, pickInventoryOption } from '../support/inventory-selection';
import { E2E_AUTHORIZATION, chooseLanguage, chooseTheme, expect, test } from '../support/fixtures';

const row = { id: 7, documentNo: 'IR-0007', businessDate: '2026-10-13', status: 'Draft',
  remark: 'Opening', lineCount: 1, totalQuantity: 1, totalAmount: 2, version: 1 };
const qaScreenshots = resolve(fileURLToPath(new URL('.', import.meta.url)), '../../qa/INV/screenshots');
test('INV-REC-017 identifies missing receipt fields and keeps invalid drafts unsaved', async ({ page }) => {
  let writes = 0;
  await page.route('**/api/v1/inv/other-receipts**', route => {
    if (route.request().method() !== 'GET') writes++;
    return route.fulfill({ json: { items: [], totalCount: 0 } });
  });
  await page.goto('/inv/other-receipts/new');
  await page.getByTestId('inv-receipt-save').click();
  await expect(page.getByTestId('inv-receipt-date-error')).toContainText('請填業務日期');
  const line = page.getByTestId('inv-receipt-line-0');
  await expect(line.getByTestId('inv-receipt-item-error')).toContainText('請選擇物料');
  await expect(line.getByTestId('inv-receipt-warehouse-error')).toContainText('請選擇倉庫');
  await expect(line.getByTestId('inv-receipt-quantity-error')).toContainText('數量須為正數');
  await expect(page.getByTestId('inv-receipt-date')).toBeFocused();
  expect(writes).toBe(0);
  await mkdir(qaScreenshots, { recursive: true });
  await page.screenshot({ path: resolve(qaScreenshots, '5.2-validation-light-zh-Hant.png'), fullPage: true });
  await chooseTheme(page, 'dark');
  await page.screenshot({ path: resolve(qaScreenshots, '5.2-validation-dark-zh-Hant.png'), fullPage: true });
  await page.getByTestId('inv-receipt-remark').fill('Unsaved receipt');
  await chooseLanguage(page, 'en');
  await page.getByRole('link', { name: 'Back to receipts' }).click();
  await expect(page.getByText('Leave without saving?')).toBeVisible();
  await page.screenshot({ path: resolve(qaScreenshots, '5.2-unsaved-dark-en.png'), fullPage: true, animations: 'disabled' });
  await page.getByRole('button', { name: 'Keep editing' }).click();
  await expect(page.getByTestId('inv-receipt-date-error')).toBeVisible();
  await chooseTheme(page, 'light');
  await page.getByRole('link', { name: 'Back to receipts' }).click();
  await expect(page.getByText('Leave without saving?')).toBeVisible();
  await page.screenshot({ path: resolve(qaScreenshots, '5.2-unsaved-light-en.png'), fullPage: true, animations: 'disabled' });
  await page.getByRole('button', { name: 'Keep editing' }).click();
});
test('INV-REC-017 rejects an invalid edit before PUT and preserves the saved line', async ({ page }) => {
  let writes = 0;
  await page.route('**/api/v1/inv/other-receipts**', route => {
    const path = new URL(route.request().url()).pathname;
    if (route.request().method() !== 'GET') writes++;
    if (path.endsWith('/saved-references')) return route.fulfill({ json: {
      items: [{ id: 3, code: 'ITEM', name: 'Bolt', isActive: true }], warehouses: [{ id: 4, code: 'WH', name: 'Main', isActive: true }], locations: [] } });
    if (path.endsWith('/7')) return route.fulfill({ json: { ...row, lines: [
      { id: 9, lineNo: 1, itemId: 3, warehouseId: 4, locationId: null, quantity: 1, unitCost: 2, amount: 2, tracking: [] }] } });
    return route.fulfill({ json: { items: [row], totalCount: 1 } });
  });
  await page.goto('/inv/other-receipts/7/edit');
  const quantity = page.getByTestId('inv-receipt-line-0').getByRole('textbox', { name: '數量' });
  await expect(quantity).toHaveValue('1');
  await chooseLanguage(page, 'en');
  await expect(page.getByTestId('inv-receipt-line-0')).toContainText('ITEM · Bolt');
  await expect(page.getByTestId('inv-receipt-line-0')).toContainText('WH · Main');
  await page.screenshot({ path: resolve(qaScreenshots, '5.4-normal-light-en.png'), fullPage: true, animations: 'disabled' });
  await chooseTheme(page, 'dark');
  await page.screenshot({ path: resolve(qaScreenshots, '5.4-normal-dark-en.png'), fullPage: true, animations: 'disabled' });
  await chooseTheme(page, 'light');
  await chooseLanguage(page, 'zh-Hant');
  await quantity.fill('0');
  await page.getByTestId('inv-receipt-save').click();
  await expect(page.getByTestId('inv-receipt-quantity-error')).toContainText('數量須為正數');
  await expect(quantity).toBeFocused();
  expect(writes).toBe(0);
  await page.screenshot({ path: resolve(qaScreenshots, '5.4-validation-light-zh-Hant.png'), fullPage: true });
  await chooseTheme(page, 'dark');
  await page.screenshot({ path: resolve(qaScreenshots, '5.4-validation-dark-zh-Hant.png'), fullPage: true });
  await chooseLanguage(page, 'en');
  await page.getByRole('link', { name: 'Back to receipts' }).click();
  await expect(page.getByText('Leave without saving?')).toBeVisible();
  await page.screenshot({ path: resolve(qaScreenshots, '5.4-unsaved-dark-en.png'), fullPage: true, animations: 'disabled' });
  await page.getByRole('button', { name: 'Keep editing' }).click();
  await expect(page.getByTestId('inv-receipt-line-0').locator('input[aria-label="Quantity"]')).toHaveValue('0');
  await chooseTheme(page, 'light');
  await page.getByRole('link', { name: 'Back to receipts' }).click();
  await expect(page.getByText('Leave without saving?')).toBeVisible();
  await page.screenshot({ path: resolve(qaScreenshots, '5.4-unsaved-light-en.png'), fullPage: true, animations: 'disabled' });
  await page.getByRole('button', { name: 'Keep editing' }).click();
});
async function captureSelection(page: import('@playwright/test').Page, name: string): Promise<void> {
  await mkdir(qaScreenshots, { recursive: true });
  await page.screenshot({ path: resolve(qaScreenshots, `5.20-${name}.png`), fullPage: true, animations: 'disabled' });
}

test('INV-REC-006 creates a draft from MD selections and submits the saved row', async ({ page, pageErrors }) => {
  test.setTimeout(60_000);
  pageErrors.allow(/Failed to load resource: the server responded with a status of (409|422|500)/);
  pageErrors.allow(/Failed to load resource: net::ERR_TIMED_OUT/);
  pageErrors.allowApi5xx(/\/api\/v1\/inv\/other-receipts$/, 500);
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
  let submitError: 409 | 422 | null = null;
  let deleteError: 409 | 422 | null = null;
  let actionTimeout: 'submit' | 'delete' | null = null;
  let deleted = false;
  let rowStatus = 'Draft';
  let persistSubmit = false;
  let deleteAttempts = 0;
  await page.route('**/api/v1/inv/other-receipts**', route => {
    const request = route.request(); const path = new URL(request.url()).pathname;
    if (request.method() === 'POST' && path.endsWith('/submit')) {
      if (actionTimeout === 'submit') return route.abort('timedout');
      if (submitError) return route.fulfill({ status: submitError, json: { errorCode: submitError === 409
        ? 'COMMON.CONCURRENCY.CONFLICT' : 'INV.OTHER_RECEIPT.NOT_DRAFT' } });
      submitted = request.postDataJSON() as Record<string, unknown>;
      if (persistSubmit) rowStatus = 'PendingApproval';
      return route.fulfill({ json: { ...row, status: 'PendingApproval' } });
    }
    if (request.method() === 'DELETE') {
      deleteAttempts++;
      if (actionTimeout === 'delete') return route.abort('timedout');
      if (deleteError) return route.fulfill({ status: deleteError, json: { errorCode: deleteError === 409
        ? 'COMMON.CONCURRENCY.CONFLICT' : 'INV.OTHER_RECEIPT.NOT_DRAFT' } });
      deleted = true; return route.fulfill({ status: 204 });
    }
    if (request.method() === 'POST') {
      if (createTimeout) return route.abort('timedout');
      if (createError) return route.fulfill({ status: createError, json: {
        errorCode: createError === 422 ? 'MD.ITEM.INACTIVE' : 'COMMON.SERVER_ERROR',
        ...(createError === 500 ? { traceId: 'REC-CREATE-QA-500' } : {}),
      } });
      saved = request.postDataJSON() as Record<string, unknown>;
      return route.fulfill({ status: 201, json: { ...row, lines: [] } }); }
    if (path.endsWith('/7')) return route.fulfill({ json: { ...row, status: rowStatus, lines: [] } });
    return route.fulfill({ json: { items: deleted ? [] : [{ ...row, status: rowStatus }], totalCount: deleted ? 0 : 1, page: 1, pageSize: 20 } });
  });
  await page.goto('/inv/other-receipts');
  await expect(page.getByTestId('inv-receipt-row-7')).toBeVisible();
  await mkdir(qaScreenshots, { recursive: true });
  await page.screenshot({ path: resolve(qaScreenshots, '5.3-normal-light-zh-Hant.png'), fullPage: true });
  await chooseLanguage(page, 'zh-Hans');
  await page.screenshot({ path: resolve(qaScreenshots, '5.3-normal-light-zh-Hans.png'), fullPage: true });
  await chooseLanguage(page, 'en');
  await page.screenshot({ path: resolve(qaScreenshots, '5.3-normal-light-en.png'), fullPage: true });
  await chooseLanguage(page, 'zh-Hant');
  await chooseTheme(page, 'dark');
  await page.screenshot({ path: resolve(qaScreenshots, '5.3-normal-dark-zh-Hant.png'), fullPage: true });
  await page.getByTestId('inv-receipt-new').click();
  await page.getByTestId('inv-receipt-date').fill('2026-10-13');
  const line = page.getByTestId('inv-receipt-line-0');
  await pickInventoryOption(page, line, '物料', 3);
  await pickInventoryOption(page, line, '倉庫', 4);
  await pickInventoryOption(page, line, '儲位', 5);
  await line.getByRole('textbox', { name: '數量' }).fill('1.000001');
  await line.getByRole('textbox', { name: '單價' }).fill('2.500001');
  await mkdir(qaScreenshots, { recursive: true });
  await page.screenshot({ path: resolve(qaScreenshots, '5.2-normal-light-zh-Hant.png'), fullPage: true });
  await chooseLanguage(page, 'zh-Hans');
  await page.screenshot({ path: resolve(qaScreenshots, '5.2-normal-light-zh-Hans.png'), fullPage: true });
  await chooseLanguage(page, 'en');
  await page.screenshot({ path: resolve(qaScreenshots, '5.2-normal-light-en.png'), fullPage: true });
  await chooseLanguage(page, 'zh-Hant');
  await chooseTheme(page, 'dark');
  await page.screenshot({ path: resolve(qaScreenshots, '5.2-normal-dark-zh-Hant.png'), fullPage: true });
  await chooseLanguage(page, 'en');
  for (const status of [422, 500] as const) {
    createError = status;
    for (const theme of ['dark', 'light'] as const) {
      await chooseTheme(page, theme);
      await page.getByTestId('inv-receipt-save').click();
      await expect(page.getByTestId('inv-receipt-error')).toBeVisible();
      if (status === 500) await expect(page.getByTestId('inv-receipt-error')).toContainText('REC-CREATE-QA-500');
      await expect(line.getByRole('textbox', { name: 'Quantity' })).toHaveValue('1.000001');
      expect(saved).toBeNull();
      await page.screenshot({ path: resolve(qaScreenshots, `5.2-error${status}-${theme}-en.png`), fullPage: true, animations: 'disabled' });
    }
  }
  createError = null;
  createTimeout = true;
  for (const theme of ['light', 'dark'] as const) {
    await chooseTheme(page, theme);
    await page.getByTestId('inv-receipt-save').click();
    await expect(page.getByTestId('inv-receipt-error')).toContainText('Please check your network and try again.');
    await expect(line.getByRole('textbox', { name: 'Quantity' })).toHaveValue('1.000001');
    expect(saved).toBeNull();
    await page.screenshot({ path: resolve(qaScreenshots, `5.2-timeout-${theme}-en.png`), fullPage: true, animations: 'disabled' });
  }
  createTimeout = false;
  await chooseLanguage(page, 'zh-Hant');
  await page.getByTestId('inv-receipt-save').click();
  await expect.poll(() => saved).toMatchObject({ businessDate: '2026-10-13',
    lines: [{ itemId: 3, warehouseId: 4, locationId: 5, quantity: '1.000001', unitCost: '2.500001' }] });
  await expect(page.getByTestId('inv-receipt-row-7')).toBeVisible();
  await page.getByTestId('inv-receipt-row-7').getByRole('button', { name: '送審' }).click();
  await expect.poll(() => submitted).toEqual({ version: 1 });
  await chooseLanguage(page, 'en');
  for (const status of [422, 409] as const) {
    submitError = status;
    await page.getByTestId('inv-receipt-row-7').getByRole('button', { name: 'Submit' }).click();
    await expect(page.locator('nz-alert')).toContainText(status === 409
      ? 'Someone else changed this record' : 'This receipt can no longer be changed as a draft');
    await expect(page.getByTestId('inv-receipt-row-7')).toContainText('Draft');
    for (const theme of ['light', 'dark'] as const) {
      await chooseTheme(page, theme);
      await page.screenshot({ path: resolve(qaScreenshots, `5.3-submit${status}-${theme}-en.png`), fullPage: true, animations: 'disabled' });
    }
  }
  for (const status of [409, 422] as const) {
    deleteError = status;
    await page.getByTestId('inv-receipt-row-7').getByRole('button', { name: 'Delete' }).click();
    await page.getByRole('button', { name: 'Delete', exact: true }).last().click();
    await expect.poll(() => deleteAttempts).toBe(status === 409 ? 1 : 2);
    await expect(page.locator('nz-alert')).toContainText(status === 409
      ? 'Someone else changed this record' : 'This receipt can no longer be changed as a draft');
    await expect(page.getByTestId('inv-receipt-row-7')).toContainText('Draft');
    for (const theme of ['light', 'dark'] as const) {
      await chooseTheme(page, theme);
      await page.screenshot({ path: resolve(qaScreenshots, `5.3-delete${status}-${theme}-en.png`), fullPage: true, animations: 'disabled' });
    }
  }
  actionTimeout = 'submit';
  await page.getByTestId('inv-receipt-row-7').getByRole('button', { name: 'Submit' }).click();
  await expect(page.locator('nz-alert')).toContainText('Please check your network and try again.');
  await expect(page.getByTestId('inv-receipt-row-7')).toContainText('Draft');
  for (const theme of ['light', 'dark'] as const) {
    await chooseTheme(page, theme);
    await page.screenshot({ path: resolve(qaScreenshots, `5.3-submit-timeout-${theme}-en.png`), fullPage: true, animations: 'disabled' });
  }
  actionTimeout = 'delete';
  await page.getByTestId('inv-receipt-row-7').getByRole('button', { name: 'Delete' }).click();
  await page.getByRole('button', { name: 'Delete', exact: true }).last().click();
  await expect.poll(() => deleteAttempts).toBe(3);
  await expect(page.locator('nz-alert')).toContainText('Please check your network and try again.');
  await expect(page.getByTestId('inv-receipt-row-7')).toContainText('Draft');
  for (const theme of ['dark', 'light'] as const) {
    await chooseTheme(page, theme);
    await page.screenshot({ path: resolve(qaScreenshots, `5.3-delete-timeout-${theme}-en.png`), fullPage: true, animations: 'disabled' });
  }
  actionTimeout = null;
  deleteError = null;
  await page.getByTestId('inv-receipt-row-7').getByRole('button', { name: 'Delete' }).click();
  await expect(page.getByText('Delete this draft?')).toBeVisible();
  await page.getByRole('button', { name: 'Delete', exact: true }).last().click();
  await expect.poll(() => deleteAttempts).toBe(4);
  await expect(page.getByTestId('inv-receipt-row-7')).toHaveCount(0);
  await expect(page.locator('nz-alert')).toHaveCount(0);
  await expect(page.getByText('No receipts yet.', { exact: true })).toBeVisible();
  for (const theme of ['light', 'dark'] as const) {
    await chooseTheme(page, theme);
    await page.screenshot({ path: resolve(qaScreenshots, `5.3-delete-success-${theme}-en.png`), fullPage: true, animations: 'disabled' });
  }
  deleted = false;
  rowStatus = 'Draft';
  persistSubmit = true;
  submitError = null;
  await page.reload();
  await expect(page.getByTestId('inv-receipt-row-7')).toContainText('Draft');
  await page.getByTestId('inv-receipt-row-7').getByRole('button', { name: 'Submit' }).click();
  await expect(page.getByTestId('inv-receipt-row-7')).toContainText('Pending approval');
  for (const theme of ['light', 'dark'] as const) {
    await chooseTheme(page, theme);
    await page.screenshot({ path: resolve(qaScreenshots, `5.3-submit-success-${theme}-en.png`), fullPage: true, animations: 'disabled' });
  }
});

test.describe('INV-REC-006 read only access', () => {
  test.use({ authorization: { ...E2E_AUTHORIZATION, isFullAccess: false,
    permissions: [{ code: 'INV.OTHER_RECEIPT.VIEW', dataScope: 'Company' }] } });
  test('hides draft actions and guards create and edit routes', async ({ page }) => {
    await page.route('**/api/v1/inv/other-receipts**', route => route.fulfill({ json: { items: [row], totalCount: 1 } }));
    await page.goto('/inv/other-receipts');
    await expect(page.getByTestId('inv-receipt-row-7')).toBeVisible();
    await page.screenshot({ path: resolve(qaScreenshots, '5.3-view-only-light-zh-Hant.png'), fullPage: true });
    await expect(page.getByTestId('inv-receipt-new')).toHaveCount(0);
    await expect(page.getByTestId('inv-receipt-row-7').getByRole('button', { name: '送審' })).toHaveCount(0);
    await page.goto('/inv/other-receipts/new');
    await expect(page.getByTestId('error-page-403')).toBeVisible();
    await chooseLanguage(page, 'en');
    await page.screenshot({ path: resolve(qaScreenshots, '5.2-forbidden-light-en.png'), fullPage: true, animations: 'disabled' });
    await chooseTheme(page, 'dark');
    await page.screenshot({ path: resolve(qaScreenshots, '5.2-forbidden-dark-en.png'), fullPage: true, animations: 'disabled' });
    await page.goto('/inv/other-receipts/7/edit');
    await expect(page.getByTestId('error-page-403')).toBeVisible();
    await expect(page.getByTestId('inv-receipt-save')).toHaveCount(0);
    await page.screenshot({ path: resolve(qaScreenshots, '5.4-forbidden-dark-en.png'), fullPage: true, animations: 'disabled' });
    await chooseTheme(page, 'light');
    await page.screenshot({ path: resolve(qaScreenshots, '5.4-forbidden-light-en.png'), fullPage: true, animations: 'disabled' });
  });
});

test('INV-REC-006 edits a rejected receipt and exports the filtered register', async ({ page, pageErrors }) => {
  test.setTimeout(60_000);
  pageErrors.allow(/Failed to load resource: the server responded with a status of (409|422|500)/);
  pageErrors.allow(/Failed to load resource: net::ERR_TIMED_OUT/);
  pageErrors.allowApi5xx(/\/api\/v1\/inv\/other-receipts\/7$/, 500);
  await page.addInitScript(() => { window.print = () => sessionStorage.setItem('receipt-printed', 'yes'); });
  await page.route('**/api/v1/md/items?**', route => route.fulfill({ json: { items: [
    { id: 3, code: 'ITEM', name: 'Bolt', isActive: true }], totalCount: 1 } }));
  await page.route('**/api/v1/md/warehouses?**', route => route.fulfill({ json: { items: [
    { id: 4, code: 'WH', name: 'Main', isActive: true }], totalCount: 1 } }));
  await page.route('**/api/v1/md/warehouses/4/locations?**', route => route.fulfill({ json: { items: [], totalCount: 0 } }));
  let updated: Record<string, unknown> | null = null;
  let saveError: 409 | 422 | 500 | null = null;
  let saveTimeout = false;
  const rejected = { ...row, status: 'Rejected', version: 4 };
  await page.route('**/api/v1/inv/other-receipts**', route => {
    const request = route.request(); const path = new URL(request.url()).pathname;
    if (path.endsWith('/saved-references')) return route.fulfill({ json: { items: [{ id: 3, code: 'ITEM', name: 'Bolt', trackingMode: 'None', isActive: false }], warehouses: [{ id: 4, code: 'WH', name: 'Main', isActive: false }], locations: [] } });
    if (request.method() === 'PUT') {
      if (saveTimeout) return route.abort('timedout');
      if (saveError) return route.fulfill({ status: saveError, json: {
        errorCode: saveError === 409 ? 'COMMON.CONCURRENCY.CONFLICT' : saveError === 422 ? 'INV.OTHER_RECEIPT.NOT_DRAFT' : 'COMMON.SERVER_ERROR',
        ...(saveError === 500 ? { traceId: 'REC-FORM-QA-500' } : {}),
      } });
      updated = request.postDataJSON() as Record<string, unknown>;
      return route.fulfill({ json: { ...rejected, status: 'Draft', version: 5, lines: [] } }); }
    if (path.endsWith('/7')) return route.fulfill({ json: { ...rejected,
      lines: [{ id: 9, lineNo: 1, itemId: 3, warehouseId: 4, locationId: null, quantity: 1, unitCost: 2, amount: 2 }] } });
    return route.fulfill({ json: { items: [rejected], totalCount: 1, page: 1, pageSize: 20 } });
  });
  await page.goto('/inv/other-receipts');
  await expect(page.getByTestId('inv-receipt-row-7')).toContainText('已駁回');
  const downloadPromise = page.waitForEvent('download');
  await page.getByRole('button', { name: '匯出供 Excel 使用' }).click();
  const download = await downloadPromise;
  expect(download.suggestedFilename()).toBe('other-receipts.csv');
  await page.getByTestId('inv-receipt-row-7').getByRole('button', { name: '列印' }).click();
  await expect(page.getByTestId('inv-receipt-detail')).toContainText('ITEM · Bolt');
  await expect.poll(() => page.evaluate(() => sessionStorage.getItem('receipt-printed'))).toBe('yes');
  await page.getByTestId('inv-receipt-row-7').getByRole('link', { name: '編輯入庫單' }).click();
  const quantity = page.getByTestId('inv-receipt-line-0').getByRole('textbox', { name: '數量' });
  await expect(quantity).toHaveValue('1');
  await page.screenshot({ path: resolve(qaScreenshots, '5.4-saved-inactive-light-zh-Hant.png'), fullPage: true });
  await quantity.fill('3');
  await expect(quantity).toHaveValue('3');
  await page.getByTestId('inv-receipt-save').click();
  await expect.poll(() => updated).toMatchObject({ version: 4, lines: [{ quantity: '3', itemId: 3, warehouseId: 4 }] });
  await page.getByTestId('inv-receipt-row-7').getByRole('link', { name: '編輯入庫單' }).click();
  await chooseLanguage(page, 'en');
  for (const status of [409, 422, 500] as const) {
    saveError = status;
    for (const theme of ['light', 'dark'] as const) {
      await chooseTheme(page, theme);
      await page.getByTestId('inv-receipt-line-0').getByRole('textbox', { name: 'Quantity' }).fill('3');
      await page.getByTestId('inv-receipt-save').click();
      await expect(page.getByTestId('inv-receipt-error')).toBeVisible();
      if (status === 500) await expect(page.getByTestId('inv-receipt-error')).toContainText('REC-FORM-QA-500');
      await expect(page.getByTestId('inv-receipt-line-0').getByRole('textbox', { name: 'Quantity' })).toHaveValue('3');
      await page.screenshot({ path: resolve(qaScreenshots, `5.4-error${status}-${theme}-en.png`), fullPage: true, animations: 'disabled' });
    }
  }
  saveError = null;
  saveTimeout = true;
  for (const theme of ['light', 'dark'] as const) {
    await chooseTheme(page, theme);
    await page.getByTestId('inv-receipt-save').click();
    await expect(page.getByTestId('inv-receipt-error')).toContainText('Please check your network and try again.');
    await expect(page.getByTestId('inv-receipt-line-0').getByRole('textbox', { name: 'Quantity' })).toHaveValue('3');
    await page.screenshot({ path: resolve(qaScreenshots, `5.4-timeout-${theme}-en.png`), fullPage: true, animations: 'disabled' });
  }
});

test('INV-REC-006 keeps labels readable in three languages and dark mode', async ({ page, pageErrors }) => {
  pageErrors.allow(/Failed to load resource: the server responded with a status of 500/);
  pageErrors.allowApi5xx(/\/api\/v1\/inv\/other-receipts(?:\?.*)?$/, 500);
  let fail = false;
  await page.route('**/api/v1/inv/other-receipts**', route => fail
    ? route.fulfill({ status: 500, json: { errorCode: 'COMMON.SERVER_ERROR', traceId: 'REC-QA-500' } })
    : route.fulfill({ json: { items: [], totalCount: 0 } }));
  await page.goto('/inv/other-receipts');
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('其他入庫');
  await expect(page.getByTestId('inv-receipt-table')).toContainText('尚無入庫單');
  await page.screenshot({ path: resolve(qaScreenshots, '5.3-empty-light-zh-Hant.png'), fullPage: true });
  await chooseLanguage(page, 'en');
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Other receipts');
  await chooseLanguage(page, 'zh-Hans');
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('其他入库');
  await chooseTheme(page, 'dark');
  await expect(page.locator('link#erp-theme-dark')).toHaveAttribute('href', 'theme-dark.css');
  await expect(page.getByTestId('inv-receipt-table')).toBeVisible();
  await chooseLanguage(page, 'zh-Hant');
  await page.screenshot({ path: resolve(qaScreenshots, '5.3-empty-dark-zh-Hant.png'), fullPage: true });
  fail = true;
  await page.getByRole('button', { name: '搜尋' }).click();
  await expect(page.getByTestId('inv-receipt-table')).toContainText('讀取入庫單失敗');
  await expect(page.locator('nz-alert')).toContainText('REC-QA-500');
  await page.screenshot({ path: resolve(qaScreenshots, '5.3-error500-dark-zh-Hant.png'), fullPage: true });
  await chooseTheme(page, 'light');
  await page.screenshot({ path: resolve(qaScreenshots, '5.3-error500-light-zh-Hant.png'), fullPage: true });
  fail = false;
  await page.getByTestId('inv-receipt-search').fill('missing');
  await page.getByRole('button', { name: '搜尋' }).click();
  await expect(page.getByTestId('inv-receipt-table')).toContainText('沒有符合篩選條件的入庫單');
  await page.screenshot({ path: resolve(qaScreenshots, '5.3-no-results-light-zh-Hant.png'), fullPage: true });
  await chooseTheme(page, 'dark');
  await page.screenshot({ path: resolve(qaScreenshots, '5.3-no-results-dark-zh-Hant.png'), fullPage: true });
  await page.getByLabel('起日').fill('2026-10-14');
  await page.getByLabel('迄日').fill('2026-10-13');
  await page.getByRole('button', { name: '搜尋' }).click();
  await expect(page.locator('#inv-receipt-date-error')).toContainText('迄日不可早於起日');
  await expect(page.getByLabel('迄日')).toBeFocused();
  await page.screenshot({ path: resolve(qaScreenshots, '5.3-validation-dark-zh-Hant.png'), fullPage: true });
  await chooseTheme(page, 'light');
  await page.screenshot({ path: resolve(qaScreenshots, '5.3-validation-light-zh-Hant.png'), fullPage: true });
});

test('INV-SEL-004 cancel and Esc keep the receipt draft unchanged', async ({ page }) => {
  await mockInventoryOptions(page, { items: [{ id: 3, code: 'ITEM', name: 'Bolt', trackingMode: 'None' }], warehouses: [] });
  await page.goto('/inv/other-receipts/new');
  const line = page.getByTestId('inv-receipt-line-0');
  await expect(line.getByRole('button', { name: '儲位' })).toBeDisabled();
  await expect(line.getByRole('button', { name: '儲位' })).toHaveAttribute('title', '請先選擇倉庫');
  await line.getByRole('button', { name: '物料' }).click();
  await page.getByTestId('erp-select-row-3').click();
  await page.getByTestId('erp-select-cancel').click();
  await expect(line.getByRole('button', { name: '物料' })).toHaveText('—');
  await line.getByRole('button', { name: '物料' }).click();
  await page.getByTestId('erp-select-row-3').click();
  await page.keyboard.press('Escape');
  await expect(page.getByTestId('erp-select-dialog')).toHaveCount(0);
  await expect(line.getByRole('button', { name: '物料' })).toHaveText('—');
});

test('INV-SEL-005 selection stays readable in three languages and dark mode', async ({ page }) => {
  await mockInventoryOptions(page, { items: [{ id: 3, code: 'ITEM', name: 'Bolt', trackingMode: 'None' }], warehouses: [] });
  await page.goto('/inv/other-receipts/new');
  const item = page.getByTestId('inv-receipt-line-0').locator('button').first();
  await item.click();
  await expect(page.getByTestId('erp-select-title')).toHaveText('選擇物料');
  await captureSelection(page, 'receipt-normal-light-zh-Hant');
  await page.getByTestId('erp-select-cancel').click();
  await chooseTheme(page, 'dark');
  await item.click();
  await expect(page.getByTestId('erp-select-title')).toHaveText('選擇物料');
  await expect.poll(() => page.getByTestId('erp-select-dialog').evaluate(el => getComputedStyle(el).color)).toBe('rgb(230, 230, 230)');
  await captureSelection(page, 'receipt-normal-dark-zh-Hant');
  await page.getByTestId('erp-select-cancel').click();
  await chooseLanguage(page, 'zh-Hans');
  await item.click();
  await expect(page.getByTestId('erp-select-title')).toHaveText('选择物料');
  await captureSelection(page, 'receipt-normal-dark-zh-Hans');
  await page.getByTestId('erp-select-cancel').click();
  await chooseLanguage(page, 'en');
  await item.click();
  await expect(page.getByTestId('erp-select-title')).toHaveText('Select item');
  await captureSelection(page, 'receipt-normal-dark-en');
});

test('INV-SEL-006 shows a saved inactive reference and the MD rejection reason', async ({ page, pageErrors }) => {
  pageErrors.allow(/Failed to load resource: the server responded with a status of 422/);
  let writes = 0;
  await mockInventoryOptions(page, { items: [{ id: 9, code: 'NEW', name: 'Active item', trackingMode: 'None' }], warehouses: [] });
  await page.route('**/api/v1/inv/other-receipts/7**', route => {
    const request = route.request(); const path = new URL(request.url()).pathname;
    if (path.endsWith('/saved-references')) return route.fulfill({ json: { items: [{ id: 3, code: 'OLD', name: 'Inactive item', trackingMode: 'None', isActive: false }], warehouses: [{ id: 4, code: 'WH', name: 'Main', isActive: true }], locations: [] } });
    if (request.method() === 'PUT') { writes++;
      return route.fulfill({ status: 422, json: { errorCode: 'MD.ITEM.INACTIVE', title: 'Item inactive' } }); }
    return route.fulfill({ json: { ...row, lines: [{ id: 9, lineNo: 1, itemId: 3, warehouseId: 4, locationId: null, quantity: 1, unitCost: 2, amount: 2, tracking: [] }] } });
  });
  await page.goto('/inv/other-receipts/7/edit');
  const line = page.getByTestId('inv-receipt-line-0');
  await expect(line.getByRole('button', { name: '物料' })).toContainText('OLD · Inactive item (已停用)');
  await line.getByRole('button', { name: '物料' }).click();
  await expect(page.getByTestId('erp-select-row-3')).toHaveCount(0);
  await expect(page.getByTestId('erp-select-row-9')).toBeVisible();
  await page.getByTestId('erp-select-cancel').click();
  await page.getByTestId('inv-receipt-save').click();
  await expect(page.getByTestId('inv-receipt-error')).toContainText('此物料已停用');
  await captureSelection(page, 'receipt-inactive-error-light-zh-Hant');
  await expect(line.getByRole('button', { name: '物料' })).toContainText('OLD · Inactive item (已停用)');
  expect(writes).toBe(1);
});
