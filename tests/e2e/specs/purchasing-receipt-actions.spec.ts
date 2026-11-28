import { mkdir } from 'node:fs/promises';
import type { Page } from '@playwright/test';
import { chooseLanguage, chooseTheme, expect, test } from '../support/fixtures';

/**
 * 介面 4.4 採購收貨送審／刪除（WU-PUR-007e2，REQ_F4114.2.4／2.6）：模擬後端保存狀態，每個操作同時斷言畫面訊息與
 * 後端實際收到／保存的資料（版本、狀態、列表是否仍有該單）。
 */
type Status = 'Draft' | 'PendingApproval' | 'Rejected' | 'Posted';
interface Receipt { status: Status; version: number; deleted: boolean }
interface Backend { receipt: Receipt; zeroStep: boolean; posts: { path: string; body: unknown }[]; deletes: string[];
  next: { status: number; body: object; apply?: (r: Receipt) => void } | null }

async function capture(page: Page, name: string): Promise<void> {
  const directory = '../../tests/qa/PUR/screenshots';
  await mkdir(directory, { recursive: true });
  await expect(page.locator('.ant-spin-spinning')).toHaveCount(0);
  await page.screenshot({ path: `${directory}/4.4-actions-${name}.png`, fullPage: true, animations: 'disabled' });
}

async function mockReceipt(page: Page, status: Status): Promise<Backend> {
  const backend: Backend = { receipt: { status, version: 3, deleted: false }, zeroStep: false, posts: [], deletes: [], next: null };
  const summary = () => ({ id: 1, documentNo: 'GR-2026-1', businessDate: '2026-11-20', purchaseOrderId: 41, purchaseOrderDocumentNo: 'PO-2026-41',
    supplierId: 5, status: backend.receipt.status, currency: 'USD', lineCount: 2, totalQuantity: 12.5, version: backend.receipt.version });
  const detail = () => ({ id: 1, documentNo: 'GR-2026-1', status: backend.receipt.status, version: backend.receipt.version, purchaseOrderId: 41,
    supplierId: 5, currency: 'USD', businessDate: '2026-11-20', lines: [
      { id: 11, lineNumber: 1, purchaseOrderLineId: 71, materialId: 77, quantity: 10.5, warehouseId: 3, unitCost: 31.123456, tracking: [] },
      { id: 12, lineNumber: 2, purchaseOrderLineId: 72, materialId: 78, quantity: 2, warehouseId: 4, unitCost: 5,
        tracking: [{ seqNo: 1, lotNo: null, serialNo: 'SN-0001', quantity: 1, manufactureDate: null, expiryDate: null }] }] });
  await page.route('**/api/v1/pur/purchase-receipts**', async route => {
    const request = route.request();
    const url = new URL(request.url());
    const r = backend.receipt;
    if (request.method() === 'POST' || request.method() === 'DELETE') {
      if (request.method() === 'POST') backend.posts.push({ path: url.pathname, body: request.postDataJSON() });
      else backend.deletes.push(url.search);
      if (backend.next) {
        const reply = backend.next; backend.next = null; reply.apply?.(r);
        return route.fulfill({ status: reply.status, json: reply.body });
      }
      if (request.method() === 'DELETE') { r.deleted = true; return route.fulfill({ status: 204, body: '' }); }
      r.version++;
      r.status = backend.zeroStep ? 'Posted' : 'PendingApproval';
      return route.fulfill({ json: { id: 1, documentNo: 'GR-2026-1', status: r.status, version: r.version,
        approval: { status: backend.zeroStep ? 'Approved' : 'Pending' } } });
    }
    if (/\/purchase-receipts\/1$/.test(url.pathname)) {
      return r.deleted ? route.fulfill({ status: 404, json: { errorCode: 'PUR.RECEIPT.NOT_FOUND' } }) : route.fulfill({ json: detail() });
    }
    const items = r.deleted ? [] : [summary()];
    return route.fulfill({ json: { items, totalCount: items.length, page: 1, pageSize: 20 } });
  });
  return backend;
}
async function openReceipt(page: Page): Promise<void> {
  await page.goto('/pur/purchase-receipts');
  await page.getByRole('button', { name: 'GR-2026-1' }).click();
  await expect(page.getByTestId('pur-receipt-detail')).toBeVisible();
}
const confirmIn = (page: Page, name: string) => page.getByRole('dialog').getByRole('button', { name, exact: true }).click();

