import { mkdir, readFile } from 'node:fs/promises';
import type { Page, Route } from '@playwright/test';
import { chooseLanguage, chooseTheme, E2E_AUTHORIZATION, expect, openMenuGroup, test } from '../support/fixtures';

/**
 * 介面 3.16 採購退貨列表／詳情／CSV／列印（WU-PUR-007e4a）：模擬後端；CSV 表頭／狀態／成本來源與 PurchaseReturnCsv 三語一致。
 * 007e7b：供應商／物料／倉庫顯示「代碼 · 名稱」（無名稱的列退回 #ID），採購單篩選改選擇視窗。
 */
const named = (id: number) => id !== 2 ? { supplierCode: 'SUP-001', supplierName: '遠東五金' } : { supplierCode: null, supplierName: null };
const row = (id: number, status = 'Posted', order: string | null = `PO-2026-${id}`) => ({ id, documentNo: `PRT-2026-${id}`,
  businessDate: '2026-11-20', purchaseOrderId: 40 + id, purchaseOrderDocumentNo: order, supplierId: 5, ...named(id), currency: 'USD', status,
  lineCount: 2, totalQuantity: 3.5, returnAmount: status === 'Posted' ? 98.37 : 109.0864, amountEstimated: status !== 'Posted', version: 3 });
const detail = (lot = 'L-2026-11', status = 'Posted') => ({ id: 1, documentNo: 'PRT-2026-1', status, version: 3, purchaseOrderId: 41,
  purchaseOrderNo: 'PO-2026-1', supplierId: 5, ...named(1), currency: 'USD', businessDate: '2026-11-20', lines: [
    { id: 11, lineNumber: 1, receiptId: 7, receiptDocumentNo: 'GR-2026-7', receiptLineId: 71, receiptLineNumber: 1, originalMovementId: 900,
      materialId: 77, materialCode: 'M-STEEL-01', materialName: '不鏽鋼棒 304', warehouseId: 3, warehouseCode: 'WH-TP', warehouseName: '台北總倉',
      locationId: null, quantity: 2.5, receiptUnitCost: 31.123456,
      originalUnitCost: status === 'Posted' ? 27.5 : null, returnableQuantity: 8, tracking: [{ seqNo: 1, lotNo: lot, serialNo: null, quantity: 2.5 }] },
    { id: 12, lineNumber: 2, receiptId: 7, receiptDocumentNo: 'GR-2026-7', receiptLineId: 72, receiptLineNumber: 2, originalMovementId: 901,
      materialId: 78, materialCode: 'M-GAUGE-02', materialName: null, warehouseId: 4, warehouseCode: null, warehouseName: null,
      locationId: null, quantity: 1, receiptUnitCost: 30.5, originalUnitCost: status === 'Posted' ? 29.62 : null,
      returnableQuantity: 1, tracking: [{ seqNo: 1, lotNo: null, serialNo: 'SN-0002', quantity: 1 }] }] });
const HEADERS: Record<string, string> = {
  'zh-Hant': '退貨單號,業務日期,狀態,採購單號,供應商 ID,行號,收貨單號,收貨行號,物料 ID,倉庫 ID,退貨數量,本位幣單位成本,本位幣退貨金額,成本來源',
  'zh-Hans': '退货单号,业务日期,状态,采购单号,供应商 ID,行号,收货单号,收货行号,物料 ID,仓库 ID,退货数量,本位币单位成本,本位币退货金额,成本来源',
  en: 'Return no.,Business date,Status,Purchase order no.,Supplier ID,Line no.,Receipt no.,Receipt line no.,Item ID,Warehouse ID,Return quantity,Base unit cost,Base return amount,Cost source' };
const STATUS: Record<string, string> = { 'zh-Hant': '已過帳', 'zh-Hans': '已过账', en: 'Posted' };
const SOURCE: Record<string, string> = { 'zh-Hant': '入庫原成本', 'zh-Hans': '入库原成本', en: 'Original receipt cost' };

