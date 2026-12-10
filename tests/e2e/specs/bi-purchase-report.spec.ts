import type { Page } from '@playwright/test';
import { chooseLanguage, chooseTheme, expect, test } from '../support/fixtures';

// WU-BI-002c7a interfaces 4.4.1.7.2–7.4 Purchase reports; API responses are mocked (page.route), screenshots for UX review.
const SHOTS = '../qa/BI/screenshots/7.2';
const TOTALS = '{"orderLineCount":2,"receiptLineCount":1,"returnLineCount":1,"currencies":['
  + '{"currency":"TWD","orderedNet":12000.5,"orderedTax":600.03,"orderedGross":12600.53},'
  + '{"currency":"USD","orderedNet":300,"orderedTax":0,"orderedGross":300}]}';
const row = (type: string, id: number, no: string | null, date: string, status: string, qty: string, money: string | null, cur = 'TWD') =>
  `{"sourceType":"${type}","documentId":${id},"documentNo":${no ? `"${no}"` : 'null'},"businessDate":"${date}","status":"${status}",`
  + `"lineId":${id * 10},"lineNo":1,"orderId":1,"orderLineId":10,"receiptLineId":null,"supplierId":9,"supplierCode":"S009",`
  + `"supplierName":"Kestrel Metals","currency":"${cur}","materialId":5,"materialCode":"M005","materialName":"Hex bolt M8",`
  + `"quantity":${qty},"unitPrice":120.005,"originalNet":${money ?? 'null'},"originalTax":${money ? '600.03' : 'null'},`
  + `"originalGross":${money ? '12600.53' : 'null'}}`;
const DETAIL = [row('Order', 1, 'PO-2611-001', '2026-11-02', 'Approved', '100', '12000.5'),
  row('Order', 2, 'PO-2611-002', '2026-11-04', 'Approved', '3', '300', 'USD'),
  row('Receipt', 3, 'GR-2611-001', '2026-11-05', 'Posted', '60', null),
  row('Return', 4, 'RT-2611-001', '2026-11-08', 'Posted', '5', null)];
const SUPPLIERS = ['{"supplierId":9,"supplierCode":"S009","supplierName":"Kestrel Metals","currency":"TWD","orderLineCount":1,'
  + '"receiptLineCount":1,"returnLineCount":1,"orderedNet":12000.5,"orderedTax":600.03,"orderedGross":12600.53}',
'{"supplierId":9,"supplierCode":"S009","supplierName":"Kestrel Metals","currency":"USD","orderLineCount":1,'
  + '"receiptLineCount":0,"returnLineCount":0,"orderedNet":300,"orderedTax":0,"orderedGross":300}'];
const body = (items: string[], totals = TOTALS) => `{"from":"2026-11-01","through":"2026-11-30","generatedAt":"2026-12-11T02:10:00",`
  + `"totalCount":${items.length},"page":1,"pageSize":50,"totals":${totals},"items":[${items.join(',')}],`
  + '"nextToken":null,"sourceSetToken":"SET-1"}';

async function both(page: Page, state: string): Promise<void> {
  await page.screenshot({ path: `${SHOTS}-${state}-light-zh-Hant.png`, fullPage: true, animations: 'disabled' });
  await chooseTheme(page, 'dark');
  await page.screenshot({ path: `${SHOTS}-${state}-dark-zh-Hant.png`, fullPage: true, animations: 'disabled' });
  await chooseTheme(page, 'light');
}

async function dates(page: Page): Promise<void> {
  await page.goto('/bi/purchase-report');
  await page.getByTestId('bi-pur-from').fill('2026-11-01');
  await page.getByTestId('bi-pur-through').fill('2026-11-30');
}

