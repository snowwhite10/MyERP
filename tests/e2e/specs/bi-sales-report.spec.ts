import type { Page } from '@playwright/test';
import { chooseLanguage, chooseTheme, expect, test } from '../support/fixtures';

// WU-BI-002c7b interfaces 4.4.1.7.6–7.8 Sales reports; API responses are mocked (page.route), screenshots for UX review.
const SHOTS = '../qa/BI/screenshots/7.6';
const TOTALS = '{"orderLineCount":2,"deliveryLineCount":1,"returnLineCount":1,"invoiceLineCount":1,"currencies":['
  + '{"currency":"TWD","orderedNet":12000.5,"orderedTax":600.03,"orderedGross":12600.53,"returnedNet":600,"returnedTax":30,'
  + '"returnedGross":630,"invoicedNet":6000,"invoicedTax":300,"invoicedGross":6300},'
  + '{"currency":"USD","orderedNet":300,"orderedTax":0,"orderedGross":300,"returnedNet":0,"returnedTax":0,"returnedGross":0,'
  + '"invoicedNet":0,"invoicedTax":0,"invoicedGross":0}]}';
const row = (type: string, id: number, no: string | null, date: string, qty: string, money: string | null, cur = 'TWD') =>
  `{"sourceType":"${type}","documentId":${id},"documentNo":${no ? `"${no}"` : 'null'},"businessDate":"${date}",`
  + `"lineId":${id * 10},"lineNo":1,"orderId":1,"orderLineId":10,"deliveryLineId":null,"customerId":7,"customerCode":"C007",`
  + `"customerName":"Harbor Foods","currency":"${cur}","itemId":5,"itemCode":"P005","itemName":"Olive oil 1L",`
  + `"quantity":${qty},"originalNet":${money ?? 'null'},"originalTax":${money ? '600.03' : 'null'},`
  + `"originalGross":${money ? '12600.53' : 'null'}}`;
const DETAIL = [row('Order', 1, 'SO-2611-001', '2026-11-02', '100', '12000.5'),
  row('Order', 2, 'SO-2611-002', '2026-11-04', '3', '300', 'USD'),
  row('Delivery', 3, 'DN-2611-001', '2026-11-05', '60', null),
  row('Return', 4, 'SR-2611-001', '2026-11-08', '5', '600'),
  row('Invoice', 5, 'IV-2611-001', '2026-11-09', '50', '6000')];
const amounts = (o: string, r: string, i: string) => `"orderedNet":${o},"orderedTax":0,"orderedGross":${o},"returnedNet":${r},`
  + `"returnedTax":0,"returnedGross":${r},"invoicedNet":${i},"invoicedTax":0,"invoicedGross":${i}`;
const CLIENTS = [`{"customerId":7,"customerCode":"C007","customerName":"Harbor Foods","currency":"TWD","orderLineCount":1,`
  + `"deliveryLineCount":1,"returnLineCount":1,"invoiceLineCount":1,${amounts('12000.5', '600', '6000')}}`,
`{"customerId":7,"customerCode":"C007","customerName":"Harbor Foods","currency":"USD","orderLineCount":1,`
  + `"deliveryLineCount":0,"returnLineCount":0,"invoiceLineCount":0,${amounts('300', '0', '0')}}`];
const body = (items: string[], totals = TOTALS) => `{"from":"2026-11-01","through":"2026-11-30","generatedAt":"2026-12-11T05:40:00",`
  + `"totalCount":${items.length},"page":1,"pageSize":50,"totals":${totals},"items":[${items.join(',')}],`
  + '"nextToken":null,"sourceSetToken":"SET-1"}';

async function both(page: Page, state: string): Promise<void> {
  await page.screenshot({ path: `${SHOTS}-${state}-light-zh-Hant.png`, fullPage: true, animations: 'disabled' });
  await chooseTheme(page, 'dark');
  await page.screenshot({ path: `${SHOTS}-${state}-dark-zh-Hant.png`, fullPage: true, animations: 'disabled' });
  await chooseTheme(page, 'light');
}

async function dates(page: Page): Promise<void> {
  await page.goto('/bi/sales-report');
  await page.getByTestId('bi-sal-from').fill('2026-11-01');
  await page.getByTestId('bi-sal-through').fill('2026-11-30');
}

