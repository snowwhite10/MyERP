import type { Page } from '@playwright/test';
import { chooseLanguage, chooseTheme, E2E_AUTHORIZATION, expect, test } from '../support/fixtures';

// WU-FI-009b2 interface 4.4.1.7.20 Client Statement; API responses are mocked (page.route), screenshots for UX review.
const SHOTS = '../qa/BI/screenshots/7.20';
const CUSTOMERS = [{ id: 7, code: 'C007', name: 'Harbor Trading', categoryId: null, isActive: true, version: 1 }];
const line = (seq: number, kind: string, amount: string, balance: string) =>
  `{"lineId":${seq},"businessDate":"2026-11-0${seq}","postingTime":"2026-11-0${seq}T10:00:00","postingSequence":${seq},`
  + `"movementKind":"${kind}","sourceModule":"${kind === 'Allocation' ? 'FI' : 'SD'}","sourceId":${100 + seq},`
  + `"journalId":${500 + seq},"signedAmount":${amount},"runningBalance":${balance}}`;
const body = (manifestId: number, lines: string[], closing: string) =>
  `{"manifestId":${manifestId},"from":"2026-11-01","through":"2026-11-30","baseCurrency":"TWD",`
  + `"capturedAt":"2026-12-10T19:53:00+08:00","expiresAt":"2026-12-10T20:03:00+08:00","opening":1250.5,`
  + `"charges":3000,"credits":-200,"allocations":-1000.25,"closing":${closing},"totalLines":${lines.length},`
  + `"page":1,"pageSize":50,"lines":[${lines.join(',')}]}`;
const READY = body(41, [line(1, 'Charge', '3000', '4250.5'), line(2, 'Credit', '-200', '4050.5'),
  line(3, 'Allocation', '-1000.25', '3050.25')], '3050.25');

async function prepare(page: Page): Promise<void> {
  await page.route('**/api/v1/md/customers**', route => route.fulfill({ json: { items: CUSTOMERS, totalCount: 1, page: 1, pageSize: 10 } }));
  await page.goto('/bi/client-statement');
  await page.getByTestId('bi-stmt-customer-pick').click();
  await page.getByTestId('erp-select-row-7').click(); await page.getByTestId('erp-select-confirm').click();
  await page.getByTestId('bi-stmt-from').fill('2026-11-01');
  await page.getByTestId('bi-stmt-through').fill('2026-11-30');
}

async function both(page: Page, state: string): Promise<void> {
  await page.screenshot({ path: `${SHOTS}-${state}-light-zh-Hant.png`, fullPage: true });
  await chooseTheme(page, 'dark');
  await page.screenshot({ path: `${SHOTS}-${state}-dark-zh-Hant.png`, fullPage: true });
  await chooseTheme(page, 'light');
}

test('BI-STMT-UI-E2E-001 ready statement, same-manifest export and three languages', async ({ page }) => {
  const reads: string[] = [];
  await page.route('**/api/v1/bi/reports/client-statement**', route => {
    const url = new URL(route.request().url());
    reads.push(url.pathname + url.search);
    if (url.pathname.endsWith('/export')) {
      return route.fulfill({ body: '﻿RowType\nOpening\nLine\nLine\nLine\nClosing\n', contentType: 'text/csv',
        headers: { 'X-Export-Row-Count': '3', 'X-Statement-Manifest-Id': '41', 'Access-Control-Expose-Headers': '*' } });
    }
    return route.fulfill({ body: READY, contentType: 'application/json' });
  });
  await prepare(page);
  await expect(page.getByTestId('bi-stmt-table')).toContainText('請選擇客戶與日期');
  await page.getByTestId('bi-stmt-load').click();
  await expect(page.getByTestId('bi-stmt-opening')).toHaveText('1,250.5 TWD');
  await expect(page.getByTestId('bi-stmt-closing')).toHaveText('3,050.25 TWD');
  await expect(page.getByTestId('bi-stmt-captured')).toHaveText('2026-12-10 19:53:00 +08:00');
  await expect(page.getByTestId('bi-stmt-line-3')).toContainText('收款核銷');
  await both(page, 'ready');
  const download = page.waitForEvent('download');
  await page.getByTestId('bi-stmt-export').click();
  expect((await download).suggestedFilename()).toBe('client-statement-41.csv');
  await expect(page.getByTestId('bi-stmt-notice')).toContainText('已匯出 3 筆異動');
  expect(reads).toEqual([
    '/api/v1/bi/reports/client-statement?customerId=7&from=2026-11-01&through=2026-11-30&page=1&pageSize=50',
    '/api/v1/bi/reports/client-statement/export?customerId=7&from=2026-11-01&through=2026-11-30&manifestId=41',
  ]);
  await both(page, 'exported');
  await chooseTheme(page, 'dark');
  await chooseLanguage(page, 'zh-Hans');
  await expect(page.getByTestId('bi-stmt-line-3')).toContainText('收款核销');
  await page.screenshot({ path: `${SHOTS}-ready-dark-zh-Hans.png`, fullPage: true });
  await chooseLanguage(page, 'en');
  await expect(page.getByTestId('bi-stmt-line-3')).toContainText('Collection applied');
  // UX fix: the export result follows the current language instead of keeping the old text.
  await expect(page.getByTestId('bi-stmt-notice')).toContainText('Exported 3 lines');
  await page.screenshot({ path: `${SHOTS}-ready-dark-en.png`, fullPage: true });
});

