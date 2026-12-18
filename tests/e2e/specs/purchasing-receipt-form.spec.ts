import { mkdir } from 'node:fs/promises';
import type { Page } from '@playwright/test';
import { chooseLanguage, chooseTheme, expect, test } from '../support/fixtures';

/**
 * 介面 4.5／4.6 採購收貨建立／修訂（WU-PUR-007e3b，REQ_F4114.2.2／2.3）：模擬後端選項與保存，每個情境同時斷言畫面訊息與
 * 後端實際收到／保存的資料（body 精確十進位文字、批號／序號、保存筆數、拒絕時零保存）。
 */
type Status = 'Draft' | 'Rejected' | 'PendingApproval' | 'Posted';
interface Backend { posts: any[]; puts: { version: string | null; body: any }[]; saved: number; status: Status; version: number;
  next: { status: number; body: object } | null; abortNext?: boolean }

const ORDER = { id: 40, documentNo: 'PO-202802-0040', businessDate: '2028-02-01', supplierId: 5, supplierCode: 'SUP5', supplierName: '大同五金',
  currency: 'USD', receivableLineCount: 3 };
const LINES = [
  { id: 301, lineNo: 1, materialId: 7, materialCode: 'ITM7', materialName: '不鏽鋼螺絲', trackingMode: 'None', orderedQuantity: 10,
    postedReceived: 3, pendingReserved: 2.5, availableQuantity: 4.5, unitCost: 3.123456 },
  { id: 302, lineNo: 2, materialId: 8, materialCode: 'ITM8', materialName: '環氧樹脂', trackingMode: 'Lot', orderedQuantity: 5,
    postedReceived: 0, pendingReserved: 0, availableQuantity: 5, unitCost: 20 },
  { id: 303, lineNo: 3, materialId: 9, materialCode: 'ITM9', materialName: '條碼掃描器', trackingMode: 'Serial', orderedQuantity: 2,
    postedReceived: 0, pendingReserved: 0, availableQuantity: 2, unitCost: 120 }];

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
  const detail = () => ({ id: 77, documentNo: 'GR-202802-0077', status: backend.status, version: backend.version, purchaseOrderId: 40,
    supplierId: 5, currency: 'USD', businessDate: '2028-02-29', lines: [
      { id: 11, lineNumber: 1, purchaseOrderLineId: 302, materialId: 8, quantity: 2.5, warehouseId: 8, unitCost: 20,
        tracking: [{ seqNo: 1, lotNo: 'L-2028-01', serialNo: null, quantity: 2.5, manufactureDate: '2028-01-05', expiryDate: '2029-01-05' }] }] });
  await page.route('**/api/v1/pur/purchase-receipts**', async route => {
    const request = route.request();
    const url = new URL(request.url());
    const path = url.pathname;
    if (path.endsWith('/order-options')) return route.fulfill({ json: page1([ORDER]) });
    if (path.endsWith('/order-options/40/lines')) return route.fulfill({ json: { order: ORDER, lines: LINES } });
    if (path.endsWith('/warehouse-options')) return route.fulfill({ json: page1([{ id: 8, code: 'WH-A', name: '台北主倉' }]) });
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
    if (/\/purchase-receipts\/77(\/edit)?$/.test(path)) return route.fulfill({ json: detail() });
    const items = [{ id: 77, documentNo: 'GR-202802-0077', businessDate: '2028-02-29', purchaseOrderId: 40,
      purchaseOrderDocumentNo: ORDER.documentNo, supplierId: 5, status: backend.status, currency: 'USD', lineCount: 1, totalQuantity: 2.5,
      version: backend.version }];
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

test('PUR-RECV-UI-E09 New receipt from the list: choose the order, receive with lots and serials, save one exact draft and open it', async ({ page }) => {
  const backend = await mockBackend(page);
  await page.goto('/pur/purchase-receipts');
  await expect(page.getByTestId('pur-receipt-new')).toHaveText('新增收貨');
  await page.getByTestId('pur-receipt-new').click();
  const form = page.getByTestId('pur-gr-form');
  await expect(form.getByRole('heading', { name: '新增採購收貨' })).toBeVisible();
  await expect(form.getByTestId('pur-gr-form-order-hint')).toHaveText('請先選擇已核准的採購單，以載入可收貨的明細。');
  await expect(form.getByTestId('pur-gr-form-save')).toBeDisabled();
  await capture(page, '4.5-empty-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, '4.5-empty-dark-zh-Hant'); await chooseTheme(page, 'light');

  await pick(page, form.getByTestId('pur-gr-form-order'), 40);
  await expect(form.getByTestId('pur-gr-form-supplier')).toHaveText('SUP5 · 大同五金 · USD');
  await expect(form.getByTestId('pur-gr-form-open-0')).toHaveText('訂購 10 · 已收 3 · 待審 2.5 · 可收 4.5');
  await expect(form.getByTestId('pur-gr-form-cost-0')).toHaveText('單位成本（本位幣）3.123456');
  await form.getByTestId('pur-gr-form-date').fill('2028-02-29');
  await form.getByTestId('pur-gr-form-fill').click();
  await expect(form.getByTestId('pur-gr-form-quantity-0')).toHaveValue('4.5');
  await pick(page, form.getByTestId('pur-gr-form-warehouse-all'), 8);
  await expect(form.getByTestId('pur-gr-form-warehouse-2')).toHaveText('WH-A · 台北主倉');
  await form.getByTestId('pur-gr-form-quantity-0').fill('4.6');
  await expect(form.getByTestId('pur-gr-form-over-0')).toContainText('超過可收數量 4.5');
  await form.getByTestId('pur-gr-form-lot-add-1').click();
  await form.getByTestId('pur-gr-form-lot-1-0').fill('L-2028-02');
  await form.getByTestId('pur-gr-form-lot-qty-1-0').fill('3');
  await form.getByTestId('pur-gr-form-lot-made-1-0').fill('2028-02-01');
  await form.getByTestId('pur-gr-form-serials-2').fill('SN-0001');
  await expect(form.getByTestId('pur-gr-form-capture-1')).toHaveText('批號／序號合計 3／5。草稿可以儲存，但送審時必須等於收貨數量。');
  await capture(page, '4.5-filled-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, '4.5-filled-dark-zh-Hant'); await chooseTheme(page, 'light');
  await chooseLanguage(page, 'en');
  await expect(form.getByRole('heading', { name: 'New purchase receipt' })).toBeVisible();
  await capture(page, '4.5-filled-light-en');
  await chooseLanguage(page, 'zh-Hans');
  await expect(form.getByRole('heading', { name: '新增采购收货' })).toBeVisible();
  await capture(page, '4.5-filled-light-zh-Hans');
  await chooseLanguage(page, 'zh-Hant');

  await form.getByTestId('pur-gr-form-quantity-0').fill('4.5');
  await form.getByTestId('pur-gr-form-serials-2').fill('SN-0001\nSN-0002');
  await form.getByTestId('pur-gr-form-save').click();
  await expect(page.getByText('採購收貨 GR-202802-0077 已儲存為草稿（明細 1 行）。送審並核准前庫存不變。')).toBeVisible();
  await expect(page.getByTestId('pur-receipt-detail')).toContainText('GR-202802-0077');
  expect(backend.posts).toEqual([{ purchaseOrderId: 40, businessDate: '2028-02-29', lines: [
    { lineNumber: 1, purchaseOrderLineId: 301, quantity: '4.5', warehouseId: 8, tracking: [] },
    { lineNumber: 2, purchaseOrderLineId: 302, quantity: '5', warehouseId: 8,
      tracking: [{ lotNo: 'L-2028-02', quantity: '3', manufactureDate: '2028-02-01', expiryDate: null }] },
    { lineNumber: 3, purchaseOrderLineId: 303, quantity: '2', warehouseId: 8,
      tracking: [{ serialNo: 'SN-0001', quantity: '1' }, { serialNo: 'SN-0002', quantity: '1' }] }] }]);
  expect(backend.saved).toBe(1);
  await capture(page, '4.5-success-light-zh-Hant');
});

test('PUR-RECV-UI-E10 validation, a 422 naming a line and a 500 explain why and save nothing', async ({ page, pageErrors }) => {
  pageErrors.allow(/Failed to load resource: the server responded with a status of (422|500)/);
  pageErrors.allowApi5xx(/\/api\/v1\/pur\/purchase-receipts$/, 500);
  const backend = await mockBackend(page);
  await page.goto('/pur/purchase-receipts/new');
  const form = page.getByTestId('pur-gr-form');
  await pick(page, form.getByTestId('pur-gr-form-order'), 40);
  await form.getByTestId('pur-gr-form-quantity-1').fill('2');
  await form.getByTestId('pur-gr-form-quantity-2').fill('1.5');
  await form.getByTestId('pur-gr-form-lot-add-1').click();
  await form.getByTestId('pur-gr-form-lot-1-0').fill('L1');
  await form.getByTestId('pur-gr-form-lot-qty-1-0').fill('3');
  await form.getByTestId('pur-gr-form-save').click();
  await expect(form.getByTestId('pur-gr-form-error')).toContainText('部分欄位需要修正，採購收貨未儲存。');
  await expect(form.getByTestId('pur-gr-form-date-error')).toHaveText('請輸入有效的業務日期。');
  await expect(form.getByTestId('pur-gr-form-warehouse-error-1')).toHaveText('請選擇倉庫。');
  await expect(form.getByTestId('pur-gr-form-tracking-over-1')).toHaveText('批號或序號數量合計超過收貨數量。');
  await expect(form.getByTestId('pur-gr-form-serial-whole-2')).toHaveText('序號管理的物料必須以整數收貨。');
  await expect(form.getByTestId('pur-gr-form-capture-2')).toHaveCount(0);
  expect(backend.posts).toHaveLength(0);
  await capture(page, '4.5-validation-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, '4.5-validation-dark-zh-Hant'); await chooseTheme(page, 'light');

  await form.getByTestId('pur-gr-form-date').fill('2028-02-29');
  await form.getByTestId('pur-gr-form-lot-qty-1-0').fill('2');
  await form.getByTestId('pur-gr-form-quantity-2').fill('');
  await pick(page, form.getByTestId('pur-gr-form-warehouse-all'), 8);
  backend.next = { status: 422, body: { errorCode: 'PUR.RECEIPT.TRACKING_MODE_MISMATCH', lineNo: 1 } };
  await form.getByTestId('pur-gr-form-save').click();
  await expect(form.getByTestId('pur-gr-form-error')).toContainText('批號／序號與物料的追蹤方式不符');
  await expect(form.getByTestId('pur-gr-form-error')).toContainText('問題出在採購單第 2 行（下方已標示）。');
  await expect(form.getByTestId('pur-gr-form-error')).toContainText('採購收貨未儲存，沒有任何變更。');
  await expect(form.getByTestId('pur-gr-form-line-refusal-1')).toBeVisible();
  await expect(form.getByTestId('pur-gr-form-line-1')).toHaveClass(/refused/);
  await expect(form.getByTestId('pur-gr-form-line-0')).not.toHaveClass(/refused/);
  await capture(page, '4.5-422-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, '4.5-422-dark-zh-Hant'); await chooseTheme(page, 'light');

  backend.next = { status: 500, body: { traceId: 'gr-trace-500' } };
  await form.getByTestId('pur-gr-form-save').click();
  await expect(form.getByTestId('pur-gr-form-error')).toContainText('gr-trace-500');
  // 5xx 可能發生在提交之後：不得說「沒有任何變更」，改請用戶先核對列表（ADR-235）。
  await expect(form.getByTestId('pur-gr-form-error')).toContainText('無法確認採購收貨是否已儲存。請先到採購收貨列表核對，再決定是否重新儲存。');
  await expect(form.getByTestId('pur-gr-form-error')).not.toContainText('沒有任何變更');
  await capture(page, '4.5-500-light-zh-Hant');
  expect(backend.posts).toHaveLength(2);
  expect(backend.saved).toBe(0);
});

test('PUR-RECV-UI-E11 Revise a rejected receipt from its detail: saved lot kept, new line numbered after it, 409 offers a reload', async ({ page, pageErrors }) => {
  pageErrors.allow(/Failed to load resource: the server responded with a status of 409/);
  const backend = await mockBackend(page, 'Rejected');
  await page.goto('/pur/purchase-receipts');
  await page.getByRole('button', { name: 'GR-202802-0077' }).click();
  await page.getByTestId('pur-receipt-edit').click();
  const form = page.getByTestId('pur-gr-form');
  await expect(form.getByTestId('pur-gr-form-title')).toHaveText('修改採購收貨 GR-202802-0077');
  await expect(form.getByTestId('pur-gr-form-rejected')).toContainText('儲存修改後會回到草稿');
  await expect(form.getByTestId('pur-gr-form-order-locked')).toHaveText('PO-202802-0040 · 2028-02-01');
  await expect(form.getByTestId('pur-gr-form-quantity-0')).toHaveValue('2.5');
  await expect(form.getByTestId('pur-gr-form-lot-1-0')).toHaveCount(0);
  await expect(form.getByTestId('pur-gr-form-lot-0-0')).toHaveValue('L-2028-01');
  await expect(form.getByTestId('pur-gr-form-lot-expiry-0-0')).toHaveValue('2029-01-05');
  // UX review: the saved warehouse is named, and each lot input has a visible label.
  await expect(form.getByTestId('pur-gr-form-warehouse-0')).toHaveText('WH-A · 台北主倉');
  await expect(form.getByTestId('pur-gr-form-lots-0')).toContainText('批號數量');
  await capture(page, '4.6-rejected-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, '4.6-rejected-dark-zh-Hant'); await chooseTheme(page, 'light');
  await chooseLanguage(page, 'en'); await capture(page, '4.6-rejected-light-en');
  await chooseLanguage(page, 'zh-Hans'); await capture(page, '4.6-rejected-light-zh-Hans'); await chooseLanguage(page, 'zh-Hant');

  await form.getByTestId('pur-gr-form-quantity-1').fill('1');
  await pick(page, form.getByTestId('pur-gr-form-warehouse-1'), 8);
  backend.next = { status: 409, body: { errorCode: 'COMMON.CONCURRENCY.CONFLICT' } };
  await form.getByTestId('pur-gr-form-save').click();
  await expect(form.getByTestId('pur-gr-form-reload')).toBeVisible();
  await expect(form.getByTestId('pur-gr-form-quantity-1')).toHaveValue('1');
  await capture(page, '4.6-409-light-zh-Hant');
  await form.getByTestId('pur-gr-form-save').click();
  await expect(page.getByText('採購收貨 GR-202802-0077 修改已儲存並回到草稿（明細 1 行）。請再次送審。')).toBeVisible();
  await expect(page.getByTestId('pur-receipt-detail-status')).toContainText('草稿');
  expect(backend.puts.map(p => p.version)).toEqual(['3', '3']);
  expect(backend.puts[1].body.lines.map((l: any) => [l.lineNumber, l.purchaseOrderLineId, l.quantity])).toEqual([[1, 302, '2.5'], [2, 301, '1']]);
  expect(backend.puts[1].body.lines[0].tracking).toEqual([{ lotNo: 'L-2028-01', quantity: '2.5', manufactureDate: '2028-01-05', expiryDate: '2029-01-05' }]);
  expect(backend.saved).toBe(1);
});

test('PUR-RECV-UI-E12 a save that times out says the server could not be reached and that the result is unknown; the input is kept', async ({ page, pageErrors }) => {
  pageErrors.allow(/net::ERR_/);
  const backend = await mockBackend(page);
  await page.goto('/pur/purchase-receipts/new');
  const form = page.getByTestId('pur-gr-form');
  await pick(page, form.getByTestId('pur-gr-form-order'), 40);
  await form.getByTestId('pur-gr-form-date').fill('2028-02-29');
  await form.getByTestId('pur-gr-form-quantity-0').fill('2');
  await pick(page, form.getByTestId('pur-gr-form-warehouse-all'), 8);
  backend.abortNext = true;
  await form.getByTestId('pur-gr-form-save').click();
  await expect(form.getByTestId('pur-gr-form-error')).toContainText('無法連線到伺服器');
  await expect(form.getByTestId('pur-gr-form-error')).toContainText('無法確認採購收貨是否已儲存。請先到採購收貨列表核對，再決定是否重新儲存。');
  await expect(form.getByTestId('pur-gr-form-error')).not.toContainText('沒有任何變更');
  await expect(form.getByTestId('pur-gr-form-quantity-0')).toHaveValue('2');
  await expect(page).toHaveURL(/\/new$/);
  expect(backend.posts).toHaveLength(1);
  expect(backend.saved).toBe(0);
  await capture(page, '4.5-timeout-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, '4.5-timeout-dark-zh-Hant');
  await chooseLanguage(page, 'zh-Hans');
  await expect(form.getByTestId('pur-gr-form-error')).toContainText('无法确认采购收货是否已保存');
  await capture(page, '4.5-timeout-dark-zh-Hans');
  await chooseTheme(page, 'light'); await chooseLanguage(page, 'en');
  await expect(form.getByTestId('pur-gr-form-error')).toContainText('Could not confirm whether the purchase receipt was saved.');
  await capture(page, '4.5-timeout-light-en');
});
