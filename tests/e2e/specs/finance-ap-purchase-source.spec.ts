import { mkdir } from 'node:fs/promises';
import { chooseLanguage, chooseTheme, expect, test } from '../support/fixtures';
import type { Page } from '@playwright/test';

// WU-FI-003c2: interface 6.33 purchase payable source trace against a mocked WU-FI-003c1 API.
const API = '**/api/v1/ap/purchase-sources**';
const PAGE = '/ap/purchase-sources';
const open = { id: 12, supplierId: 4, sourceType: 'PurchaseInvoice', sourceId: 9, sourceVersion: 3,
  businessDate: '2026-11-26', currency: 'USD', baseCurrency: 'TWD', grossAmount: 105, baseGrossAmount: 3360,
  glJournalId: 28, payableId: 7, openAmount: 105, openBaseAmount: 3360 };
const paid = { ...open, id: 14, sourceId: 11, currency: 'TWD', grossAmount: 840, baseGrossAmount: 840,
  glJournalId: 30, payableId: 8, openAmount: 0, openBaseAmount: 0 };
const saved = [open, paid];
const detail = (source: typeof open) => ({ source, netAmount: source.id === 12 ? 100 : 800,
  taxAmount: source.id === 12 ? 5 : 40, baseNetAmount: source.id === 12 ? 3200 : 800,
  baseTaxAmount: source.id === 12 ? 160 : 40, exchangeRate: source.id === 12 ? 32 : 1,
  payable: { id: source.payableId, postingDate: source.businessDate, originalAmount: source.grossAmount,
    openAmount: source.openAmount, originalBaseAmount: source.baseGrossAmount, openBaseAmount: source.openBaseAmount } });

async function capture(page: Page, name: string) {
  const path = '../../tests/qa/FI/screenshots';
  await mkdir(path, { recursive: true });
  await page.screenshot({ path: `${path}/6.33-${name}.png`, fullPage: true, animations: 'disabled' });
}