test('BI-STMT-UI-E2E-002 empty period, validation and expired manifest recapture', async ({ page, pageErrors }) => {
  pageErrors.allow(/status of 409/);
  let status = 200;
  let captures = 0;
  await page.route('**/api/v1/bi/reports/client-statement**', route => {
    captures++;
    return status === 409
      ? route.fulfill({ status: 409, json: { errorCode: 'FI.STATEMENT.MANIFEST_INVALID' } })
      : route.fulfill({ body: body(50 + captures, [], '1250.5'), contentType: 'application/json' });
  });
  await page.goto('/bi/client-statement');
  await page.getByTestId('bi-stmt-load').click();
  await expect(page.getByTestId('bi-stmt-input-error')).toHaveText('請先選擇客戶。');
  await both(page, 'validation');
  expect(captures).toBe(0);
  await prepare(page);
  await page.getByTestId('bi-stmt-load').click();
  await expect(page.getByTestId('bi-stmt-empty')).toContainText('期末餘額等於期初餘額');
  await both(page, 'empty');
  status = 409;
  await page.getByTestId('bi-stmt-export').click();
  await expect(page.getByTestId('bi-stmt-error')).toContainText('已過期');
  await expect(page.getByTestId('bi-stmt-summary')).toHaveCount(0);
  // UX fix: a failed read never shows the initial 'choose a customer' prompt.
  await expect(page.getByTestId('bi-stmt-table')).toContainText('沒有可顯示的對帳單');
  await both(page, 'expired');
  status = 200;
  await page.getByTestId('bi-stmt-recapture').click();
  await expect(page.getByTestId('bi-stmt-total')).toHaveText('0');
  await expect(page.getByTestId('bi-stmt-error')).toHaveCount(0);
});

test('BI-STMT-UI-E2E-003 incomplete source and server error with trace show no statement', async ({ page, pageErrors }) => {
  pageErrors.allow(/status of (422|500)/);
  pageErrors.allowApi5xx(/\/api\/v1\/bi\/reports\/client-statement/, 500);
  let status = 422;
  await page.route('**/api/v1/bi/reports/client-statement**', route => route.fulfill({ status,
    json: status === 500 ? { errorCode: 'COMMON.INTERNAL', traceId: 'bi-stmt-trace-500' } : { errorCode: 'FI.STATEMENT.SOURCE_INCOMPLETE' } }));
  await prepare(page);
  await page.getByTestId('bi-stmt-load').click();
  await expect(page.getByTestId('bi-stmt-error')).toContainText('財務來源資料不完整');
  await both(page, 'incomplete');
  status = 500;
  await page.getByTestId('bi-stmt-load').click();
  await expect(page.getByTestId('bi-stmt-error')).toContainText('bi-stmt-trace-500');
  await expect(page.getByTestId('bi-stmt-table')).toContainText('沒有可顯示的對帳單');
  await expect(page.getByTestId('bi-stmt-summary')).toHaveCount(0);
  await both(page, 'server-error');
});

test.describe('BI-STMT-UI-E2E-004 export permission', () => {
  test.use({ authorization: { ...E2E_AUTHORIZATION, isFullAccess: false, permissions: [
    { code: 'BI.CLIENT_STATEMENT.VIEW', dataScope: 'Company' }, { code: 'AR.STATEMENT.VIEW', dataScope: 'Company' },
    { code: 'MD.CUSTOMER.VIEW', dataScope: 'Company' }] } });
  test('view-only user sees a disabled export with its reason', async ({ page }) => {
    await page.route('**/api/v1/bi/reports/client-statement**', route => route.fulfill({ body: READY, contentType: 'application/json' }));
    await prepare(page);
    await page.getByTestId('bi-stmt-load').click();
    await expect(page.getByTestId('bi-stmt-total')).toHaveText('3');
    await expect(page.getByTestId('bi-stmt-export')).toBeDisabled();
    await expect(page.getByTestId('bi-stmt-export-reason')).toHaveText('匯出需要客戶對帳單匯出權限。');
    await both(page, 'export-denied');
  });
});

test.describe('BI-STMT-UI-E2E-005 denied page', () => {
  test.use({ authorization: { ...E2E_AUTHORIZATION, isFullAccess: false, permissions: [
    { code: 'BI.CLIENT_STATEMENT.VIEW', dataScope: 'Company' }] } });
  test('BI view without FI AR.STATEMENT.VIEW is forbidden and hits no statement API', async ({ page }) => {
    let reads = 0;
    await page.route('**/api/v1/bi/reports/**', route => { reads++; return route.abort(); });
    await page.goto('/bi/client-statement');
    await expect(page).toHaveURL(/\/forbidden/);
    expect(reads).toBe(0);
  });
});