async function capture(page: Page, name: string): Promise<void> {
  const directory = '../../tests/qa/PUR/screenshots';
  await mkdir(directory, { recursive: true });
  await expect(page.locator('.ant-spin-spinning')).toHaveCount(0);
  await page.screenshot({ path: `${directory}/3.16-${name}.png`, fullPage: true, animations: 'disabled' });
}
/** One row per saved line; the return number holds a quoted comma and line break to prove RFC 4180 counting. */
function csv(language: string, lines: number): string {
  const body = Array.from({ length: lines }, (_, i) =>
    `"PRT-2026-1, ""A""\r\nB",2026-11-20,${STATUS[language]},PO-2026-1,5,${i + 1},GR-2026-7,${i + 1},77,3,2.5,27.5,68.75,${SOURCE[language]}`);
  return '﻿' + [HEADERS[language], ...body].join('\r\n') + '\r\n';
}
type Reply = (route: Route, language: string) => Promise<void> | void;
const csvReply = (lines: number, count = String(lines)): Reply => (route, language) =>
  route.fulfill({ status: 200, headers: { 'Content-Type': 'text/csv; charset=utf-8', 'X-Export-Row-Count': count,
    'Content-Language': language, 'Content-Disposition': 'attachment; filename="purchase-returns.csv"' }, body: csv(language, lines) });

interface Backend { list: object[]; listStatus: number; listAbort?: boolean; detail: () => { status: number; body: object }; exports: URL[]; lists: URL[]; details: number }
async function mockReturns(page: Page, reply: Reply = csvReply(1)): Promise<Backend> {
  const backend: Backend = { list: [row(1), row(2, 'PendingApproval', null), row(3, 'Draft'), row(4, 'Rejected')], listStatus: 200,
    detail: () => ({ status: 200, body: detail() }), exports: [], lists: [], details: 0 };
  await page.route('**/api/v1/pur/purchase-returns**', route => {
    const url = new URL(route.request().url());
    if (url.pathname.endsWith('/export')) {
      backend.exports.push(url);
      return reply(route, (route.request().headers()['accept-language'] ?? '').split(',')[0]);
    }
    if (/\/purchase-returns\/\d+$/.test(url.pathname)) { backend.details++; const d = backend.detail(); return route.fulfill({ status: d.status, json: d.body }); }
    backend.lists.push(url);
    if (backend.listAbort) return route.abort('timedout');
    if (backend.listStatus !== 200) return route.fulfill({ status: backend.listStatus, json: { traceId: 'rt-list-trace' } });
    return route.fulfill({ json: { items: backend.list, totalCount: backend.list.length, page: 1, pageSize: 20 } });
  });
  return backend;
}
/** 介面 3.1 採購單列表（採購單篩選的選擇視窗資料來源，ADR-234）。 */
async function mockOrderOptions(page: Page): Promise<URL[]> {
  const searches: URL[] = [];
  await page.route('**/api/v1/pur/purchase-orders**', route => {
    searches.push(new URL(route.request().url()));
    return route.fulfill({ json: { items: [{ id: 41, documentNo: 'PO-2026-1', businessDate: '2026-11-18', supplierId: 5, status: 'Approved',
      currency: 'USD', baseGross: '1000', lineCount: 2, version: 4 }], totalCount: 1, page: 1, pageSize: 10 } });
  });
  return searches;
}
async function countPrints(page: Page): Promise<void> {
  await page.addInitScript(() => { (window as unknown as { printed: number }).printed = 0;
    window.print = () => { (window as unknown as { printed: number }).printed++; }; });
}
const printed = (page: Page) => page.evaluate(() => (window as unknown as { printed: number }).printed);