test('BI-PUR-UI-E2E-001 detail, cross-view switch on the same set, frozen export and three languages', async ({ page }) => {
  const reads: string[] = [];
  await page.route('**/api/v1/bi/reports/purchase-**', route => {
    const url = new URL(route.request().url());
    reads.push(url.pathname.replace('/api/v1/bi/reports/', '') + url.search);
    if (url.pathname.endsWith('/export')) {
      return route.fulfill({ body: '﻿h\na\nb\nc\nd\nTotal,TWD\nTotal,USD\n', contentType: 'text/csv',
        headers: { 'X-Export-Row-Count': '4', 'Access-Control-Expose-Headers': '*' } });
    }
    return route.fulfill({ body: url.pathname.endsWith('purchase-by-supplier') ? body(SUPPLIERS) : body(DETAIL), contentType: 'application/json' });
  });
  await page.goto('/bi/purchase-report');
  await expect(page.getByTestId('layout-menu-bi-purchase-report')).toBeVisible();
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('採購報表');
  await expect(page.getByTestId('bi-pur-table')).toContainText('請輸入日期範圍');
  await both(page, 'prompt');
  await dates(page);
  await page.getByTestId('bi-pur-load').click();
  await expect(page.getByTestId('bi-pur-sources')).toHaveText('訂單行 2、收貨行 1、退貨行 1');
  await expect(page.getByTestId('bi-pur-currency-TWD')).toContainText('12,000.5');
  await expect(page.getByTestId('bi-pur-currency-USD')).toContainText('300');
  await expect(page.getByTestId('bi-pur-row-Receipt-30')).toContainText('收貨');
  await expect(page.getByTestId('bi-pur-row-Receipt-30')).toContainText('—');
  await expect(page.getByTestId('bi-pur-row-Return-40')).toContainText('已過帳');
  await both(page, 'detail');
  await page.getByTestId('bi-pur-view-purchase-by-supplier').click();
  await expect(page.getByTestId('bi-pur-row-9-USD')).toContainText('S009 · Kestrel Metals');
  await expect(page.getByTestId('bi-pur-total')).toHaveText('2');
  const download = page.waitForEvent('download');
  await page.getByTestId('bi-pur-export').click();
  expect((await download).suggestedFilename()).toBe('purchase-by-supplier-20261101-20261130.csv');
  await expect(page.getByTestId('bi-pur-notice')).toContainText('已匯出 4 列，另附 2 個幣別的合計列');
  await both(page, 'by-supplier-exported');
  expect(reads).toEqual([
    'purchase-detail?from=2026-11-01&through=2026-11-30&pageSize=50&page=1',
    'purchase-by-supplier?from=2026-11-01&through=2026-11-30&pageSize=50&page=1&sourceSetToken=SET-1',
    'purchase-by-supplier/export?from=2026-11-01&through=2026-11-30&pageSize=50&page=1&sourceSetToken=SET-1',
  ]);
  await chooseTheme(page, 'dark');
  await chooseLanguage(page, 'zh-Hans');
  await expect(page.getByTestId('bi-pur-view-purchase-by-product')).toHaveText('按物料汇总');
  await page.screenshot({ path: `${SHOTS}-by-supplier-dark-zh-Hans.png`, fullPage: true, animations: 'disabled' });
  await chooseLanguage(page, 'en');
  await page.getByTestId('bi-pur-view-purchase-detail').click();
  await expect(page.getByTestId('bi-pur-row-Return-40')).toContainText('Return');
  await page.screenshot({ path: `${SHOTS}-detail-dark-en.png`, fullPage: true, animations: 'disabled' });
});

test('BI-PUR-UI-E2E-002 validation, empty set, expired set and rerun', async ({ page, pageErrors }) => {
  pageErrors.allow(/status of 409/);
  let status = 200;
  let empty = false;
  await page.route('**/api/v1/bi/reports/purchase-**', route => status === 409
    ? route.fulfill({ status: 409, json: { errorCode: 'PUR.REPORT.MANIFEST_EXPIRED' } })
    : route.fulfill({ body: empty ? body([], '{"orderLineCount":0,"receiptLineCount":0,"returnLineCount":0,"currencies":[]}') : body(DETAIL),
      contentType: 'application/json' }));
  await page.goto('/bi/purchase-report');
  await page.getByTestId('bi-pur-load').click();
  await expect(page.getByTestId('bi-pur-input-error')).toHaveText('請輸入 1 至 366 天的有效日期範圍。');
  await both(page, 'invalid');
  await dates(page);
  empty = true;
  await page.getByTestId('bi-pur-load').click();
  await expect(page.getByTestId('bi-pur-empty')).toBeVisible();
  await expect(page.getByTestId('bi-pur-currency-none')).toBeVisible();
  await expect(page.getByTestId('bi-pur-export')).toBeDisabled();
  await both(page, 'empty');
  empty = false; status = 409;
  await page.getByTestId('bi-pur-view-purchase-by-supplier').click();
  await page.getByTestId('bi-pur-view-purchase-detail').click();
  await expect(page.getByTestId('bi-pur-error')).toContainText('已過期');
  await expect(page.getByTestId('bi-pur-summary')).toHaveCount(0);
  await both(page, 'expired');
  status = 200;
  await page.getByTestId('bi-pur-rerun').click();
  await expect(page.getByTestId('bi-pur-row-Order-10')).toBeVisible();
  await expect(page.getByTestId('bi-pur-error')).toHaveCount(0);
});
