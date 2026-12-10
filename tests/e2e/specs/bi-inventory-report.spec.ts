import type { Page } from '@playwright/test';
import { chooseLanguage, chooseTheme, expect, test } from '../support/fixtures';
import { mockInventoryOptions } from '../support/inventory-selection';

// WU-BI-002c7c interfaces 4.4.1.7.14–7.16 Inventory reports; API responses are mocked (page.route), screenshots for UX review.
const SHOTS = '../qa/BI/screenshots/7.14';
const TOTALS = '{"sourceRowCount":6,"openingRowCount":2,"movementCount":4,"inboundCount":2,"outboundCount":2,"balanceRowCount":3,"negativeClosingCount":1}';
const NONE = '{"sourceRowCount":0,"openingRowCount":0,"movementCount":0,"inboundCount":0,"outboundCount":0,"balanceRowCount":0,"negativeClosingCount":0}';
const balance = (item: number, wh: number, loc: number | null, o: string, i: string, out: string, c: string, neg = false) =>
  `{"itemId":${item},"warehouseId":${wh},"locationId":${loc ?? 'null'},"openingQuantity":${o},"inboundQuantity":${i},`
  + `"outboundQuantity":${out},"closingQuantity":${c},"negativeClosing":${neg}}`;
const BALANCE = [balance(5, 2, 9, '120', '50', '30.5', '139.5'), balance(5, 4, null, '0', '30.5', '0', '30.5'),
  balance(8, 2, 9, '0', '0', '2', '-2', true)];
const move = (id: number, type: string, dir: string, item: number, wh: number, loc: number | null, qty: string, date: string) =>
  `{"movementId":${id},"sourceType":"${type}","sourceId":${id * 100},"sourceLineNo":1,"direction":"${dir}","itemId":${item},`
  + `"warehouseId":${wh},"locationId":${loc ?? 'null'},"quantity":${qty},"businessDate":"${date}","postedAt":"${date}T10:20:30"}`;
const DETAIL = [move(1, 'PURCHASE_INBOUND', 'In', 5, 2, 9, '50', '2026-11-03'), move(2, 'TRANSFER', 'Out', 5, 2, 9, '30.5', '2026-11-05'),
  move(3, 'TRANSFER', 'In', 5, 4, null, '30.5', '2026-11-05'), move(4, 'SALES_OUTBOUND', 'Out', 8, 2, 9, '2', '2026-11-09')];
const SUMMARY = ['{"itemId":5,"warehouseId":2,"locationId":9,"direction":"In","movementCount":1,"quantity":50}',
  '{"itemId":5,"warehouseId":2,"locationId":9,"direction":"Out","movementCount":1,"quantity":30.5}'];
const body = (items: string[], totals = TOTALS) => '{"from":"2026-11-01","through":"2026-11-30","queriedAt":"2026-12-11T06:00:00+08:00",'
  + `"expiresAt":"2026-12-11T06:10:00+08:00","totalCount":${items.length},"page":1,"pageSize":50,"totals":${totals},`
  + `"items":[${items.join(',')}],"nextToken":null,"sourceSetToken":"SET-1"}`;

async function both(page: Page, state: string): Promise<void> {
  await page.screenshot({ path: `${SHOTS}-${state}-light-zh-Hant.png`, fullPage: true, animations: 'disabled' });
  await chooseTheme(page, 'dark');
  await page.screenshot({ path: `${SHOTS}-${state}-dark-zh-Hant.png`, fullPage: true, animations: 'disabled' });
  await chooseTheme(page, 'light');
}

async function dates(page: Page): Promise<void> {
  await page.goto('/bi/inventory-report');
  await page.getByTestId('bi-inv-from').fill('2026-11-01');
  await page.getByTestId('bi-inv-through').fill('2026-11-30');
}

async function names(page: Page): Promise<void> {
  await mockInventoryOptions(page, { items: [{ id: 5, code: 'M005', name: '不鏽鋼螺絲 M6' }],
    warehouses: [{ id: 2, code: 'W02', name: '總倉' }, { id: 4, code: 'W04', name: '門市倉' }],
    locations: [{ id: 9, code: 'A-01', name: 'A 區一號架' }] });
}