test('PUR-RECV-UI-E06 SUBMIT confirms that stock waits for approval; over-receipt and missing lot / serial refuse the whole receipt', async ({ page, pageErrors }) => {
  pageErrors.allow(/Failed to load resource: the server responded with a status of 422/);
  const backend = await mockReceipt(page, 'Draft');
  await openReceipt(page);
  await expect(page.getByTestId('pur-receipt-submit')).toHaveText('送審');
  await expect(page.getByTestId('pur-receipt-delete')).toBeVisible();
  await expect(page.getByTestId('pur-receipt-action-hint')).toHaveCount(0);
  await capture(page, 'draft-light-zh-Hant');
  await chooseTheme(page, 'dark');
  await page.getByTestId('pur-receipt-submit').click();
  await expect(page.getByRole('dialog')).toContainText('GR-2026-1');
  await expect(page.getByRole('dialog')).toContainText('最終核准後才會增加庫存');
  await capture(page, 'submit-confirm-dark-zh-Hant');
  await confirmIn(page, '取消');
  await expect(page.getByRole('dialog')).toHaveCount(0);
  expect(backend.posts).toHaveLength(0);
  await chooseTheme(page, 'light');

  backend.next = { status: 422, body: { errorCode: 'PUR.RECEIPT.QUANTITY_EXCEEDED' } };
  await page.getByTestId('pur-receipt-submit').click();
  await confirmIn(page, '送審');
  await expect(page.getByTestId('pur-receipt-action-error')).toContainText('超過採購單行尚未收貨的數量');
  await expect(page.getByTestId('pur-receipt-detail-status')).toHaveText('草稿');
  expect(backend.receipt.status).toBe('Draft');
  await capture(page, 'submit-exceeded-light-zh-Hant');

  backend.next = { status: 422, body: { errorCode: 'PUR.RECEIPT.TRACKING_REQUIRED', lineNo: 2 } };
  await page.getByTestId('pur-receipt-submit').click();
  await confirmIn(page, '送審');
  await expect(page.getByTestId('pur-receipt-action-error')).toContainText('批號／序號管理的物料');
  await expect(page.getByTestId('pur-receipt-action-line')).toHaveText('收貨行 2');
  expect(backend.receipt).toMatchObject({ status: 'Draft', version: 3 });
  await capture(page, 'submit-tracking-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, 'submit-tracking-dark-zh-Hant');
  await chooseTheme(page, 'light');

  await page.getByTestId('pur-receipt-submit').click();
  await confirmIn(page, '送審');
  await expect(page.getByText('採購收貨單 GR-2026-1 已送審，等待審批；核准前庫存不變。')).toBeVisible();
  // 畫面與保存資料一致：送出的是畫面上的保存版本，重新讀取後的狀態／版本與後端相同。
  expect(backend.posts.at(-1)).toEqual({ path: '/api/v1/pur/purchase-receipts/1/submit', body: { version: 3 } });
  expect(backend.receipt).toMatchObject({ status: 'PendingApproval', version: 4 });
  await expect(page.getByTestId('pur-receipt-detail-status')).toHaveText('待審批');
  await expect(page.getByTestId('pur-receipt-row-1')).toContainText('待審批');
  await expect(page.getByTestId('pur-receipt-stock-hint')).toContainText('最終核准後才會增加庫存');
  await expect(page.getByTestId('pur-receipt-action-hint')).toContainText('等待審批中');
  await expect(page.getByTestId('pur-receipt-submit')).toHaveCount(0);
  await expect(page.getByTestId('pur-receipt-action-error')).toHaveCount(0);
  await capture(page, 'submitted-light-zh-Hant');
  await chooseLanguage(page, 'en');
  await expect(page.getByTestId('pur-receipt-action-hint')).toContainText('Waiting for approval');
  await capture(page, 'submitted-light-en');
});

test('PUR-RECV-UI-E07 a version conflict re-reads the saved receipt; a zero-step flow reports the immediate stock posting', async ({ page, pageErrors }) => {
  pageErrors.allow(/Failed to load resource: the server responded with a status of 409/);
  const backend = await mockReceipt(page, 'Draft');
  await openReceipt(page);
  // Someone else submitted it meanwhile: the server is already PendingApproval v5.
  backend.next = { status: 409, body: { errorCode: 'COMMON.CONCURRENCY.CONFLICT' }, apply: r => { r.status = 'PendingApproval'; r.version = 5; } };
  await page.getByTestId('pur-receipt-submit').click();
  await confirmIn(page, '送審');
  await expect(page.getByTestId('pur-receipt-action-error')).toBeVisible();
  await expect(page.getByTestId('pur-receipt-detail-status')).toHaveText('待審批');
  await expect(page.getByTestId('pur-receipt-detail')).toContainText('5');
  await expect(page.getByTestId('pur-receipt-row-1')).toContainText('待審批');
  expect(backend.receipt).toMatchObject({ status: 'PendingApproval', version: 5 });
  await expect(page.getByTestId('pur-receipt-submit')).toHaveCount(0);
  await capture(page, 'conflict-light-zh-Hant');

  backend.receipt = { status: 'Draft', version: 3, deleted: false };
  backend.zeroStep = true;
  await page.getByTestId('pur-receipt-close').click();
  await page.getByRole('button', { name: 'GR-2026-1' }).click();
  await chooseLanguage(page, 'zh-Hans');
  await page.getByTestId('pur-receipt-submit').click();
  await confirmIn(page, '送审');
  await expect(page.getByText('采购收货单 GR-2026-1 已送审并立即入库（流程没有审批步骤）。')).toBeVisible();
  expect(backend.receipt).toMatchObject({ status: 'Posted', version: 4 });
  await expect(page.getByTestId('pur-receipt-detail-status')).toHaveText('已过账');
  await expect(page.getByTestId('pur-receipt-action-hint')).toHaveText('此收货单已入库过账，不能再修改或删除。');
  await capture(page, 'posted-light-zh-Hans');
  await chooseTheme(page, 'dark'); await capture(page, 'posted-dark-zh-Hans');
});

test('PUR-RECV-UI-E08 a rejected receipt explains why it cannot be resubmitted or deleted; DELETE removes a draft from the saved list', async ({ page }) => {
  const rejected = await mockReceipt(page, 'Rejected');
  await openReceipt(page);
  await expect(page.getByTestId('pur-receipt-submit')).toBeDisabled();
  await expect(page.getByTestId('pur-receipt-delete')).toHaveCount(0);
  await expect(page.getByTestId('pur-receipt-action-hint')).toHaveText('已駁回的收貨單須先修訂並儲存（回到草稿），才可再次送審或刪除。');
  await capture(page, 'rejected-light-zh-Hant');

  rejected.receipt = { status: 'Draft', version: 3, deleted: false };
  await page.getByTestId('pur-receipt-close').click();
  await page.getByRole('button', { name: 'GR-2026-1' }).click();
  await chooseLanguage(page, 'en');
  await page.getByTestId('pur-receipt-delete').click();
  await expect(page.getByRole('dialog')).toContainText('never reused');
  await capture(page, 'delete-confirm-light-en');
  await confirmIn(page, 'Delete');
  await expect(page.getByText('Purchase receipt GR-2026-1 was deleted.')).toBeVisible();
  expect(rejected.deletes).toEqual(['?version=3']);
  expect(rejected.receipt.deleted).toBe(true);
  await expect(page.getByTestId('pur-receipt-detail')).toHaveCount(0);
  await expect(page.getByTestId('pur-receipt-row-1')).toHaveCount(0);
  await expect(page.getByTestId('pur-receipt-table')).toContainText('No purchase receipts yet.');
  await capture(page, 'deleted-light-en');
});
