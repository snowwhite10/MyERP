import { mkdir } from 'node:fs/promises';
import type { Page } from '@playwright/test';
import { chooseLanguage, chooseTheme, expect, test } from '../support/fixtures';

const PATH = '/ap/purchase-payments';
const DIRECTORY = '../../tests/qa/FI/screenshots';
const account = (code: string, name: string) => ({ id: Number(code), code, name, isActive: true, isPostable: true });
const configuredMap = { configured: true, version: 1, unappliedPaymentAccount: account('1191', 'Prepaid payments'),
  payableAccount: account('2101', 'Accounts payable'), purchaseInvoicePayableAccountCode: '2101', warnings: [],
  createdAt: '2026-12-09T23:47:00', createdBy: 1, updatedAt: null, updatedBy: null };
const unconfiguredMap = { configured: false, version: 0, unappliedPaymentAccount: null, payableAccount: null,
  purchaseInvoicePayableAccountCode: '2101', warnings: [], createdAt: null, createdBy: null, updatedAt: null, updatedBy: null };
const posted = { id: 8, documentNo: 'PP2026120008', supplierId: 3, supplierCode: 'SUP1', supplierName: 'Acme Parts',
  businessDate: '2026-12-09', currency: 'TWD', amount: 'AMOUNT', unappliedAmount: 'UNAPPLIED', bankAccountId: 9, bankAccountCode: 'BANK',
  bankAccountName: 'Main bank', bankReference: 'WD-8', status: 'Posted', version: 3, journalId: 55 };
const postedJson = JSON.stringify(posted).replace('"AMOUNT"', '999999999999999.9999').replace('"UNAPPLIED"', '400.0001');

async function capture(page: Page, name: string): Promise<void> {
  await mkdir(DIRECTORY, { recursive: true });
  await page.screenshot({ path: `${DIRECTORY}/${name}.png`, fullPage: true, animations: 'disabled' });
}

test('FI-PP-UI-101 list: exact amounts, unapplied vs not posted, map warning, empty and 500 in three languages and both themes', async ({ page, pageErrors }) => {
  let mode: 'rows' | 'empty' | 'fail' = 'rows';
  let map: object = unconfiguredMap;
  const reads: URLSearchParams[] = [];
  pageErrors.allowApi5xx(/\/api\/v1\/ap\/purchase-payments/, 500);
  pageErrors.allow(/^console: Failed to load resource: the server responded with a status of 500/);
  await page.route('**/api/v1/gl/purchase-payment-account-map', route => route.fulfill({ json: map }));
  await page.route('**/api/v1/ap/purchase-payments**', route => {
    reads.push(new URL(route.request().url()).searchParams);
    if (mode === 'fail') return route.fulfill({ status: 500, json: { status: 500, traceId: 'pp-trace-1' } });
    if (mode === 'empty') return route.fulfill({ json: { items: [], totalCount: 0, page: 1, pageSize: 20 } });
    const draft = JSON.stringify({ ...posted, id: 7, documentNo: 'PP2026120007', unappliedAmount: null, status: 'Draft', version: 1,
      journalId: null, bankReference: 'WD-7', amount: 'X' }).replace('"X"', '1200.5');
    return route.fulfill({ contentType: 'application/json', body: `{"items":[${postedJson},${draft}],"totalCount":2,"page":1,"pageSize":20}` });
  });
  await page.goto(PATH);
  await expect(page.getByTestId('fi-pp-row-8')).toContainText('999,999,999,999,999.9999 TWD');
  await expect(page.getByTestId('fi-pp-unapplied-8')).toContainText('400.0001 TWD');
  await expect(page.getByTestId('fi-pp-unapplied-7')).toContainText('尚未過帳');
  await expect(page.getByTestId('fi-pp-map-warning')).toContainText('財務尚未設定付款科目');
  await expect(page.locator('erp-purchase-payment-page .hint')).toContainText('付款核銷核准後才會減少');
  await expect(page.getByTestId('fi-pp-scroll-hint')).toBeVisible();
  await capture(page, '6.7-normal-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, '6.7-normal-dark-zh-Hant');
  await chooseLanguage(page, 'en');
  await expect(page.getByTestId('fi-pp-unapplied-7')).toContainText('Not posted');
  await capture(page, '6.7-normal-dark-en');
  await chooseTheme(page, 'light'); await capture(page, '6.7-normal-light-en');
  await chooseLanguage(page, 'zh-Hans');
  await expect(page.getByTestId('fi-pp-map-warning')).toContainText('财务尚未设置付款科目');
  await capture(page, '6.7-normal-light-zh-Hans');
  await chooseTheme(page, 'dark'); await capture(page, '6.7-normal-dark-zh-Hans');
  await chooseLanguage(page, 'zh-Hant'); await chooseTheme(page, 'light');

  map = configuredMap; mode = 'empty';
  await page.getByTestId('fi-pp-unapplied-only').check();
  await page.getByTestId('fi-pp-search').click();
  await expect(page.getByTestId('fi-pp-table')).toContainText('沒有符合條件的付款');
  expect(reads.at(-1)!.get('unappliedOnly')).toBe('true');
  await expect(page).toHaveURL(/unappliedOnly=true/);
  await expect(page.getByTestId('fi-pp-map-warning')).toHaveCount(0);
  await expect(page.getByTestId('fi-pp-scroll-hint')).toHaveCount(0);
  await capture(page, '6.7-search-empty-light-zh-Hant');
  await chooseLanguage(page, 'en');
  await expect(page.getByTestId('fi-pp-table')).toContainText('No purchase payments match these filters.');
  await capture(page, '6.7-search-empty-light-en');
  await chooseLanguage(page, 'zh-Hant');
  await page.getByTestId('fi-pp-reset').click();
  await expect(page.getByTestId('fi-pp-table')).toContainText('尚無採購付款');
  await expect(page.getByTestId('fi-pp-scroll-hint')).toHaveCount(0);
  await capture(page, '6.7-empty-light-zh-Hant');
  mode = 'fail';
  await page.getByTestId('fi-pp-search').click();
  await expect(page.getByTestId('fi-pp-error')).toContainText('pp-trace-1');
  await expect(page.getByTestId('fi-pp-scroll-hint')).toHaveCount(0);
  await capture(page, '6.7-server-error-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, '6.7-server-error-dark-zh-Hant');
  mode = 'rows';
  await page.getByTestId('fi-pp-retry').click();
  await expect(page.getByTestId('fi-pp-row-8')).toBeVisible();
  await expect(page.getByTestId('fi-pp-error')).toHaveCount(0);
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= document.documentElement.clientWidth)).toBe(true);
});