test('BI-INV-UI-E2E-001 balance, cross-view switch on the same set, frozen export and three languages', async ({ page }) => {
  await names(page);
  const reads: string[] = [];
  await page.route('**/api/v1/bi/reports/inventory-**', route => {
    const url = new URL(route.request().url());
    reads.push(url.pathname.replace('/api/v1/bi/reports/', '') + url.search);
    if (url.pathname.endsWith('/export')) {
      return route.fulfill({ body: '﻿h\na\nb\n', contentType: 'text/csv',
        headers: { 'X-Export-Row-Count': '2', 'Access-Control-Expose-Headers': '*' } });
    }
    const items = url.pathname.endsWith('inventory-flow-detail') ? DETAIL : url.pathname.endsWith('inventory-flow-summary') ? SUMMARY : BALANCE;
    return route.fulfill({ body: body(items), contentType: 'application/json' });
  });
  await page.goto('/bi/inventory-report');
  await expect(page.getByTestId('layout-menu-bi-inventory-report')).toBeVisible();
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('庫存報表');
  await expect(page.getByTestId('bi-inv-table')).toContainText('請輸入日期範圍');
  await expect(page.getByTestId('bi-inv-location-hint')).toHaveText('請先選擇倉庫。');
  await both(page, 'prompt');
  await dates(page);
  await page.getByTestId('bi-inv-load').click();
  await expect(page.getByTestId('bi-inv-sources')).toHaveText('期初結存 2 筆，異動 4 筆（入庫 2、出庫 2）');
  await expect(page.getByTestId('bi-inv-keys')).toHaveText('共 3 組，其中 1 組期末為負數');
  await expect(page.getByTestId('bi-inv-row-5-2-9')).toContainText('M005 · 不鏽鋼螺絲 M6');
  await expect(page.getByTestId('bi-inv-row-5-2-9')).toContainText('A-01 · A 區一號架');
  await expect(page.getByTestId('bi-inv-row-5-2-9')).toContainText('139.5');
  await expect(page.getByTestId('bi-inv-row-8-2-9')).toContainText('#8');
  await expect(page.getByTestId('bi-inv-row-8-2-9')).toContainText('負數');
  await both(page, 'balance');
  await page.getByTestId('bi-inv-view-inventory-flow-detail').click();
  await expect(page.getByTestId('bi-inv-row-2')).toContainText('庫存調撥');
  await expect(page.getByTestId('bi-inv-row-3')).toContainText('W04 · 門市倉');
  await expect(page.getByTestId('bi-inv-total')).toHaveText('4');
  await both(page, 'detail');
  await page.getByTestId('bi-inv-view-inventory-flow-summary').click();
  await expect(page.getByTestId('bi-inv-row-5-2-9-Out')).toContainText('30.5');
  const download = page.waitForEvent('download');
  await page.getByTestId('bi-inv-export').click();
  expect((await download).suggestedFilename()).toBe('inventory-flow-summary-20261101-20261130.csv');
  await expect(page.getByTestId('bi-inv-notice')).toContainText('已匯出 2 列');
  await both(page, 'summary-exported');
  expect(reads).toEqual([
    'inventory-balance?from=2026-11-01&through=2026-11-30&pageSize=50&page=1',
    'inventory-flow-detail?from=2026-11-01&through=2026-11-30&pageSize=50&page=1&sourceSetToken=SET-1',
    'inventory-flow-summary?from=2026-11-01&through=2026-11-30&pageSize=50&page=1&sourceSetToken=SET-1',
    'inventory-flow-summary/export?from=2026-11-01&through=2026-11-30&pageSize=50&page=1&sourceSetToken=SET-1',
  ]);
  await chooseTheme(page, 'dark');
  await chooseLanguage(page, 'zh-Hans');
  await expect(page.getByTestId('bi-inv-view-inventory-balance')).toHaveText('库存结存');
  await page.screenshot({ path: `${SHOTS}-summary-dark-zh-Hans.png`, fullPage: true, animations: 'disabled' });
  await chooseLanguage(page, 'en');
  await page.getByTestId('bi-inv-view-inventory-flow-detail').click();
  await expect(page.getByTestId('bi-inv-row-4')).toContainText('Sales outbound');
  await page.screenshot({ path: `${SHOTS}-detail-dark-en.png`, fullPage: true, animations: 'disabled' });
});

test('BI-INV-UI-E2E-002 validation, location needs a warehouse, empty set, expired set and rerun', async ({ page, pageErrors }) => {
  pageErrors.allow(/status of 409/);
  await names(page);
  let status = 200;
  let empty = false;
  await page.route('**/api/v1/bi/reports/inventory-**', route => status === 409
    ? route.fulfill({ status: 409, json: { errorCode: 'INV.REPORT.MANIFEST_EXPIRED' } })
    : route.fulfill({ body: empty ? body([], NONE) : body(BALANCE), contentType: 'application/json' }));
  await page.goto('/bi/inventory-report');
  await expect(page.getByTestId('bi-inv-location-pick')).toBeDisabled();
  await page.getByTestId('bi-inv-load').click();
  await expect(page.getByTestId('bi-inv-input-error')).toHaveText('請輸入 1 至 366 天的有效日期範圍。');
  await both(page, 'invalid');
  await dates(page);
  await page.getByTestId('bi-inv-warehouse-pick').click();
  await page.getByTestId('erp-select-row-2').click();
  await page.getByTestId('erp-select-confirm').click();
  await expect(page.getByTestId('bi-inv-warehouse')).toHaveText('W02 · 總倉');
  await expect(page.getByTestId('bi-inv-location-pick')).toBeEnabled();
  empty = true;
  await page.getByTestId('bi-inv-load').click();
  await expect(page.getByTestId('bi-inv-empty')).toHaveText('沒有符合條件的庫存結存或已過帳異動。');
  await expect(page.getByTestId('bi-inv-export')).toBeDisabled();
  await both(page, 'empty');
  empty = false; status = 409;
  await page.getByTestId('bi-inv-view-inventory-flow-detail').click();
  await expect(page.getByTestId('bi-inv-error')).toContainText('已過期');
  await expect(page.getByTestId('bi-inv-summary')).toHaveCount(0);
  await both(page, 'expired');
  status = 200;
  await page.getByTestId('bi-inv-rerun').click();
  await expect(page.getByTestId('bi-inv-summary')).toBeVisible();
  await expect(page.getByTestId('bi-inv-error')).toHaveCount(0);
});