test('FI-PSRC-UI-001/003/006 posted foreign-currency and fully paid sources match the saved API, in three languages and both themes', async ({ page }) => {
  const reads: string[] = [];
  await page.route(API, route => {
    const url = new URL(route.request().url()); reads.push(url.pathname + url.search);
    if (url.pathname.endsWith('/by-key/PurchaseInvoice/11')) return route.fulfill({ json: detail(paid) });
    const id = Number(url.pathname.split('/').pop());
    if (id === 12 || id === 14) return route.fulfill({ json: detail(saved.find(s => s.id === id)!) });
    const items = url.searchParams.get('openOnly') === 'true' ? [open] : saved;
    return route.fulfill({ json: { items, totalCount: items.length, page: 1, pageSize: 20 } });
  });
  await page.goto(PAGE);
  await expect(page.getByTestId('fi-psource-row-12')).toContainText('3,360');
  await expect(page.getByTestId('fi-psource-row-14')).toContainText('#30');
  await page.getByTestId('fi-psource-open-only').check(); await page.getByTestId('fi-psource-search').click();
  await expect(page.getByTestId('fi-psource-row-14')).toHaveCount(0);
  expect(reads.some(r => r.includes('openOnly=true'))).toBe(true);
  await page.getByTestId('fi-psource-view-12').click();
  const panel = page.getByTestId('fi-psource-detail');
  await expect(panel).toContainText('採購發票 #9');
  await expect(page.getByTestId('fi-psource-state')).toHaveText('未付清');
  await expect(page.getByTestId('fi-psource-gross')).toContainText('105 USD');
  await expect(page.getByTestId('fi-psource-open-base')).toContainText('3,360 TWD');
  await capture(page, 'normal-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, 'normal-dark-zh-Hant');
  await chooseLanguage(page, 'en'); await expect(page.getByRole('heading', { name: 'Purchase payable sources' })).toBeVisible();
  await capture(page, 'normal-dark-en');
  await chooseTheme(page, 'light'); await capture(page, 'normal-light-en');
  await chooseLanguage(page, 'zh-Hans'); await expect(page.getByRole('heading', { name: '采购应付来源' })).toBeVisible();
  await capture(page, 'normal-light-zh-Hans');
  await chooseTheme(page, 'dark'); await capture(page, 'normal-dark-zh-Hans');
  await chooseLanguage(page, 'zh-Hant'); await chooseTheme(page, 'light');
  await page.getByTestId('fi-psource-lookup-id').fill('11'); await page.getByTestId('fi-psource-lookup-button').click();
  await expect(page.getByTestId('fi-psource-state')).toHaveText('已付清');
  await expect(page.getByTestId('fi-psource-journal')).toHaveText('#30');
  expect(reads).toContain('/api/v1/ap/purchase-sources/by-key/PurchaseInvoice/11');
  await capture(page, 'paid-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, 'paid-dark-zh-Hant');
});

test('FI-PSRC-UI-002/007 empty, invalid, missing, inconsistent, server and network states give a reason and retry', async ({ page, pageErrors }) => {
  pageErrors.allowApi5xx(/\/api\/v1\/ap\/purchase-sources/, 500);
  pageErrors.allow(/Failed to load resource: the server responded with a status of (404|500)/);
  pageErrors.allow(/Failed to load resource: net::ERR_FAILED/);
  let mode: 'empty' | 'missingPayable' | 'server' | 'offline' = 'empty';
  await page.route(API, route => {
    const path = new URL(route.request().url()).pathname;
    if (path.includes('/by-key/')) return route.fulfill({ status: 404, json: { errorCode: 'FI.PURCHASE_SOURCE.NOT_FOUND' } });
    if (path.endsWith('/12')) return route.fulfill({ status: 500,
      json: { errorCode: 'FI.PURCHASE_SOURCE.INCONSISTENT_STATE', traceId: 'fi-trace-ap' } });
    if (mode === 'server') return route.fulfill({ status: 500, json: { traceId: 'fi-trace-500' } });
    if (mode === 'offline') return route.abort('failed');
    const items = mode === 'missingPayable' ? [{ ...open, payableId: null, openAmount: null, openBaseAmount: null }] : [];
    return route.fulfill({ json: { items, totalCount: items.length, page: 1, pageSize: 20 } });
  });
  await page.goto(PAGE);
  await expect(page.getByTestId('fi-psource-table')).toContainText('尚無已過帳的採購應付來源'); await capture(page, 'empty-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, 'empty-dark-zh-Hant'); await chooseTheme(page, 'light');
  await page.getByTestId('fi-psource-supplier').fill('4'); await page.getByTestId('fi-psource-search').click();
  await expect(page.getByTestId('fi-psource-table')).toContainText('沒有符合條件'); await capture(page, 'no-results-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, 'no-results-dark-zh-Hant'); await chooseTheme(page, 'light');
  await page.getByTestId('fi-psource-supplier').fill('0'); await page.getByTestId('fi-psource-search').click();
  await expect(page.getByTestId('fi-psource-validation')).toContainText('正整數供應商'); await capture(page, 'invalid-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, 'invalid-dark-zh-Hant'); await chooseTheme(page, 'light');
  await page.getByTestId('fi-psource-lookup-id').fill('999'); await page.getByTestId('fi-psource-lookup-button').click();
  await expect(page.getByTestId('fi-psource-error')).toContainText('尚未過帳'); await capture(page, 'missing-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, 'missing-dark-zh-Hant'); await chooseTheme(page, 'light');
  mode = 'missingPayable'; await page.getByTestId('fi-psource-reset').click();
  await expect(page.getByTestId('fi-psource-row-12')).toContainText('缺少應付');
  await page.getByTestId('fi-psource-view-12').click();
  await expect(page.getByTestId('fi-psource-error')).toContainText('缺少應付記錄');
  await expect(page.getByTestId('fi-psource-error')).toContainText('fi-trace-ap'); await capture(page, 'inconsistent-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, 'inconsistent-dark-zh-Hant'); await chooseTheme(page, 'light');
  mode = 'server'; await page.getByTestId('fi-psource-reset').click();
  await expect(page.getByTestId('fi-psource-error')).toContainText('fi-trace-500');
  await expect(page.getByTestId('fi-psource-table')).toContainText('讀取失敗'); await capture(page, 'server-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, 'server-dark-zh-Hant');
  mode = 'offline'; await page.getByTestId('fi-psource-retry').click();
  await expect(page.getByTestId('fi-psource-error')).toContainText('無法連線'); await capture(page, 'offline-dark-zh-Hant');
  await chooseTheme(page, 'light'); await capture(page, 'offline-light-zh-Hant');
});

test.describe('FI-PSRC-UI-005 permission guard', () => {
  test.use({ authorization: { companies: [{ id: 1, code: 'TW01', name: 'Taipei', isDefault: true }],
    companyId: 1, isFullAccess: false, permissions: [{ code: 'AP.OTHER_PAYMENT.VIEW', dataScope: 'Company' }] } });
  test('hides the Finance link and refuses a direct route before reading FI data', async ({ page }) => {
    let reads = 0;
    await page.route(API, route => { reads++; return route.abort(); });
    await page.route('**/api/v1/ap/other-payments**', route =>
      route.fulfill({ json: { items: [], totalCount: 0, page: 1, pageSize: 20 } }));
    await page.goto(PAGE);
    await expect(page).toHaveURL(/\/forbidden/);
    await page.getByTestId('layout-menu-fi').click();
    await expect(page.getByTestId('layout-menu-fi-other-payments')).toBeVisible();
    await expect(page.getByTestId('layout-menu-fi-purchase-sources')).toHaveCount(0);
    await capture(page, 'forbidden-light-zh-Hant');
    await chooseTheme(page, 'dark'); await capture(page, 'forbidden-dark-zh-Hant');
    expect(reads).toBe(0);
  });
});

test('FI-PSRC-UI-007 timeout names the problem and keeps a retry action in both themes', async ({ page }) => {
  test.setTimeout(45_000);
  await page.route(API, async route => {
    await new Promise(resolve => setTimeout(resolve, 16_000));
    try { await route.fulfill({ json: { items: [], totalCount: 0, page: 1, pageSize: 20 } }); } catch { /* client aborted on timeout */ }
  });
  await page.goto(PAGE);
  await expect(page.getByTestId('fi-psource-error')).toContainText('讀取逾時', { timeout: 25_000 });
  await expect(page.getByTestId('fi-psource-retry')).toBeVisible();
  await expect(page.getByTestId('fi-psource-table')).toContainText('讀取失敗');
  await capture(page, 'timeout-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, 'timeout-dark-zh-Hant');
});