test('FI-PP-UI-102 create, validation, 422 posting rejection, zero-step posting notice and list agree with saved data', async ({ page, pageErrors }) => {
  let saved: Record<string, unknown> | null = null;
  let version = 0;
  let rejectSubmit = true;
  pageErrors.allow(/^console: Failed to load resource: the server responded with a status of 422/);
  const detail = () => ({ id: 7, documentNo: 'PP2026120007', supplierId: 3, supplierCode: 'SUP1', supplierName: 'Acme Parts',
    bankAccountId: 9, bankAccountCode: 'BANK', bankAccountName: 'Main bank', bankReference: saved?.['bankReference'],
    businessDate: saved?.['businessDate'], currency: 'TWD', amount: saved?.['amount'], remark: saved?.['remark'],
    status: saved?.['status'], version, unappliedAmount: saved?.['status'] === 'Posted' ? saved['amount'] : null,
    journalId: saved?.['status'] === 'Posted' ? 55 : null });
  await page.route('**/api/v1/gl/purchase-payment-account-map', route => route.fulfill({ json: configuredMap }));
  await page.route('**/api/v1/md/suppliers**', route => route.fulfill({ json: { items: [
    { id: 3, code: 'SUP1', name: 'Acme Parts', categoryId: null, isActive: true, version: 1, reviewStatus: 'Approved' },
    { id: 4, code: 'SUP2', name: 'Pending Co', categoryId: null, isActive: true, version: 1, reviewStatus: 'Pending' }], totalCount: 2 } }));
  await page.route('**/api/v1/md/fund-accounts**', route => route.fulfill({ json: { items: [
    { id: 9, code: 'BANK', name: 'Main bank', isActive: true, version: 1 }], totalCount: 1 } }));
  await page.route('**/api/v1/ap/purchase-payments**', async route => {
    const request = route.request(); const url = new URL(request.url()); const method = request.method();
    if (method === 'GET' && url.pathname.endsWith('/purchase-payments')) {
      const items = saved ? [detail()] : [];
      return route.fulfill({ json: { items, totalCount: items.length, page: 1, pageSize: 20 } });
    }
    if (method === 'GET') return route.fulfill({ json: detail() });
    if (method === 'POST' && url.pathname.endsWith('/purchase-payments')) {
      saved = { ...request.postDataJSON(), status: 'Draft' }; version = 1;
      return route.fulfill({ status: 201, json: detail() });
    }
    if (method === 'POST' && url.pathname.endsWith('/submit')) {
      if (rejectSubmit) { rejectSubmit = false; return route.fulfill({ status: 422,
        json: { status: 422, errorCode: 'FI.PURCHASE_PAYMENT_POSTING.MAPPING_MISSING', traceId: 'pp-post-1' } }); }
      saved = { ...saved, status: 'Posted' }; version = 3;
      return route.fulfill({ json: { id: 7, documentNo: 'PP2026120007', status: 'Posted', version, approval: {}, posting: {} } });
    }
    return route.fulfill({ status: 404, json: {} });
  });
  await page.goto(PATH);
  await page.getByTestId('fi-pp-create').click();
  await expect(page.getByTestId('fi-pp-supplier').locator('option')).toHaveCount(2);
  await page.getByTestId('fi-pp-save').click();
  await expect(page.getByTestId('fi-pp-form')).toContainText('請選擇已核准的供應商');
  expect(saved).toBeNull();
  await capture(page, '6.8-validation-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, '6.8-validation-dark-zh-Hant');
  await chooseTheme(page, 'light');
  await page.getByTestId('fi-pp-supplier').selectOption({ label: 'SUP1 · Acme Parts' });
  await page.getByTestId('fi-pp-fund').selectOption({ label: 'BANK · Main bank' });
  await page.getByTestId('fi-pp-reference').fill(' WD-7 ');
  await page.getByTestId('fi-pp-date').fill('2026-12-10');
  await page.getByTestId('fi-pp-amount').fill('999999999999999.9999');
  await page.getByTestId('fi-pp-save').click();
  await expect(page.getByTestId('fi-pp-notice')).toContainText('付款已儲存');
  expect(saved).toMatchObject({ supplierId: 3, bankAccountId: 9, bankReference: 'WD-7', amount: '999999999999999.9999' });
  await expect(page.getByTestId('fi-pp-saved-amount')).toContainText('999,999,999,999,999.9999 TWD');
  await expect(page.getByTestId('fi-pp-row-7')).toContainText('尚未過帳');
  await expect(page.getByTestId('fi-pp-saved-unapplied')).toContainText('尚未過帳');
  await expect(page.getByTestId('fi-pp-saved-journal')).toHaveText('—');
  await capture(page, '6.8-created-light-zh-Hant');
  await page.getByTestId('fi-pp-submit').click();
  await expect(page.getByTestId('fi-pp-write-error')).toContainText('尚未設定付款科目，沒有過帳');
  await expect(page.getByTestId('fi-pp-notice')).toHaveCount(0);
  expect(saved!['status']).toBe('Draft');
  await capture(page, '6.9-posting-rejected-light-zh-Hant');
  await page.getByTestId('fi-pp-submit').click();
  await expect(page.getByTestId('fi-pp-notice')).toContainText('已核准並過帳為未核銷付款');
  await expect(page.getByTestId('fi-pp-notice')).toContainText('應付帳款要到付款核銷核准後才會減少');
  await expect(page.getByTestId('fi-pp-saved-status')).toContainText('已過帳');
  await expect(page.getByTestId('fi-pp-unapplied-7')).toContainText('999,999,999,999,999.9999 TWD');
  await expect(page.getByTestId('fi-pp-row-7')).toContainText('#55');
  await expect(page.getByTestId('fi-pp-saved-unapplied')).toContainText('999,999,999,999,999.9999 TWD');
  await expect(page.getByTestId('fi-pp-saved-journal')).toHaveText('#55');
  await expect(page.getByTestId('fi-pp-edit')).toHaveCount(0);
  await capture(page, '6.9-posted-light-zh-Hant');
  await chooseLanguage(page, 'en');
  await expect(page.getByTestId('fi-pp-notice')).toContainText('Accounts payable is unchanged');
  await chooseTheme(page, 'dark'); await capture(page, '6.9-posted-dark-en');
});

test('FI-PAY-MAP-UI-101 payment accounts page: unconfigured, saved and differs warning in three languages and both themes', async ({ page }) => {
  let map: object = unconfiguredMap;
  await page.route('**/api/v1/gl/purchase-payment-account-map', route => route.fulfill({ json: map }));
  await page.goto('/gl/purchase-payment-account-map');
  await expect(page.getByTestId('fi-payment-map-unconfigured')).toContainText('採購付款及其核銷暫時不能過帳');
  await capture(page, '6.34-unconfigured-light-zh-Hant');
  map = { ...configuredMap, payableAccount: account('2102', 'Notes payable'), warnings: ['FI.PAYMENT_MAP.PAYABLE_DIFFERS_FROM_PURCHASE_MAP'] };
  await page.reload();
  await expect(page.getByTestId('fi-payment-map-payable-differs')).toContainText('2102');
  await expect(page.getByTestId('fi-payment-map-payable-differs')).toContainText('2101');
  await capture(page, '6.34-normal-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, '6.34-normal-dark-zh-Hant');
  await chooseLanguage(page, 'en');
  await expect(page.locator('h1')).toHaveText('Payment accounts');
  await capture(page, '6.34-normal-dark-en');
  await chooseTheme(page, 'light'); await capture(page, '6.34-normal-light-en');
  await chooseLanguage(page, 'zh-Hans');
  await expect(page.getByTestId('fi-payment-map-payable-differs')).toContainText('采购发票科目设置');
  await capture(page, '6.34-normal-light-zh-Hans');
  await chooseTheme(page, 'dark'); await capture(page, '6.34-normal-dark-zh-Hans');
});
