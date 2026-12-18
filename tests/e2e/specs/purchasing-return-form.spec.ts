import { mkdir } from 'node:fs/promises';
import type { Page } from '@playwright/test';
import { chooseLanguage, chooseTheme, expect, test } from '../support/fixtures';

/**
 * 介面 4.17／4.18 採購退貨建立／修訂（WU-PUR-007e5b，REQ_F4114.7.2）：模擬後端選項與保存，每個情境同時斷言畫面訊息與
 * 後端實際收到／保存的資料（body 精確十進位文字、批號／序號選取、出庫倉、保存筆數、拒絕時零保存）。
 */
type Status = 'Draft' | 'Rejected' | 'PendingApproval' | 'Posted';
interface Backend { posts: any[]; puts: { version: string | null; body: any }[]; saved: number; status: Status; version: number;
  next: { status: number; body: object } | null; abortNext?: boolean }

const ORDER = { id: 40, documentNo: 'PO-202802-0040', businessDate: '2028-02-01', supplierId: 5, supplierCode: 'SUP5', supplierName: '大同五金',
  currency: 'USD', returnableLineCount: 3 };
const source = { receiptId: 90, receiptDocumentNo: 'GR-202802-0090', receiptDate: '2028-02-10', warehouseId: 8, warehouseCode: 'WH-A',
  warehouseName: '台北主倉' };
const LINES = [
  { ...source, receiptLineId: 501, receiptLineNumber: 1, materialId: 7, materialCode: 'ITM7', materialName: '不鏽鋼螺絲', trackingMode: 'None',
    receivedQuantity: 10, postedReturned: 2, pendingReturnReserved: 1.5, invoicedOrMatched: 3.5, returnableQuantity: 6.5,
    uninvoicedReturnable: 3, unitCost: 3.123456, tracking: [] },
  { ...source, receiptLineId: 502, receiptLineNumber: 2, materialId: 8, materialCode: 'ITM8', materialName: '環氧樹脂', trackingMode: 'Lot',
    receivedQuantity: 5, postedReturned: 0, pendingReturnReserved: 0, invoicedOrMatched: 0, returnableQuantity: 5, uninvoicedReturnable: 5,
    unitCost: 20, tracking: [{ seqNo: 1, lotNo: 'L-2028-01', serialNo: null, quantity: 3 }, { seqNo: 2, lotNo: 'L-2028-02', serialNo: null, quantity: 2 }] },
  { ...source, receiptLineId: 503, receiptLineNumber: 3, materialId: 9, materialCode: 'ITM9', materialName: '條碼掃描器', trackingMode: 'Serial',
    receivedQuantity: 2, postedReturned: 0, pendingReturnReserved: 0, invoicedOrMatched: 0, returnableQuantity: 2, uninvoicedReturnable: 2,
    unitCost: 120, tracking: [{ seqNo: 1, lotNo: null, serialNo: 'SN-0001', quantity: 1 }, { seqNo: 2, lotNo: null, serialNo: 'SN-0002', quantity: 1 }] }];

async function capture(page: Page, name: string): Promise<void> {
  const directory = '../../tests/qa/PUR/screenshots';
  await mkdir(directory, { recursive: true });
  await expect(page.getByTestId('erp-select-dialog')).toHaveCount(0);
  await expect(page.locator('.ant-spin-spinning')).toHaveCount(0);
  await expect(page.locator('.cdk-overlay-backdrop-showing')).toHaveCount(0);
  await page.waitForTimeout(250);
  await page.screenshot({ path: `${directory}/${name}.png`, fullPage: true, animations: 'disabled' });
}

