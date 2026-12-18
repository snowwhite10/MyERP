import type { Page } from '@playwright/test';
import { chooseLanguage, chooseTheme, E2E_AUTHORIZATION, expect, test } from '../support/fixtures';

// WU-FI-009b3 interface 4.4.1.7.21 Supplier Statement; API responses are mocked (page.route), screenshots for UX review.
const SHOTS = '../qa/BI/screenshots/7.21';
const SUPPLIERS = [{ id: 9, code: 'S009', name: 'Kestrel Metals', categoryId: null, isActive: true, version: 1 }];
const line = (seq: number, kind: string, amount: string, balance: string) =>
  `{"lineId":${seq},"businessDate":"2026-11-0${seq}","postingTime":"2026-11-0${seq}T10:00:00","postingSequence":${seq},`
  + `"movementKind":"${kind}","sourceModule":"${kind === 'Allocation' ? 'FI' : 'PUR'}","sourceId":${200 + seq},`
  + `"journalId":${600 + seq},"signedAmount":${amount},"runningBalance":${balance}}`;
const body = (manifestId: number, lines: string[], closing: string) =>
  `{"manifestId":${manifestId},"from":"2026-11-01","through":"2026-11-30","baseCurrency":"TWD",`
  + `"capturedAt":"2026-12-10T20:20:00+08:00","expiresAt":"2026-12-10T20:30:00+08:00","opening":800,`
  + `"charges":4500.75,"allocations":2000,"closing":${closing},"totalLines":${lines.length},`
  + `"page":1,"pageSize":50,"lines":[${lines.join(',')}]}`;
const READY = body(77, [line(1, 'Charge', '4500.75', '5300.75'), line(2, 'Allocation', '-2000', '3300.75')], '3300.75');

async function prepare(page: Page): Promise<void> {
  await page.route('**/api/v1/md/suppliers**', route => route.fulfill({ json: { items: SUPPLIERS, totalCount: 1, page: 1, pageSize: 10 } }));
  await page.goto('/bi/supplier-statement');
  await page.getByTestId('bi-stmt-partner-pick').click();
  await page.getByTestId('erp-select-row-9').click(); await page.getByTestId('erp-select-confirm').click();
  await page.getByTestId('bi-stmt-from').fill('2026-11-01');
  await page.getByTestId('bi-stmt-through').fill('2026-11-30');
}

async function both(page: Page, state: string): Promise<void> {
  await page.screenshot({ path: `${SHOTS}-${state}-light-zh-Hant.png`, fullPage: true });
  await chooseTheme(page, 'dark');
  await page.screenshot({ path: `${SHOTS}-${state}-dark-zh-Hant.png`, fullPage: true });
  await chooseTheme(page, 'light');
}

test('BI-SSTMT-UI-E2E-001 supplier statement, same-manifest export, no credits row and three languages', async ({ page }) => {
  const reads: string[] = [];
  await page.route('**/api/v1/bi/reports/supplier-statement**', route => {
    const url = new URL(route.request().url());
    reads.push(url.pathname + url.search);
    if (url.pathname.endsWith('/export')) {
      return route.fulfill({ body: '﻿RowType\nOpening\nLine\nLine\nClosing\n', contentType: 'text/csv',
        headers: { 'X-Export-Row-Count': '2', 'X-Statement-Manifest-Id': '77', 'Access-Control-Expose-Headers': '*' } });
    }
    return route.fulfill({ body: READY, contentType: 'application/json' });
  });
  await prepare(page);
  await expect(page.getByTestId('layout-menu-bi-supplier-statement')).toBeVisible();
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('供應商對帳單');
  await expect(page.getByTestId('bi-stmt-table')).toContainText('請選擇供應商與日期');
  await page.getByTestId('bi-stmt-load').click();
  await expect(page.getByTestId('bi-stmt-summary-partner')).toHaveText('S009 · Kestrel Metals');
  await expect(page.getByTestId('bi-stmt-charges')).toHaveText('4,500.75 TWD');
  await expect(page.getByTestId('bi-stmt-allocations')).toHaveText('-2,000 TWD');
  await expect(page.getByTestId('bi-stmt-closing')).toHaveText('3,300.75 TWD');
  await expect(page.getByTestId('bi-stmt-credits')).toHaveCount(0);
  await expect(page.getByTestId('bi-stmt-summary')).toContainText('付款核銷');
  await expect(page.getByTestId('bi-stmt-line-1')).toContainText('PUR #201');
  await expect(page.getByTestId('bi-stmt-line-2')).toContainText('付款核銷');
  await both(page, 'ready');
  const download = page.waitForEvent('download');
  await page.getByTestId('bi-stmt-export').click();
  expect((await download).suggestedFilename()).toBe('supplier-statement-77.csv');
  await expect(page.getByTestId('bi-stmt-notice')).toContainText('已匯出 2 筆異動');
  expect(reads).toEqual([
    '/api/v1/bi/reports/supplier-statement?supplierId=9&from=2026-11-01&through=2026-11-30&page=1&pageSize=50',
    '/api/v1/bi/reports/supplier-statement/export?supplierId=9&from=2026-11-01&through=2026-11-30&manifestId=77',
  ]);
  await both(page, 'exported');
  await chooseTheme(page, 'dark');
  await chooseLanguage(page, 'zh-Hans');
  await expect(page.getByTestId('bi-stmt-line-2')).toContainText('付款核销');
  await page.screenshot({ path: `${SHOTS}-ready-dark-zh-Hans.png`, fullPage: true });
  await chooseLanguage(page, 'en');
  await expect(page.getByTestId('bi-stmt-line-1')).toContainText('Payable');
  await expect(page.getByTestId('bi-stmt-line-2')).toContainText('Payment applied');
  await page.screenshot({ path: `${SHOTS}-ready-dark-en.png`, fullPage: true });
});