test('BI-SD-UI-E2E-001 detail, cross-view switch on the same set, frozen export and three languages', async ({ page }) => {
  const reads: string[] = [];
  await page.route('**/api/v1/bi/reports/sales-**', route => {
    const url = new URL(route.request().url());
    reads.push(url.pathname.replace('/api/v1/bi/reports/', '') + url.search);
    if (url.pathname.endsWith('/export')) {
      return route.fulfill({ body: '﻿h\na\nb\nTotal,TWD\nTotal,USD\n', contentType: 'text/csv',
        headers: { 'X-Export-Row-Count': '2', 'Access-Control-Expose-Headers': '*' } });
    }
    return route.fulfill({ body: url.pathname.endsWith('sales-by-client') ? body(CLIENTS) : body(DETAIL), contentType: 'application/json' });
  });
  await page.goto('/bi/sales-report');
  await expect(page.getByTestId('layout-menu-bi-sales-report')).toBeVisible();
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('銷售報表');
  await expect(page.getByTestId('bi-sal-table')).toContainText('請輸入日期範圍');
  await both(page, 'prompt');
  await dates(page);
  await page.getByTestId('bi-sal-load').click();
  await expect(page.getByTestId('bi-sal-sources')).toHaveText('訂單行 2、出庫行 1、退貨行 1、發票行 1');
  await expect(page.getByTestId('bi-sal-currency-TWD')).toContainText('12,000.5');
  await expect(page.getByTestId('bi-sal-currency-TWD')).toContainText('6,300');
  await expect(page.getByTestId('bi-sal-currency-USD')).toContainText('300');
  await expect(page.getByTestId('bi-sal-row-Delivery-30')).toContainText('銷售出庫');
  await expect(page.getByTestId('bi-sal-row-Delivery-30')).toContainText('—');
  await expect(page.getByTestId('bi-sal-row-Invoice-50')).toContainText('銷售發票');
  await both(page, 'detail');
  await page.getByTestId('bi-sal-view-sales-by-client').click();
  await expect(page.getByTestId('bi-sal-row-7-USD')).toContainText('C007 · Harbor Foods');
  await expect(page.getByTestId('bi-sal-total')).toHaveText('2');
  const download = page.waitForEvent('download');
  await page.getByTestId('bi-sal-export').click();
  expect((await download).suggestedFilename()).toBe('sales-by-client-20261101-20261130.csv');
  await expect(page.getByTestId('bi-sal-notice')).toContainText('已匯出 2 列，另附 2 個幣別共 2 列合計');
  await both(page, 'by-client-exported');
  expect(reads).toEqual([
    'sales-detail?from=2026-11-01&through=2026-11-30&pageSize=50&page=1',
    'sales-by-client?from=2026-11-01&through=2026-11-30&pageSize=50&page=1&sourceSetToken=SET-1',
    'sales-by-client/export?from=2026-11-01&through=2026-11-30&pageSize=50&page=1&sourceSetToken=SET-1',
  ]);
  await chooseTheme(page, 'dark');
  await chooseLanguage(page, 'zh-Hans');
  await expect(page.getByTestId('bi-sal-view-sales-by-product')).toHaveText('按商品汇总');
  await page.screenshot({ path: `${SHOTS}-by-client-dark-zh-Hans.png`, fullPage: true, animations: 'disabled' });
  await chooseLanguage(page, 'en');
  await page.getByTestId('bi-sal-view-sales-detail').click();
  await expect(page.getByTestId('bi-sal-row-Return-40')).toContainText('Sales return');
  await page.screenshot({ path: `${SHOTS}-detail-dark-en.png`, fullPage: true, animations: 'disabled' });
});

test('BI-SD-UI-E2E-002 validation, empty set, expired set and rerun', async ({ page, pageErrors }) => {
  pageErrors.allow(/status of 409/);
  let status = 200;
  let empty = false;
  await page.route('**/api/v1/bi/reports/sales-**', route => status === 409
    ? route.fulfill({ status: 409, json: { errorCode: 'SAL.REPORT.MANIFEST_EXPIRED' } })
    : route.fulfill({ body: empty ? body([], '{"orderLineCount":0,"deliveryLineCount":0,"returnLineCount":0,"invoiceLineCount":0,"currencies":[]}')
      : body(DETAIL), contentType: 'application/json' }));
  await page.goto('/bi/sales-report');
  await page.getByTestId('bi-sal-load').click();
  await expect(page.getByTestId('bi-sal-input-error')).toHaveText('請輸入 1 至 366 天的有效日期範圍。');
  await both(page, 'invalid');
  await dates(page);
  empty = true;
  await page.getByTestId('bi-sal-load').click();
  await expect(page.getByTestId('bi-sal-empty')).toBeVisible();
  await expect(page.getByTestId('bi-sal-currency-none')).toBeVisible();
  await expect(page.getByTestId('bi-sal-export')).toBeDisabled();
  await both(page, 'empty');
  empty = false; status = 409;
  await page.getByTestId('bi-sal-view-sales-by-client').click();
  await page.getByTestId('bi-sal-view-sales-detail').click();
  await expect(page.getByTestId('bi-sal-error')).toContainText('已過期');
  await expect(page.getByTestId('bi-sal-summary')).toHaveCount(0);
  await both(page, 'expired');
  status = 200;
  await page.getByTestId('bi-sal-rerun').click();
  await expect(page.getByTestId('bi-sal-row-Order-10')).toBeVisible();
  await expect(page.getByTestId('bi-sal-error')).toHaveCount(0);
});
