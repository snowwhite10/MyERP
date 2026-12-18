import type { Page } from '@playwright/test';
import { chooseLanguage, chooseTheme, expect, test } from '../support/fixtures';

// WU-BI-002c7e1 interface 4.4.1.7.1 Purchase order tracking; API responses are mocked (page.route), screenshots for UX review.
const SHOTS = '../qa/BI/screenshots/7.1';
const line = (id: number, no: string | null, status: string, ordered: string, received: string, returned: string,
  pending: string, open: string, gross: string | null, cur = 'TWD') =>
  `{"orderId":${id},"documentNo":${no ? `"${no}"` : 'null'},"businessDate":"2026-11-0${id}","status":"${status}","supplierId":9,`
  + `"supplierCode":"S009","supplierName":"Kestrel Metals","currency":"${cur}","lineId":${id * 10},"lineNo":1,"materialId":5,`
  + `"materialCode":"M005","materialName":"Hex bolt M8","orderedQuantity":${ordered},"postedReceived":${received},`
  + `"postedReturned":${returned},"pendingReceipt":${pending},"openQuantity":${open},"originalGross":${gross ?? 'null'}}`;
const LINES = [line(1, 'PO-2611-001', 'Approved', '100', '60', '5', '10', '40', '12600.53'),
  line(2, 'PO-2611-002', 'Approved', '3', '3', '0', '0', '0', '300', 'USD'),
  line(3, 'PO-2611-003', 'Cancelled', '20', '0', '0', '0', '0', '2100')];
const body = (items: string[], pageNo = 1, next: string | null = null, total = items.length) =>
  `{"from":"2026-11-01","through":"2026-11-30","generatedAt":"2026-12-11T06:10:00","totalCount":${total},"page":${pageNo},`
  + `"pageSize":50,"totals":{"lineCount":${total},"openLineCount":${items.length ? 1 : 0},"cancelledLineCount":${items.length ? 1 : 0}},`
  + `"items":[${items.join(',')}],"nextToken":${next ? `"${next}"` : 'null'},"sourceSetToken":"S1"}`;

async function both(page: Page, state: string): Promise<void> {
  await page.screenshot({ path: `${SHOTS}-${state}-light-zh-Hant.png`, fullPage: true, animations: 'disabled' });
  await chooseTheme(page, 'dark');
  await page.screenshot({ path: `${SHOTS}-${state}-dark-zh-Hant.png`, fullPage: true, animations: 'disabled' });
  await chooseTheme(page, 'light');
}

async function dates(page: Page): Promise<void> {
  await page.goto('/bi/purchase-order-tracking');
  await page.getByTestId('bi-pot-from').fill('2026-11-01');
  await page.getByTestId('bi-pot-through').fill('2026-11-30');
}

test('BI-POT-UI-E2E-001 capture, continuation pages, kept first page, export reason and three languages', async ({ page }) => {
  const reads: string[] = [];
  await page.route('**/api/v1/bi/reports/purchase-order-tracking**', route => {
    const url = new URL(route.request().url());
    reads.push(url.search);
    const token = url.searchParams.get('continuationToken');
    return route.fulfill({ body: token === 'N2' ? body([LINES[2]], 2, null, 51) : body(LINES.slice(0, 2), 1, 'N2', 51),
      contentType: 'application/json' });
  });
  await page.goto('/bi/purchase-order-tracking');
  await expect(page.getByTestId('layout-menu-bi-purchase-order-tracking')).toBeVisible();
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('採購訂單追蹤');
  await expect(page.getByTestId('bi-pot-table')).toContainText('請輸入日期範圍');
  await expect(page.getByTestId('bi-pot-export')).toBeDisabled();
  await expect(page.getByTestId('bi-pot-export-reason')).toContainText('請先查詢有資料');
  await both(page, 'prompt');
  await dates(page);
  await page.getByTestId('bi-pot-load').click();
  await expect(page.getByTestId('bi-pot-lines')).toHaveText('51');
  await expect(page.getByTestId('bi-pot-page')).toHaveText('第 1 / 2 頁');
  await expect(page.getByTestId('bi-pot-row-10')).toContainText('已核准');
  await expect(page.getByTestId('bi-pot-row-10')).toContainText('12,600.53');
  await both(page, 'page1');
  await page.getByTestId('bi-pot-next').click();
  await expect(page.getByTestId('bi-pot-row-30')).toContainText('已取消');
  await expect(page.getByTestId('bi-pot-page')).toHaveText('第 2 / 2 頁');
  await page.getByTestId('bi-pot-prev').click();
  await expect(page.getByTestId('bi-pot-row-10')).toBeVisible();
  expect(reads).toEqual([
    '?from=2026-11-01&through=2026-11-30&pageSize=50&page=1',
    '?from=2026-11-01&through=2026-11-30&pageSize=50&page=2&continuationToken=N2',
  ]);
  await chooseTheme(page, 'dark');
  await chooseLanguage(page, 'zh-Hans');
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('采购订单跟踪');
  await page.screenshot({ path: `${SHOTS}-page1-dark-zh-Hans.png`, fullPage: true, animations: 'disabled' });
  await chooseLanguage(page, 'en');
  await expect(page.getByTestId('bi-pot-row-10')).toContainText('Approved');
  await page.screenshot({ path: `${SHOTS}-page1-dark-en.png`, fullPage: true, animations: 'disabled' });
});

test('BI-POT-UI-E2E-002 validation, open-only empty set, expired continuation and rerun', async ({ page, pageErrors }) => {
  pageErrors.allow(/status of 409/);
  const reads: string[] = [];
  let mode: 'rows' | 'empty' | 'expired' = 'rows';
  await page.route('**/api/v1/bi/reports/purchase-order-tracking**', route => {
    const url = new URL(route.request().url());
    reads.push(url.search);
    if (mode === 'expired' && url.searchParams.get('continuationToken'))
      return route.fulfill({ status: 409, json: { errorCode: 'PUR.REPORT.MANIFEST_EXPIRED' } });
    return route.fulfill({ body: mode === 'empty' ? body([]) : body(LINES.slice(0, 2), 1, 'N2', 51), contentType: 'application/json' });
  });
  await page.goto('/bi/purchase-order-tracking');
  await page.getByTestId('bi-pot-load').click();
  await expect(page.getByTestId('bi-pot-input-error')).toHaveText('請輸入 1 至 366 天的有效日期範圍。');
  expect(reads).toEqual([]);
  await both(page, 'invalid');
  await dates(page);
  mode = 'empty';
  await page.getByTestId('bi-pot-open-only').check();
  await page.getByTestId('bi-pot-load').click();
  await expect(page.getByTestId('bi-pot-empty')).toHaveText('此條件沒有仍有未結數量的已核准訂單行。');
  expect(reads.at(-1)).toContain('openOnly=true');
  await both(page, 'empty-open');
  mode = 'expired';
  await page.getByTestId('bi-pot-load').click();
  await page.getByTestId('bi-pot-next').click();
  await expect(page.getByTestId('bi-pot-error')).toContainText('已過期');
  await expect(page.getByTestId('bi-pot-summary')).toHaveCount(0);
  await both(page, 'expired');
  mode = 'rows';
  await page.getByTestId('bi-pot-rerun').click();
  await expect(page.getByTestId('bi-pot-row-10')).toBeVisible();
  await expect(page.getByTestId('bi-pot-error')).toHaveCount(0);
  expect(reads.at(-1)).toBe('?from=2026-11-01&through=2026-11-30&openOnly=true&pageSize=50&page=1');
});