test('BI-SSTMT-UI-E2E-002 validation, supplier not found and expired manifest recapture', async ({ page, pageErrors }) => {
  pageErrors.allow(/status of (404|409)/);
  let status = 200;
  let captures = 0;
  await page.route('**/api/v1/bi/reports/supplier-statement**', route => {
    captures++;
    if (status === 404) return route.fulfill({ status: 404, json: { errorCode: 'FI.STATEMENT.SUPPLIER_NOT_FOUND' } });
    if (status === 409) return route.fulfill({ status: 409, json: { errorCode: 'FI.STATEMENT.MANIFEST_INVALID' } });
    return route.fulfill({ body: body(80 + captures, [], '800'), contentType: 'application/json' });
  });
  await page.goto('/bi/supplier-statement');
  await page.getByTestId('bi-stmt-load').click();
  await expect(page.getByTestId('bi-stmt-input-error')).toHaveText('請先選擇供應商。');
  await both(page, 'validation');
  expect(captures).toBe(0);
  await prepare(page);
  status = 404;
  await page.getByTestId('bi-stmt-load').click();
  await expect(page.getByTestId('bi-stmt-error')).toContainText('目前公司找不到此供應商');
  await expect(page.getByTestId('bi-stmt-table')).toContainText('沒有可顯示的對帳單');
  await both(page, 'not-found');
  status = 200;
  await page.getByTestId('bi-stmt-load').click();
  await expect(page.getByTestId('bi-stmt-empty')).toContainText('期末餘額等於期初餘額');
  await both(page, 'empty');
  status = 409;
  await page.getByTestId('bi-stmt-export').click();
  await expect(page.getByTestId('bi-stmt-error')).toContainText('已過期');
  await expect(page.getByTestId('bi-stmt-summary')).toHaveCount(0);
  await both(page, 'expired');
  status = 200;
  await page.getByTestId('bi-stmt-recapture').click();
  await expect(page.getByTestId('bi-stmt-total')).toHaveText('0');
  await expect(page.getByTestId('bi-stmt-error')).toHaveCount(0);
});

test.describe('BI-SSTMT-UI-E2E-003 export permission', () => {
  test.use({ authorization: { ...E2E_AUTHORIZATION, isFullAccess: false, permissions: [
    { code: 'BI.SUPPLIER_STATEMENT.VIEW', dataScope: 'Company' }, { code: 'AP.STATEMENT.VIEW', dataScope: 'Company' },
    { code: 'BI.CLIENT_STATEMENT.EXPORT', dataScope: 'Company' }, { code: 'MD.SUPPLIER.VIEW', dataScope: 'Company' }] } });
  test('supplier view-only user sees a disabled export with its reason; no client statement menu', async ({ page }) => {
    await page.route('**/api/v1/bi/reports/supplier-statement**', route => route.fulfill({ body: READY, contentType: 'application/json' }));
    await prepare(page);
    await page.getByTestId('bi-stmt-load').click();
    await expect(page.getByTestId('bi-stmt-total')).toHaveText('2');
    await expect(page.getByTestId('bi-stmt-export')).toBeDisabled();
    await expect(page.getByTestId('bi-stmt-export-reason')).toHaveText('匯出需要供應商對帳單匯出權限。');
    await expect(page.getByTestId('layout-menu-bi-client-statement')).toHaveCount(0);
    await both(page, 'export-denied');
  });
});

test.describe('BI-SSTMT-UI-E2E-004 denied page', () => {
  test.use({ authorization: { ...E2E_AUTHORIZATION, isFullAccess: false, permissions: [
    { code: 'BI.SUPPLIER_STATEMENT.VIEW', dataScope: 'Company' }, { code: 'AR.STATEMENT.VIEW', dataScope: 'Company' }] } });
  test('BI view without FI AP.STATEMENT.VIEW is forbidden and hits no statement API', async ({ page }) => {
    let reads = 0;
    await page.route('**/api/v1/bi/reports/**', route => { reads++; return route.abort(); });
    await page.goto('/bi/supplier-statement');
    await expect(page).toHaveURL(/\/forbidden/);
    expect(reads).toBe(0);
  });
});
