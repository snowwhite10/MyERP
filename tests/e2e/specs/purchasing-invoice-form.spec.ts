import { mkdir } from 'node:fs/promises';
import type { Page } from '@playwright/test';
import { chooseLanguage, chooseTheme, expect, test } from '../support/fixtures';

/**
 * 介面 4.20／4.21 採購發票建立／修訂（WU-PUR-008c2b，REQ_F4114.8.2）：模擬後端選項與保存，每個情境同時斷言畫面訊息與
 * 後端實際收到／保存的資料（body 精確十進位文字與四位金額、行號、保存筆數、拒絕時零保存）。
 */
interface Backend { posts: any[]; puts: { version: string | null; body: any }[]; saved: number; status: string; version: number;
  next: { status: number; body: object } | null; abortNext?: boolean }

const ORDER = { id: 40, documentNo: 'PO-202802-0040', businessDate: '2028-02-01', supplierId: 5, supplierCode: 'SUP5', supplierName: '大同五金',
  currency: 'USD', invoiceableLineCount: 2 };
const source = { receiptId: 90, receiptDocumentNo: 'GR-202802-0090', receiptDate: '2028-02-10' };
const LINES = [
  { ...source, receiptLineId: 501, receiptLineNumber: 1, purchaseOrderLineId: 101, orderLineNumber: 1, materialId: 7, materialCode: 'ITM7',
    materialName: '不鏽鋼螺絲', unitPrice: 1.005, taxRatePercent: 5, receivedQuantity: 10, postedReturned: 2, pendingReturnReserved: 0.5,
    postedInvoiced: 1, matchedReserved: 0, invoiceableQuantity: 6.5 },
  { ...source, receiptLineId: 502, receiptLineNumber: 2, purchaseOrderLineId: 102, orderLineNumber: 2, materialId: 8, materialCode: 'ITM8',
    materialName: '環氧樹脂', unitPrice: 12.345678, taxRatePercent: 0, receivedQuantity: 5, postedReturned: 0, pendingReturnReserved: 0,
    postedInvoiced: 0, matchedReserved: 0, invoiceableQuantity: 5 }];

async function capture(page: Page, name: string): Promise<void> {
  const directory = '../../tests/qa/PUR/screenshots';
  await mkdir(directory, { recursive: true });
  await expect(page.getByTestId('erp-select-dialog')).toHaveCount(0);
  await expect(page.locator('.ant-spin-spinning')).toHaveCount(0);
  await expect(page.locator('.cdk-overlay-backdrop-showing')).toHaveCount(0);
  await page.waitForTimeout(250);
  await page.screenshot({ path: `${directory}/${name}.png`, fullPage: true, animations: 'disabled' });
}

async function mockBackend(page: Page): Promise<Backend> {
  const backend: Backend = { posts: [], puts: [], saved: 0, status: 'Draft', version: 3, next: null };
  const detail = () => ({ id: 77, supplierId: 5, purchaseOrderId: 40, supplierInvoiceNumber: 'INV-2028-077', businessDate: '2028-02-20',
    currency: 'USD', status: backend.status, totalNet: 30.8642, totalTax: 0, totalGross: 30.8642, version: backend.version,
    createdAt: '2028-02-20T01:00:00Z', createdBy: 1, updatedAt: null, resolutions: [],
    lines: [{ id: 11, lineNo: 1, receiptLineId: 502, quantity: 2.5, unitPrice: 12.345678, taxRatePercent: 0, net: 30.8642, tax: 0,
      gross: 30.8642, differences: [] }] });
  await page.route('**/api/v1/pur/invoices**', async route => {
    const request = route.request();
    const url = new URL(request.url());
    const path = url.pathname;
    if (path.endsWith('/order-options')) return route.fulfill({ json: { items: [ORDER], totalCount: 1, page: 1, pageSize: 10 } });
    if (path.endsWith('/order-options/40/lines')) return route.fulfill({ json: { order: ORDER, lines: LINES } });
    const reply = () => { const r = backend.next; backend.next = null; return r; };
    if (request.method() === 'POST') {
      backend.posts.push(request.postDataJSON());
      if (backend.abortNext) { backend.abortNext = false; return route.abort('timedout'); }
      const r = reply(); if (r) return route.fulfill({ status: r.status, json: r.body });
      backend.saved++; backend.status = 'Draft'; backend.version = 1;
      return route.fulfill({ status: 201, json: { id: 77, version: 1 } });
    }
    if (request.method() === 'PUT') {
      backend.puts.push({ version: url.searchParams.get('version'), body: request.postDataJSON() });
      const r = reply(); if (r) return route.fulfill({ status: r.status, json: r.body });
      backend.saved++; backend.version++;
      return route.fulfill({ json: { id: 77, version: backend.version } });
    }
    if (/\/invoices\/77(\/edit)?$/.test(path)) return route.fulfill({ json: detail() });
    const items = [{ id: 77, supplierId: 5, purchaseOrderId: 40, supplierInvoiceNumber: 'INV-2028-077', businessDate: '2028-02-20',
      currency: 'USD', status: backend.status, totalNet: 30.8642, totalTax: 0, totalGross: 30.8642, lineCount: 1, version: backend.version }];
    return route.fulfill({ json: { items, totalCount: items.length, page: 1, pageSize: 20 } });
  });
  return backend;
}

