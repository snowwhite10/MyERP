import { readFile } from 'node:fs/promises';
import type { Page } from '@playwright/test';
import { expect, test } from '../support/fixtures';

// WU-BI-002c6d-T（REQ_F4117.1.5／2.5，BR-BI-040，BI-TRACK-EXP-001／002／004／005／007／008）：purchase and sales order tracking
// frozen CSV export. API responses are mocked (page.route); each case asserts both the screen (notice / error / reason) and the
// data (the export request carries page 1's sourceSetToken and the applied filters; the saved file's rows equal the notice).
interface Case { name: string; path: string; prefix: string; api: string; row: (id: number) => string; tooLarge: string }

const purchaseRow = (id: number) => `{"orderId":${id},"documentNo":"PO-${id}","businessDate":"2026-11-02","status":"Approved",`
  + '"supplierId":9,"supplierCode":"S009","supplierName":"Kestrel Metals","currency":"TWD",'
  + `"lineId":${id},"lineNo":1,"materialId":5,"materialCode":"M005","materialName":"Bolt","orderedQuantity":2,`
  + '"postedReceived":0,"postedReturned":0,"pendingReceipt":0,"openQuantity":2,"originalGross":20}';
const salesRow = (id: number) => `{"orderId":${id},"documentNo":"SO-${id}","businessDate":"2026-11-02","status":"Approved",`
  + '"customerId":9,"customerCode":"C009","customerName":"Harbor Retail","currency":"TWD",'
  + `"lineId":${id},"lineNo":1,"itemId":5,"itemCode":"M005","itemName":"Bolt","orderedQuantity":2,"postedDelivered":0,`
  + '"postedReturned":0,"pendingDelivery":0,"postedInvoiced":0,"openQuantity":2,"originalGross":20}';

const CASES: Case[] = [
  { name: 'purchase', path: '/bi/purchase-order-tracking', prefix: 'bi-pot', api: 'purchase-order-tracking', row: purchaseRow,
    tooLarge: '供應商／物料' },
  { name: 'sales', path: '/bi/sales-order-tracking', prefix: 'bi-sot', api: 'sales-order-tracking', row: salesRow,
    tooLarge: '客戶／商品' },
];

const body = (row: (id: number) => string, ids: number[], next: string | null = null, total = ids.length, pageNo = 1) =>
  `{"from":"2026-11-01","through":"2026-11-30","generatedAt":"2026-12-11T06:10:00","totalCount":${total},"page":${pageNo},`
  + `"pageSize":50,"totals":{"lineCount":${total},"openLineCount":${total},"cancelledLineCount":0},`
  + `"items":[${ids.map(row).join(',')}],"nextToken":${next ? `"${next}"` : 'null'},"sourceSetToken":"SET-1"}`;