test('PUR-RET-UI-E01 menu, list with amount estimate and saved detail in three languages, light and dark; detail matches the saved API data', async ({ page }) => {
  const backend = await mockReturns(page);
  await page.goto('/');
  await openMenuGroup(page, 'layout-menu-pur');
  await page.getByTestId('layout-menu-pur-returns').click();
  await expect(page).toHaveURL(/\/pur\/purchase-returns$/);
  await expect(page.getByTestId('pur-return-row-1')).toContainText('PO-2026-1');
  await expect(page.getByTestId('pur-return-row-1')).toContainText('98.37');
  await expect(page.getByTestId('pur-return-estimate-1')).toHaveCount(0);
  await expect(page.getByTestId('pur-return-row-2')).toContainText('待審批');
  await expect(page.getByTestId('pur-return-row-2')).toContainText('採購單 ID 42');
  await expect(page.getByTestId('pur-return-row-1')).toContainText('SUP-001 · 遠東五金');
  await expect(page.getByTestId('pur-return-row-2')).toContainText('#5');
  await expect(page.getByTestId('pur-return-row-3')).toContainText('109.0864');
  await expect(page.getByTestId('pur-return-estimate-3')).toHaveText('暫估');
  await expect(page.getByTestId('pur-return-amount-note')).toContainText('過帳後改用原入庫成本');
  await capture(page, 'normal-light-zh-Hant');
  await page.getByRole('button', { name: 'PRT-2026-1' }).click();
  // 畫面與保存資料：來源收貨行、數量、原入庫成本、批號與序號逐一與 API 回應一致。
  await expect(page.getByTestId('pur-return-detail-order')).toHaveText('PO-2026-1');
  await expect(page.getByTestId('pur-return-detail-amount')).toHaveText('98.37');
  await expect(page.getByTestId('pur-return-detail-supplier')).toHaveText('SUP-001 · 遠東五金');
  await expect(page.getByTestId('pur-return-line-1')).toContainText('M-STEEL-01 · 不鏽鋼棒 304');
  await expect(page.getByTestId('pur-return-line-1')).toContainText('WH-TP · 台北總倉');
  await expect(page.getByTestId('pur-return-line-2')).toContainText('M-GAUGE-02');
  await expect(page.getByTestId('pur-return-line-2')).toContainText('#4');
  await expect(page.getByTestId('pur-return-line-1')).toContainText('GR-2026-7・第 1 行');
  await expect(page.getByTestId('pur-return-line-1')).toContainText('27.5入庫原成本');
  await expect(page.getByTestId('pur-return-line-1')).toContainText('批號 L-2026-11・2.5');
  await expect(page.getByTestId('pur-return-line-2')).toContainText('序號 SN-0002');
  await expect(page.getByTestId('pur-return-stock-hint')).toContainText('已按原入庫成本出庫');
  await capture(page, 'detail-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, 'detail-dark-zh-Hant');
  await chooseTheme(page, 'light');
  await chooseLanguage(page, 'en'); await expect(page.getByTestId('pur-return-row-2')).toContainText('Pending approval');
  await expect(page.getByTestId('pur-return-row-4')).toContainText('Rejected');
  await expect(page.getByTestId('pur-return-estimate-3')).toHaveText('Estimate');
  await capture(page, 'detail-light-en');
  await chooseLanguage(page, 'zh-Hans'); await expect(page.getByTestId('pur-return-row-4')).toContainText('已拒绝');
  await capture(page, 'detail-light-zh-Hans');
  await chooseTheme(page, 'dark'); await capture(page, 'detail-dark-zh-Hans');
  expect(backend.details).toBe(1);
});

test('PUR-RET-UI-E02 an unposted return shows estimated amount and receipt cost; empty, no-result, invalid filter and server error states are distinct', async ({ page, pageErrors }) => {
  pageErrors.allow(/Failed to load resource: the server responded with a status of 500/);
  pageErrors.allowApi5xx(/\/api\/v1\/pur\/purchase-returns/, 500);
  const backend = await mockReturns(page);
  backend.list = [row(1, 'Draft')];
  backend.detail = () => ({ status: 200, body: detail('L-2026-11', 'Draft') });
  await page.goto('/pur/purchase-returns');
  await page.getByRole('button', { name: 'PRT-2026-1' }).click();
  await expect(page.getByTestId('pur-return-detail-amount')).toHaveText('109.0864暫估');
  await expect(page.getByTestId('pur-return-line-1')).toContainText('31.123456收貨單位成本（暫估）');
  await expect(page.getByTestId('pur-return-stock-hint')).toContainText('庫存與收貨行可退量都沒有變動');
  await capture(page, 'estimate-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, 'estimate-dark-zh-Hant'); await chooseTheme(page, 'light');
  backend.list = [];
  await page.getByTestId('pur-return-search').click();
  await expect(page.getByTestId('pur-return-table')).toContainText('尚未有採購退貨單');
  await expect(page.getByTestId('pur-return-export')).toBeDisabled();
  await expect(page.getByTestId('pur-return-export-hint')).toContainText('尚未有採購退貨單');
  await capture(page, 'empty-light-zh-Hant');
  await page.getByTestId('pur-return-status').selectOption('Rejected');
  await page.getByTestId('pur-return-search').click();
  await expect(page.getByTestId('pur-return-table')).toContainText('沒有符合篩選條件的採購退貨單');
  expect(backend.lists.at(-1)!.searchParams.get('status')).toBe('Rejected');
  await capture(page, 'no-results-light-zh-Hant');
  const before = backend.lists.length;
  await page.getByTestId('pur-return-from').fill('2026-12-01');
  await page.getByTestId('pur-return-to').fill('2026-11-01');
  await page.getByTestId('pur-return-search').click();
  await expect(page.getByTestId('pur-return-filter-error')).toHaveText('迄日不可早於起日。');
  expect(backend.lists.length).toBe(before);
  await capture(page, 'validation-light-zh-Hant');
  await page.getByTestId('pur-return-reset').click();
  backend.listStatus = 500;
  await page.getByTestId('pur-return-search').click();
  await expect(page.getByTestId('pur-return-error')).toContainText('rt-list-trace');
  await expect(page.getByTestId('pur-return-table')).toContainText('無法載入採購退貨單');
  await capture(page, 'server-error-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, 'server-error-dark-zh-Hant');
  await chooseLanguage(page, 'en'); await expect(page.getByTestId('pur-return-table')).toContainText('Could not load purchase returns');
  await capture(page, 'server-error-dark-en');
});

test('PUR-RET-UI-E03 CSV follows the applied filters and current language; notice count equals the downloaded rows', async ({ page }) => {
  const backend = await mockReturns(page, csvReply(2));
  await page.goto('/pur/purchase-returns');
  await page.getByTestId('pur-return-status').selectOption('Posted');
  await page.getByTestId('pur-return-keyword').fill('PO-2026');
  const orderSearches = await mockOrderOptions(page);
  await expect(page.getByTestId('pur-return-order')).toHaveText('全部採購單');
  await page.getByTestId('pur-return-order-choose').click();
  await expect(page.getByTestId('erp-select-row-41')).toContainText('PO-2026-1');
  await capture(page, 'order-filter-dialog-light-zh-Hant');
  await page.getByTestId('erp-select-row-41').click();
  await page.getByTestId('erp-select-confirm').click();
  await expect(page.getByTestId('erp-select-dialog')).toHaveCount(0);
  await expect(page.getByTestId('pur-return-order')).toHaveText('PO-2026-1');
  expect(orderSearches.length).toBeGreaterThan(0);
  await page.getByTestId('pur-return-sort').selectOption('documentNo');
  await page.getByTestId('pur-return-search').click();
  await expect(page.getByTestId('pur-return-row-1')).toBeVisible();
  for (const language of ['zh-Hant', 'en', 'zh-Hans'] as const) {
    if (language !== 'zh-Hant') await chooseLanguage(page, language);
    const download = page.waitForEvent('download');
    await page.getByTestId('pur-return-export').click();
    const file = await download;
    expect(file.suggestedFilename()).toBe('purchase-returns.csv');
    const text = (await readFile((await file.path())!)).toString('utf8');
    expect(text.startsWith('﻿' + HEADERS[language] + '\r\n')).toBe(true);
    expect(text).toContain(`,${STATUS[language]},`);
    expect(text).toContain(`,${SOURCE[language]}\r\n`);
    const notice = page.getByTestId('pur-return-export-notice');
    await expect(notice).toContainText('2');
    await expect(notice.locator('.ant-alert-success')).toHaveCount(1);
    await capture(page, `export-success-light-${language}`);
  }
  await chooseTheme(page, 'dark'); await capture(page, 'export-success-dark-zh-Hans');
  expect(backend.exports).toHaveLength(3);
  for (const url of backend.exports) {
    expect(url.searchParams.get('status')).toBe('Posted');
    expect(url.searchParams.get('keyword')).toBe('PO-2026');
    expect(url.searchParams.get('purchaseOrderId')).toBe('41');
    expect(url.searchParams.get('sort')).toBe('documentNo');
    expect(url.searchParams.has('page')).toBe(false);
  }
});

test('PUR-RET-UI-E04 zero lines warn, a mismatched file and the 10,000-line limit are refused; nothing downloads', async ({ page, pageErrors }) => {
  pageErrors.allow(/Failed to load resource: the server responded with a status of 422/);
  let mode: 'empty' | 'mismatch' | 'limit' = 'empty';
  let downloads = 0;
  page.on('download', () => ++downloads);
  await mockReturns(page, (route, language) => mode === 'empty' ? csvReply(0)(route, language)
    : mode === 'mismatch' ? csvReply(1, '3')(route, language)
    : route.fulfill({ status: 422, contentType: 'application/problem+json', body: JSON.stringify({ errorCode: 'PUR.RETURN.EXPORT_LIMIT' }) }));
  await page.goto('/pur/purchase-returns');
  await page.getByTestId('pur-return-export').click();
  const notice = page.getByTestId('pur-return-export-notice');
  await expect(notice).toContainText('未下載檔案');
  await expect(notice.locator('.ant-alert-warning')).toHaveCount(1);
  await capture(page, 'export-empty-light-zh-Hant');
  mode = 'mismatch';
  await page.getByTestId('pur-return-export').click();
  await expect(page.getByTestId('pur-return-export-error')).toContainText('行數不符');
  mode = 'limit';
  await page.getByTestId('pur-return-export').click();
  await expect(page.getByTestId('pur-return-export-error')).toContainText('10,000');
  await capture(page, 'export-limit-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, 'export-limit-dark-zh-Hant');
  expect(downloads).toBe(0);
});

test('PUR-RET-UI-E05 print re-reads the saved detail each time and never prints after a failed read', async ({ page, pageErrors }) => {
  pageErrors.allow(/Failed to load resource: the server responded with a status of (500|404)/);
  pageErrors.allowApi5xx(/\/api\/v1\/pur\/purchase-returns\/1$/, 500);
  await countPrints(page);
  const backend = await mockReturns(page);
  await page.goto('/pur/purchase-returns');
  await page.getByRole('button', { name: 'PRT-2026-1' }).click();
  await expect(page.getByTestId('pur-return-detail')).toContainText('L-2026-11');
  backend.detail = () => ({ status: 200, body: detail('L-RELOADED') });
  await page.getByTestId('pur-return-print').click();
  await expect.poll(() => printed(page)).toBe(1);
  // 資料：列印前重新讀取（第二次 GET），畫面顯示的是重新讀到的保存內容。
  expect(backend.details).toBe(2);
  await expect(page.getByTestId('pur-return-detail')).toContainText('L-RELOADED');
  await page.emulateMedia({ media: 'print' }); await capture(page, 'print-preview-zh-Hant'); await page.emulateMedia({ media: 'screen' });
  backend.detail = () => ({ status: 500, body: { traceId: 'rt-print-trace' } });
  await page.getByTestId('pur-return-print').click();
  await expect(page.getByTestId('pur-return-error')).toContainText('rt-print-trace');
  await capture(page, 'print-failed-light-zh-Hant');
  backend.detail = () => ({ status: 404, body: { errorCode: 'PUR.RETURN.NOT_FOUND' } });
  backend.list = [row(2, 'PendingApproval')];
  await page.getByTestId('pur-return-print').click();
  await expect(page.getByTestId('pur-return-error')).toContainText('找不到此採購退貨單');
  await expect(page.getByTestId('pur-return-detail')).toHaveCount(0);
  await expect(page.getByTestId('pur-return-row-1')).toHaveCount(0);
  expect(await printed(page)).toBe(1);
});

test('PUR-RET-UI-E12 a list read that times out says the server could not be reached; empty and no-result states in every language and dark mode', async ({ page, pageErrors }) => {
  pageErrors.allow(/net::ERR_/);
  const backend = await mockReturns(page);
  backend.listAbort = true;
  await page.goto('/pur/purchase-returns');
  await expect(page.getByTestId('pur-return-error')).toContainText('無法連線到伺服器');
  await expect(page.getByTestId('pur-return-table')).toContainText('無法載入採購退貨單');
  await expect(page.getByTestId('pur-return-export')).toBeDisabled();
  await capture(page, 'timeout-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, 'timeout-dark-zh-Hant');
  backend.listAbort = false; backend.list = [];
  await page.getByTestId('pur-return-search').click();
  await expect(page.getByTestId('pur-return-error')).toHaveCount(0);
  await expect(page.getByTestId('pur-return-table')).toContainText('尚未有採購退貨單');
  await capture(page, 'empty-dark-zh-Hant');
  await chooseLanguage(page, 'zh-Hans');
  await expect(page.getByTestId('pur-return-table')).toContainText('尚未有采购退货单');
  await capture(page, 'empty-dark-zh-Hans');
  await chooseTheme(page, 'light'); await chooseLanguage(page, 'en');
  await expect(page.getByTestId('pur-return-table')).toContainText('No purchase returns yet');
  await expect(page.getByTestId('pur-return-export-hint')).toContainText('There are no purchase returns yet, so there is nothing to export.');
  await capture(page, 'empty-light-en');
  await page.getByTestId('pur-return-status').selectOption('Rejected');
  await page.getByTestId('pur-return-search').click();
  expect(backend.lists.at(-1)!.searchParams.get('status')).toBe('Rejected');
  await expect(page.getByTestId('pur-return-table')).toContainText('No purchase returns match these filters.');
  await capture(page, 'no-results-light-en');
  await chooseTheme(page, 'dark'); await capture(page, 'no-results-dark-en');
});

test.describe('PUR-RET-UI-E13 without PUR.RETURN.VIEW', () => {
  test.use({ authorization: { ...E2E_AUTHORIZATION, isFullAccess: false, permissions: [] } });
  test('shows the forbidden page and never requests the list', async ({ page }) => {
    const backend = await mockReturns(page);
    await page.goto('/pur/purchase-returns');
    await expect(page.getByTestId('error-page-403')).toBeVisible();
    expect(backend.lists).toHaveLength(0);
    await capture(page, 'forbidden-light-zh-Hant');
    await chooseTheme(page, 'dark'); await capture(page, 'forbidden-dark-zh-Hant');
  });
});

test.describe('PUR-RET-UI-E14 a reader with PUR.RETURN.VIEW only', () => {
  test.use({ authorization: { ...E2E_AUTHORIZATION, isFullAccess: false, permissions: [{ code: 'PUR.RETURN.VIEW', dataScope: 'Company' }] } });
  test('sees saved data, no create / export / edit / submit / delete, the order filter explains why; the new form is forbidden', async ({ page }) => {
    const backend = await mockReturns(page);
    backend.detail = () => ({ status: 200, body: detail('L-2026-11', 'Draft') });
    await page.goto('/pur/purchase-returns');
    await expect(page.getByTestId('pur-return-row-3')).toBeVisible();
    await expect(page.getByTestId('pur-return-new')).toHaveCount(0);
    await expect(page.getByTestId('pur-return-export')).toHaveCount(0);
    await expect(page.getByTestId('pur-return-order-choose')).toHaveCount(0);
    await expect(page.getByTestId('pur-return-order-hint')).toHaveText('選擇採購單需要檢視採購單的權限；可改從採購單開啟本列表。');
    await page.getByRole('button', { name: 'PRT-2026-3' }).click();
    await expect(page.getByTestId('pur-return-detail')).toBeVisible();
    for (const action of ['edit', 'submit', 'delete']) await expect(page.getByTestId(`pur-return-${action}`)).toHaveCount(0);
    await expect(page.getByTestId('pur-return-print')).toBeEnabled();
    await capture(page, 'read-only-light-zh-Hant');
    await chooseTheme(page, 'dark'); await capture(page, 'read-only-dark-zh-Hant');
    await chooseLanguage(page, 'en');
    await expect(page.getByTestId('pur-return-order-hint')).toHaveText('Choosing an order requires permission to view purchase orders; open this list from a purchase order instead.');
    await capture(page, 'read-only-dark-en');
    await page.goto('/pur/purchase-returns/new');
    await expect(page.getByTestId('error-page-403')).toBeVisible();
    await capture(page, 'new-forbidden-dark-en');
  });
});