async function pickOrder(page: Page): Promise<void> {
  await page.getByTestId('pur-iv-form-order').click();
  await page.getByTestId('erp-select-row-40').click();
  await page.getByTestId('erp-select-confirm').click();
  await expect(page.getByTestId('erp-select-dialog')).toHaveCount(0);
}

test('PUR-INV-UI-E01 New invoice from the list: order prices prefilled, live exact amounts, save one exact draft and open it', async ({ page }) => {
  const backend = await mockBackend(page);
  await page.goto('/pur/purchase-invoices');
  await expect(page.getByTestId('pur-invoice-new')).toHaveText('新增發票');
  await page.getByTestId('pur-invoice-new').click();
  const form = page.getByTestId('pur-iv-form');
  await expect(form.getByRole('heading', { name: '新增採購發票' })).toBeVisible();
  await expect(form.getByTestId('pur-iv-form-order-hint')).toHaveText('請先選擇有可開票收貨的已核准採購單，以載入收貨行。');
  await expect(form.getByTestId('pur-iv-form-save')).toBeDisabled();
  await capture(page, '4.20-empty-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, '4.20-empty-dark-zh-Hant'); await chooseTheme(page, 'light');

  await pickOrder(page);
  await expect(form.getByTestId('pur-iv-form-supplier')).toHaveText('SUP5 · 大同五金 · USD');
  await expect(form.getByTestId('pur-iv-form-open-0')).toHaveText('已收 10 · 已退 2 · 待退 0.5 · 已開票 1 · 比對預留 0 · 可開票 6.5');
  await expect(form.getByTestId('pur-iv-form-price-0')).toHaveValue('1.005');
  await expect(form.getByTestId('pur-iv-form-rate-0')).toHaveValue('5');
  await form.getByTestId('pur-iv-form-number').fill('INV-2028-077');
  await form.getByTestId('pur-iv-form-date').fill('2028-02-20');
  await form.getByTestId('pur-iv-form-quantity-0').fill('3');
  await expect(form.getByTestId('pur-iv-form-amounts-0')).toHaveText('未稅 3.015 · 稅額 0.1508 · 含稅 3.1658 USD');
  await form.getByTestId('pur-iv-form-quantity-1').fill('2.5');
  await form.getByTestId('pur-iv-form-price-1').fill('12.5');
  await expect(form.getByTestId('pur-iv-form-price-diff-1')).toHaveText('與採購單單價 12.345678 不同；比對時會列為差異，需要決定接受或拒絕。');
  await expect(form.getByTestId('pur-iv-form-total-gross')).toHaveText('34.4158 USD');
  await capture(page, '4.20-filled-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, '4.20-filled-dark-zh-Hant'); await chooseTheme(page, 'light');
  await chooseLanguage(page, 'en');
  await expect(form.getByRole('heading', { name: 'New purchase invoice' })).toBeVisible();
  await capture(page, '4.20-filled-light-en');
  await chooseLanguage(page, 'zh-Hans');
  await expect(form.getByRole('heading', { name: '新增采购发票' })).toBeVisible();
  await capture(page, '4.20-filled-light-zh-Hans');
  await chooseLanguage(page, 'zh-Hant');

  await form.getByTestId('pur-iv-form-save').click();
  await expect(page.getByText('採購發票 INV-2028-077 已儲存為草稿（2 行）。比對前不會預留收貨數量。')).toBeVisible();
  await expect(page.getByTestId('pur-invoice-detail')).toContainText('INV-2028-077');
  expect(backend.posts).toEqual([{ supplierId: 5, purchaseOrderId: 40, currency: 'USD', businessDate: '2028-02-20',
    supplierInvoiceNumber: 'INV-2028-077', lines: [
      { lineNumber: 1, receiptLineId: 501, quantity: '3', unitPrice: '1.005', taxRatePercent: '5', net: '3.0150', tax: '0.1508', gross: '3.1658' },
      { lineNumber: 2, receiptLineId: 502, quantity: '2.5', unitPrice: '12.5', taxRatePercent: '0', net: '31.2500', tax: '0.0000', gross: '31.2500' }] }]);
  expect(backend.saved).toBe(1);
  await capture(page, '4.20-success-light-zh-Hant');
});

test('PUR-INV-UI-E02 validation, a duplicate supplier number, a stale source and a 500 explain why and save nothing', async ({ page, pageErrors }) => {
  pageErrors.allow(/Failed to load resource: the server responded with a status of (409|422|500)/);
  pageErrors.allowApi5xx(/\/api\/v1\/pur\/invoices$/, 500);
  const backend = await mockBackend(page);
  await page.goto('/pur/purchase-invoices/new');
  const form = page.getByTestId('pur-iv-form');
  await pickOrder(page);
  await form.getByTestId('pur-iv-form-quantity-0').fill('6.500001');
  await form.getByTestId('pur-iv-form-rate-0').fill('101');
  await form.getByTestId('pur-iv-form-save').click();
  await expect(form.getByTestId('pur-iv-form-error')).toContainText('部分欄位需要修正，採購發票未儲存。');
  await expect(form.getByTestId('pur-iv-form-number-error')).toHaveText('請輸入供應商發票號。');
  await expect(form.getByTestId('pur-iv-form-date-error')).toHaveText('請輸入有效的發票日期。');
  await expect(form.getByTestId('pur-iv-form-rate-error-0')).toHaveText('請輸入 0 至 100、最多 4 位小數的稅率。');
  await expect(form.getByTestId('pur-iv-form-over-0')).toHaveText('超過可開票數量 6.5。草稿可以儲存，但比對時會被拒絕。');
  await expect(form.getByTestId('pur-iv-form-number')).toBeFocused();
  expect(backend.posts).toHaveLength(0);
  await capture(page, '4.20-validation-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, '4.20-validation-dark-zh-Hant'); await chooseTheme(page, 'light');

  await form.getByTestId('pur-iv-form-number').fill('INV-2028-001');
  await form.getByTestId('pur-iv-form-date').fill('2028-02-20');
  await form.getByTestId('pur-iv-form-quantity-0').fill('2');
  await form.getByTestId('pur-iv-form-rate-0').fill('5');
  backend.next = { status: 409, body: { errorCode: 'PUR.INVOICE.NUMBER_EXISTS' } };
  await form.getByTestId('pur-iv-form-save').click();
  await expect(form.getByTestId('pur-iv-form-number-error')).toHaveText('此供應商已有相同的發票號（包括已刪除的發票），請確認號碼。沒有儲存任何內容。');
  await expect(form.getByTestId('pur-iv-form-error')).toContainText('採購發票未儲存，沒有任何變更。');
  await expect(form.getByTestId('pur-iv-form-number')).toBeFocused();
  await capture(page, '4.20-409-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, '4.20-409-dark-zh-Hant'); await chooseTheme(page, 'light');

  backend.next = { status: 422, body: { errorCode: 'PUR.INVOICE.INVALID_SOURCE_IDENTITY' } };
  await form.getByTestId('pur-iv-form-save').click();
  await expect(form.getByTestId('pur-iv-form-error')).toContainText('收貨行已重新整理，沒有儲存任何內容。');
  await expect(form.getByTestId('pur-iv-form-quantity-0')).toHaveValue('2');
  await capture(page, '4.20-422-light-zh-Hant');

  backend.next = { status: 500, body: { traceId: 'iv-trace-500' } };
  await form.getByTestId('pur-iv-form-save').click();
  await expect(form.getByTestId('pur-iv-form-error')).toContainText('iv-trace-500');
  await expect(form.getByTestId('pur-iv-form-error')).toContainText('無法確認採購發票是否已儲存。請先到採購發票列表核對，再決定是否重新儲存。');
  await expect(form.getByTestId('pur-iv-form-error')).not.toContainText('沒有任何變更');
  await capture(page, '4.20-500-light-zh-Hant');
  expect(backend.posts).toHaveLength(3);
  expect(backend.saved).toBe(0);
});

test('PUR-INV-UI-E03 Revise a draft invoice from its detail: saved line kept, new line numbered after it, 409 offers a reload', async ({ page, pageErrors }) => {
  pageErrors.allow(/Failed to load resource: the server responded with a status of 409/);
  const backend = await mockBackend(page);
  await page.goto('/pur/purchase-invoices');
  await page.getByTestId('pur-invoice-view-77').click();
  await page.getByTestId('pur-invoice-edit').click();
  const form = page.getByTestId('pur-iv-form');
  await expect(form.getByTestId('pur-iv-form-title')).toHaveText('修改採購發票 INV-2028-077');
  await expect(form.getByTestId('pur-iv-form-order-locked')).toHaveText('PO-202802-0040 · 2028-02-01');
  await expect(form.getByTestId('pur-iv-form-number')).toHaveValue('INV-2028-077');
  await expect(form.getByTestId('pur-iv-form-quantity-0')).toHaveValue('2.5');
  await expect(form.getByTestId('pur-iv-form-quantity-1')).toHaveValue('');
  // UX review: the saved invoice line number is named as such, never a bare "第 1 行" next to the receipt / order line numbers.
  await expect(form.getByTestId('pur-iv-form-invoice-line-0')).toHaveText('發票第 1 行');
  await expect(form.getByTestId('pur-iv-form-invoice-line-1')).toHaveCount(0);
  await capture(page, '4.21-draft-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, '4.21-draft-dark-zh-Hant'); await chooseTheme(page, 'light');
  await chooseLanguage(page, 'en'); await capture(page, '4.21-draft-light-en');
  await chooseLanguage(page, 'zh-Hans'); await capture(page, '4.21-draft-light-zh-Hans'); await chooseLanguage(page, 'zh-Hant');

  await form.getByTestId('pur-iv-form-quantity-1').fill('1');
  backend.next = { status: 409, body: { errorCode: 'COMMON.CONCURRENCY.CONFLICT' } };
  await form.getByTestId('pur-iv-form-save').click();
  await expect(form.getByTestId('pur-iv-form-reload')).toBeVisible();
  await expect(form.getByTestId('pur-iv-form-quantity-1')).toHaveValue('1');
  await capture(page, '4.21-409-light-zh-Hant');
  await form.getByTestId('pur-iv-form-save').click();
  await expect(page.getByText('採購發票 INV-2028-077 修改已儲存（2 行）。')).toBeVisible();
  await expect(page.getByTestId('pur-invoice-detail')).toContainText('INV-2028-077');
  expect(backend.puts.map(p => p.version)).toEqual(['3', '3']);
  expect(backend.puts[1].body.lines.map((l: any) => [l.lineNumber, l.receiptLineId, l.quantity, l.gross]))
    .toEqual([[1, 502, '2.5', '30.8642'], [2, 501, '1', '1.0553']]);
  expect(backend.saved).toBe(1);
});

test('PUR-INV-UI-E04 a save that times out says the result is unknown and keeps the input; a non-draft invoice cannot be edited', async ({ page, pageErrors }) => {
  pageErrors.allow(/net::ERR_/);
  const backend = await mockBackend(page);
  await page.goto('/pur/purchase-invoices/new');
  const form = page.getByTestId('pur-iv-form');
  await pickOrder(page);
  await form.getByTestId('pur-iv-form-number').fill('INV-2028-002');
  await form.getByTestId('pur-iv-form-date').fill('2028-02-20');
  await form.getByTestId('pur-iv-form-quantity-0').fill('2');
  backend.abortNext = true;
  await form.getByTestId('pur-iv-form-save').click();
  await expect(form.getByTestId('pur-iv-form-error')).toContainText('無法確認採購發票是否已儲存。請先到採購發票列表核對，再決定是否重新儲存。');
  await expect(form.getByTestId('pur-iv-form-error')).not.toContainText('沒有任何變更');
  await expect(form.getByTestId('pur-iv-form-quantity-0')).toHaveValue('2');
  await expect(page).toHaveURL(/\/new$/);
  expect(backend.posts).toHaveLength(1);
  expect(backend.saved).toBe(0);
  await capture(page, '4.20-timeout-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, '4.20-timeout-dark-zh-Hant'); await chooseTheme(page, 'light');

  backend.status = 'Matched';
  await page.goto('/pur/purchase-invoices/77/edit');
  await expect(page.getByTestId('pur-iv-form-not-editable')).toHaveText('此發票狀態為「已比對」。只有草稿發票可以修改，因此這裏不能編輯。');
  await expect(page.getByTestId('pur-iv-form-save')).toHaveCount(0);
  await capture(page, '4.21-not-editable-light-zh-Hant');
});