for (const c of CASES) {
  async function run(page: Page): Promise<void> {
    await page.goto(c.path);
    await page.getByTestId(`${c.prefix}-from`).fill('2026-11-01');
    await page.getByTestId(`${c.prefix}-through`).fill('2026-11-30');
    await page.getByTestId(`${c.prefix}-load`).click();
  }

  test(`BI-TRACK-EXP-E2E-001 ${c.name}: export from page 2 downloads the viewed set with matching rows`, async ({ page }) => {
    const reads: string[] = [];
    const csv = '\uFEFF訂單號,訂單 ID\r\n' + Array.from({ length: 51 }, (_, i) => `"PO-${i}, ""x""",${i}\r\n`).join('');
    await page.route(`**/api/v1/bi/reports/${c.api}**`, route => {
      const url = new URL(route.request().url());
      reads.push(url.pathname.replace(`/api/v1/bi/reports/${c.api}`, '') + url.search);
      if (url.pathname.endsWith('/export'))
        return route.fulfill({ body: csv, contentType: 'text/csv; charset=utf-8',
          headers: { 'X-Export-Row-Count': '51', 'Content-Disposition': 'attachment' } });
      return route.fulfill({ contentType: 'application/json', body: url.searchParams.get('continuationToken') === 'N2'
        ? body(c.row, [51], null, 51, 2).replace('"sourceSetToken":"SET-1"', '"sourceSetToken":null')
        : body(c.row, [1, 2], 'N2', 51) });
    });
    await run(page);
    await expect(page.getByTestId(`${c.prefix}-lines`)).toHaveText('51');
    await page.getByTestId(`${c.prefix}-next`).click();
    await expect(page.getByTestId(`${c.prefix}-page`)).toHaveText('第 2 / 2 頁');
    const download = page.waitForEvent('download');
    await page.getByTestId(`${c.prefix}-export`).click();
    const file = await download;
    expect(file.suggestedFilename()).toBe(`${c.api}-20261101-20261130.csv`);
    await expect(page.getByTestId(`${c.prefix}-exported`)).toHaveText('已匯出 51 筆訂單行。');
    await expect(page.getByTestId(`${c.prefix}-error`)).toHaveCount(0);
    const saved = await readFile(await file.path(), 'utf8');
    expect(saved).toBe(csv);
    expect(reads).toEqual([
      '?from=2026-11-01&through=2026-11-30&pageSize=50&page=1',
      '?from=2026-11-01&through=2026-11-30&pageSize=50&page=2&continuationToken=N2',
      '/export?from=2026-11-01&through=2026-11-30&pageSize=50&page=1&sourceSetToken=SET-1',
    ]);
  });

  test(`BI-TRACK-EXP-E2E-002 ${c.name}: empty set, short file, 422, 500 and network failure never download`, async ({ page, pageErrors }) => {
    pageErrors.allow(/status of 422/);
    pageErrors.allow(/status of 500/);
    pageErrors.allow(/ERR_FAILED|net::/);
    pageErrors.allowApi5xx(new RegExp(`${c.api}/export`), 500);
    const downloads: string[] = [];
    page.on('download', d => downloads.push(d.suggestedFilename()));
    let mode: 'empty' | 'short' | 'large' | 'changed' | 'server' | 'network' = 'empty';
    const exports: string[] = [];
    await page.route(`**/api/v1/bi/reports/${c.api}**`, route => {
      const url = new URL(route.request().url());
      if (!url.pathname.endsWith('/export'))
        return route.fulfill({ contentType: 'application/json', body: mode === 'empty' ? body(c.row, []) : body(c.row, [1, 2]) });
      exports.push(url.searchParams.get('sourceSetToken') ?? '');
      switch (mode) {
        case 'short': return route.fulfill({ body: '\uFEFFh\r\nr1\r\n', contentType: 'text/csv', headers: { 'X-Export-Row-Count': '2' } });
        case 'large': return route.fulfill({ status: 422, json: { errorCode: 'BI.REPORT.EXPORT_TOO_LARGE' } });
        case 'changed': return route.fulfill({ status: 422, json: { errorCode: 'BI.REPORT.SOURCE_INCONSISTENT' } });
        case 'server': return route.fulfill({ status: 500, json: { errorCode: 'COMMON.INTERNAL', traceId: 'trace-e2e-500' } });
        default: return route.abort('timedout');
      }
    });

    await run(page);
    await expect(page.getByTestId(`${c.prefix}-export`)).toBeDisabled();
    await expect(page.getByTestId(`${c.prefix}-export-reason`)).toContainText('請先查詢有資料');

    const exportShows = async (next: typeof mode, text: string) => {
      mode = next;
      await page.getByTestId(`${c.prefix}-export`).click();
      await expect(page.getByTestId(`${c.prefix}-error`)).toContainText(text);
      await expect(page.getByTestId(`${c.prefix}-exported`)).toHaveCount(0);
    };
    mode = 'short';
    await page.getByTestId(`${c.prefix}-load`).click();
    await expect(page.getByTestId(`${c.prefix}-lines`)).toHaveText('2');
    await exportShows('short', '匯出檔不完整');
    await exportShows('large', c.tooLarge);
    await expect(page.getByTestId(`${c.prefix}-lines`)).toHaveText('2');
    await exportShows('changed', '匯出期間資料集已改變');
    await expect(page.getByTestId(`${c.prefix}-rerun`)).toBeVisible();
    await exportShows('server', 'trace-e2e-500');
    await exportShows('network', '無法連線到伺服器');
    expect(exports).toEqual(['SET-1', 'SET-1', 'SET-1', 'SET-1', 'SET-1']);
    expect(downloads).toEqual([]);
  });
}