async function mockBackend(page: Page, status: Status = 'Rejected'): Promise<Backend> {
  const backend: Backend = { posts: [], puts: [], saved: 0, status, version: 3, next: null };
  const page1 = (items: object[]) => ({ items, totalCount: items.length, page: 1, pageSize: 10 });
  const detail = () => ({ id: 77, documentNo: 'PRT-202802-0077', status: backend.status, version: backend.version, purchaseOrderId: 40,
    purchaseOrderNo: ORDER.documentNo, supplierId: 5, currency: 'USD', businessDate: '2028-02-29', lines: [
      { id: 11, lineNumber: 1, receiptId: 90, receiptDocumentNo: source.receiptDocumentNo, receiptLineId: 502, receiptLineNumber: 2,
        originalMovementId: 900, materialId: 8, warehouseId: 8, locationId: null, quantity: 2.5, receiptUnitCost: 20, originalUnitCost: null,
        returnableQuantity: 5, tracking: [{ seqNo: 1, lotNo: 'L-2028-01', serialNo: null, quantity: 2.5 }] }] });
  await page.route('**/api/v1/pur/purchase-returns**', async route => {
    const request = route.request();
    const url = new URL(request.url());
    const path = url.pathname;
    if (path.endsWith('/order-options')) return route.fulfill({ json: page1([ORDER]) });
    if (path.endsWith('/order-options/40/lines')) return route.fulfill({ json: { order: ORDER, lines: LINES } });
    if (path.endsWith('/warehouse-options')) return route.fulfill({ json: page1([{ id: 8, code: 'WH-A', name: '台北主倉' }, { id: 12, code: 'WH-B', name: '桃園備品倉' }]) });
    const reply = () => { const r = backend.next; backend.next = null; return r; };
    if (request.method() === 'POST') {
      backend.posts.push(request.postDataJSON());
      if (backend.abortNext) { backend.abortNext = false; return route.abort('timedout'); }
      const r = reply(); if (r) return route.fulfill({ status: r.status, json: r.body });
      backend.saved++; backend.status = 'Draft'; backend.version = 1;
      return route.fulfill({ status: 201, json: detail() });
    }
    if (request.method() === 'PUT') {
      backend.puts.push({ version: url.searchParams.get('version'), body: request.postDataJSON() });
      const r = reply(); if (r) return route.fulfill({ status: r.status, json: r.body });
      backend.saved++; backend.status = 'Draft'; backend.version++;
      return route.fulfill({ json: detail() });
    }
    if (/\/purchase-returns\/77(\/edit)?$/.test(path)) return route.fulfill({ json: detail() });
    const items = [{ id: 77, documentNo: 'PRT-202802-0077', businessDate: '2028-02-29', purchaseOrderId: 40,
      purchaseOrderDocumentNo: ORDER.documentNo, supplierId: 5, status: backend.status, currency: 'USD', lineCount: 1, totalQuantity: 2.5,
      returnAmount: 50, amountEstimated: true, version: backend.version }];
    return route.fulfill({ json: { items, totalCount: items.length, page: 1, pageSize: 20 } });
  });
  return backend;
}

async function pick(page: Page, opener: ReturnType<Page['getByTestId']>, rowId: number): Promise<void> {
  await opener.click();
  await page.getByTestId(`erp-select-row-${rowId}`).click();
  await page.getByTestId('erp-select-confirm').click();
  await expect(page.getByTestId('erp-select-dialog')).toHaveCount(0);
}

test('PUR-RET-UI-E09 New return from the list: choose the order, return with picked lots and serials, save one exact draft and open it', async ({ page }) => {
  const backend = await mockBackend(page);
  await page.goto('/pur/purchase-returns');
  await expect(page.getByTestId('pur-return-new')).toHaveText('新增退貨');
  await page.getByTestId('pur-return-new').click();
  const form = page.getByTestId('pur-rt-form');
  await expect(form.getByRole('heading', { name: '新增採購退貨' })).toBeVisible();
  await expect(form.getByTestId('pur-rt-form-order-hint')).toHaveText('請先選擇有已過帳收貨的採購單，以載入可退的收貨行。');
  await expect(form.getByTestId('pur-rt-form-save')).toBeDisabled();
  await capture(page, '4.17-empty-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, '4.17-empty-dark-zh-Hant'); await chooseTheme(page, 'light');

  await pick(page, form.getByTestId('pur-rt-form-order'), 40);
  await expect(form.getByTestId('pur-rt-form-supplier')).toHaveText('SUP5 · 大同五金 · USD');
  await expect(form.getByTestId('pur-rt-form-open-0')).toHaveText('已收 10 · 已退 2 · 待退 1.5 · 可退 6.5');
  await expect(form.getByTestId('pur-rt-form-uninvoiced-0')).toHaveText('已開票或已比對 3.5 · 未開票可退 3');
  await expect(form.getByTestId('pur-rt-form-warehouse-0')).toHaveText('收貨倉庫：WH-A · 台北主倉');
  await form.getByTestId('pur-rt-form-date').fill('2028-02-29');
  await form.getByTestId('pur-rt-form-quantity-0').fill('3.5');
  await expect(form.getByTestId('pur-rt-form-over-invoiced-0')).toContainText('超過未開票數量（3）');
  await pick(page, form.getByTestId('pur-rt-form-warehouse-0'), 12);
  await expect(form.getByTestId('pur-rt-form-warehouse-0')).toHaveText('WH-B · 桃園備品倉');
  await form.getByTestId('pur-rt-form-quantity-1').fill('3');
  await form.getByTestId('pur-rt-form-lot-qty-1-0').fill('1');
  // UX review: each lot quantity keeps a visible column label after it is filled; a clipped warehouse label has a tooltip.
  await expect(form.getByTestId('pur-rt-form-lots-1')).toContainText('收貨數量');
  await expect(form.getByTestId('pur-rt-form-lots-1')).toContainText('退貨數量');
  await expect(form.getByTestId('pur-rt-form-lot-captured-1-0')).toHaveText('3');
  await expect(form.getByTestId('pur-rt-form-warehouse-1')).toHaveAttribute('title', '收貨倉庫：WH-A · 台北主倉');
  await expect(form.getByTestId('pur-rt-form-capture-1')).toHaveText('批號／序號合計 1，數量為 3。草稿可以儲存，但送審時兩者必須相等。');
  await form.getByTestId('pur-rt-form-quantity-2').fill('1');
  await form.getByTestId('pur-rt-form-serial-2-1').check();
  await capture(page, '4.17-filled-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, '4.17-filled-dark-zh-Hant'); await chooseTheme(page, 'light');
  await chooseLanguage(page, 'en');
  await expect(form.getByRole('heading', { name: 'New purchase return' })).toBeVisible();
  await capture(page, '4.17-filled-light-en');
  await chooseLanguage(page, 'zh-Hans');
  await expect(form.getByRole('heading', { name: '新增采购退货' })).toBeVisible();
  await capture(page, '4.17-filled-light-zh-Hans');
  await chooseLanguage(page, 'zh-Hant');

  await form.getByTestId('pur-rt-form-quantity-0').fill('3');
  await form.getByTestId('pur-rt-form-lot-qty-1-1').fill('2');
  await form.getByTestId('pur-rt-form-save').click();
  await expect(page.getByText('採購退貨 PRT-202802-0077 已儲存為草稿（1 行）。送審並核准前庫存不變。')).toBeVisible();
  await expect(page.getByTestId('pur-return-detail')).toContainText('PRT-202802-0077');
  expect(backend.posts).toEqual([{ purchaseOrderId: 40, businessDate: '2028-02-29', lines: [
    { lineNumber: 1, receiptLineId: 501, quantity: '3', warehouseId: 12, tracking: [] },
    { lineNumber: 2, receiptLineId: 502, quantity: '3', warehouseId: null,
      tracking: [{ lotNo: 'L-2028-01', quantity: '1' }, { lotNo: 'L-2028-02', quantity: '2' }] },
    { lineNumber: 3, receiptLineId: 503, quantity: '1', warehouseId: null, tracking: [{ serialNo: 'SN-0002', quantity: '1' }] }] }]);
  expect(backend.saved).toBe(1);
  await capture(page, '4.17-success-light-zh-Hant');
});

test('PUR-RET-UI-E10 validation, a quantity refusal naming the receipt line and a 500 explain why and save nothing', async ({ page, pageErrors }) => {
  pageErrors.allow(/Failed to load resource: the server responded with a status of (422|500)/);
  pageErrors.allowApi5xx(/\/api\/v1\/pur\/purchase-returns$/, 500);
  const backend = await mockBackend(page);
  await page.goto('/pur/purchase-returns/new');
  const form = page.getByTestId('pur-rt-form');
  await pick(page, form.getByTestId('pur-rt-form-order'), 40);
  await form.getByTestId('pur-rt-form-quantity-0').fill('6.500001');
  await form.getByTestId('pur-rt-form-quantity-1').fill('2');
  await form.getByTestId('pur-rt-form-lot-qty-1-1').fill('2.5');
  await form.getByTestId('pur-rt-form-quantity-2').fill('1');
  await form.getByTestId('pur-rt-form-serial-2-0').check();
  await form.getByTestId('pur-rt-form-serial-2-1').check();
  await form.getByTestId('pur-rt-form-save').click();
  await expect(form.getByTestId('pur-rt-form-error')).toContainText('部分欄位需要修正，採購退貨未儲存。');
  await expect(form.getByTestId('pur-rt-form-date-error')).toHaveText('請輸入有效的業務日期。');
  await expect(form.getByTestId('pur-rt-form-over-0')).toHaveText('超過可退數量 6.5。儲存會被拒絕，請減少數量。');
  await expect(form.getByTestId('pur-rt-form-lot-over-1-1')).toHaveText('超過此批號收貨的 2。');
  await expect(form.getByTestId('pur-rt-form-tracking-over-2')).toHaveText('批號或序號數量合計超過退貨數量。');
  expect(backend.posts).toHaveLength(0);
  await capture(page, '4.17-validation-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, '4.17-validation-dark-zh-Hant'); await chooseTheme(page, 'light');

  await form.getByTestId('pur-rt-form-date').fill('2028-02-29');
  await form.getByTestId('pur-rt-form-quantity-0').fill('6');
  await form.getByTestId('pur-rt-form-lot-qty-1-1').fill('2');
  await form.getByTestId('pur-rt-form-serial-2-1').uncheck();
  backend.next = { status: 422, body: { errorCode: 'PUR.RETURN.QUANTITY_EXCEEDED', lineNos: [1],
    receiptLines: [{ receiptLineId: 501, requested: 6, returnable: 5.999999 }] } };
  await form.getByTestId('pur-rt-form-save').click();
  await expect(form.getByTestId('pur-rt-form-error')).toContainText('有明細的退貨數量超過收貨行尚可退數量');
  await expect(form.getByTestId('pur-rt-form-error')).toContainText('收貨行 GR-202802-0090-1 有問題（已在下方標示）。');
  await expect(form.getByTestId('pur-rt-form-error')).toContainText('採購退貨未儲存，沒有任何變更。');
  await expect(form.getByTestId('pur-rt-form-shortage-0')).toHaveText('申請 6，但只剩 5.999999 可退。');
  await expect(form.getByTestId('pur-rt-form-line-0')).toHaveClass(/refused/);
  await expect(form.getByTestId('pur-rt-form-line-1')).not.toHaveClass(/refused/);
  await capture(page, '4.17-422-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, '4.17-422-dark-zh-Hant'); await chooseTheme(page, 'light');

  backend.next = { status: 500, body: { traceId: 'rt-trace-500' } };
  await form.getByTestId('pur-rt-form-save').click();
  await expect(form.getByTestId('pur-rt-form-error')).toContainText('rt-trace-500');
  // 5xx 可能發生在提交之後：不得說「沒有任何變更」，改請用戶先核對列表（ADR-235）。
  await expect(form.getByTestId('pur-rt-form-error')).toContainText('無法確認採購退貨是否已儲存。請先到採購退貨列表核對，再決定是否重新儲存。');
  await expect(form.getByTestId('pur-rt-form-error')).not.toContainText('沒有任何變更');
  await capture(page, '4.17-500-light-zh-Hant');
  expect(backend.posts).toHaveLength(2);
  expect(backend.saved).toBe(0);
});

test('PUR-RET-UI-E11 Revise a rejected return from its detail: saved lot pick kept, new line numbered after it, 409 offers a reload', async ({ page, pageErrors }) => {
  pageErrors.allow(/Failed to load resource: the server responded with a status of 409/);
  const backend = await mockBackend(page, 'Rejected');
  await page.goto('/pur/purchase-returns');
  await page.getByRole('button', { name: 'PRT-202802-0077' }).click();
  await page.getByTestId('pur-return-edit').click();
  const form = page.getByTestId('pur-rt-form');
  await expect(form.getByTestId('pur-rt-form-title')).toHaveText('修改採購退貨 PRT-202802-0077');
  await expect(form.getByTestId('pur-rt-form-rejected')).toContainText('儲存修改後會回到草稿');
  await expect(form.getByTestId('pur-rt-form-order-locked')).toHaveText('PO-202802-0040 · 2028-02-01');
  await expect(form.getByTestId('pur-rt-form-quantity-0')).toHaveValue('2.5');
  await expect(form.getByTestId('pur-rt-form-lot-qty-0-0')).toHaveValue('2.5');
  await expect(form.getByTestId('pur-rt-form-lot-qty-0-1')).toHaveValue('');
  await expect(form.getByTestId('pur-rt-form-warehouse-0')).toHaveText('收貨倉庫：WH-A · 台北主倉');
  await capture(page, '4.18-rejected-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, '4.18-rejected-dark-zh-Hant'); await chooseTheme(page, 'light');
  await chooseLanguage(page, 'en'); await capture(page, '4.18-rejected-light-en');
  await chooseLanguage(page, 'zh-Hans'); await capture(page, '4.18-rejected-light-zh-Hans'); await chooseLanguage(page, 'zh-Hant');

  await form.getByTestId('pur-rt-form-quantity-1').fill('1');
  backend.next = { status: 409, body: { errorCode: 'COMMON.CONCURRENCY.CONFLICT' } };
  await form.getByTestId('pur-rt-form-save').click();
  await expect(form.getByTestId('pur-rt-form-reload')).toBeVisible();
  await expect(form.getByTestId('pur-rt-form-quantity-1')).toHaveValue('1');
  await capture(page, '4.18-409-light-zh-Hant');
  await form.getByTestId('pur-rt-form-save').click();
  await expect(page.getByText('採購退貨 PRT-202802-0077 修改已儲存並回到草稿（1 行）。請再次送審。')).toBeVisible();
  await expect(page.getByTestId('pur-return-detail-status')).toContainText('草稿');
  expect(backend.puts.map(p => p.version)).toEqual(['3', '3']);
  expect(backend.puts[1].body.lines.map((l: any) => [l.lineNumber, l.receiptLineId, l.quantity, l.warehouseId])).toEqual([[1, 502, '2.5', null], [2, 501, '1', null]]);
  expect(backend.puts[1].body.lines[0].tracking).toEqual([{ lotNo: 'L-2028-01', quantity: '2.5' }]);
  expect(backend.saved).toBe(1);
});

test('PUR-RET-UI-E12 a save that times out says the server could not be reached and that the result is unknown; the input is kept', async ({ page, pageErrors }) => {
  pageErrors.allow(/net::ERR_/);
  const backend = await mockBackend(page);
  await page.goto('/pur/purchase-returns/new');
  const form = page.getByTestId('pur-rt-form');
  await pick(page, form.getByTestId('pur-rt-form-order'), 40);
  await form.getByTestId('pur-rt-form-date').fill('2028-02-29');
  await form.getByTestId('pur-rt-form-quantity-0').fill('2');
  backend.abortNext = true;
  await form.getByTestId('pur-rt-form-save').click();
  await expect(form.getByTestId('pur-rt-form-error')).toContainText('無法連線到伺服器');
  await expect(form.getByTestId('pur-rt-form-error')).toContainText('無法確認採購退貨是否已儲存。請先到採購退貨列表核對，再決定是否重新儲存。');
  await expect(form.getByTestId('pur-rt-form-error')).not.toContainText('沒有任何變更');
  await expect(form.getByTestId('pur-rt-form-quantity-0')).toHaveValue('2');
  await expect(page).toHaveURL(/\/new$/);
  expect(backend.posts).toHaveLength(1);
  expect(backend.saved).toBe(0);
  await capture(page, '4.17-timeout-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, '4.17-timeout-dark-zh-Hant');
  await chooseLanguage(page, 'zh-Hans');
  await expect(form.getByTestId('pur-rt-form-error')).toContainText('无法确认采购退货是否已保存');
  await capture(page, '4.17-timeout-dark-zh-Hans');
  await chooseTheme(page, 'light'); await chooseLanguage(page, 'en');
  await expect(form.getByTestId('pur-rt-form-error')).toContainText('Could not confirm whether the purchase return was saved.');
  await capture(page, '4.17-timeout-light-en');
});
