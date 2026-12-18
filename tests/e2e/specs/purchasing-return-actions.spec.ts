import { mkdir } from 'node:fs/promises';
import type { Page } from '@playwright/test';
import { chooseLanguage, chooseTheme, expect, test } from '../support/fixtures';

/**
 * 介面 4.16 採購退貨送審／刪除（WU-PUR-007e4，REQ_F4114.7.3）：模擬後端保存狀態，每個操作同時斷言畫面訊息與
 * 後端實際收到／保存的資料（版本、狀態、列表是否仍有該單）。
 */
type Status = 'Draft' | 'PendingApproval' | 'Rejected' | 'Posted';
interface Return { status: Status; version: number; deleted: boolean }
interface Backend { saved: Return; zeroStep: boolean; posts: { path: string; body: unknown }[]; deletes: string[];
  next: { status: number; body: object; apply?: (r: Return) => void } | null }

async function capture(page: Page, name: string): Promise<void> {
  const directory = '../../tests/qa/PUR/screenshots';
  await mkdir(directory, { recursive: true });
  await expect(page.locator('.ant-spin-spinning')).toHaveCount(0);
  await page.screenshot({ path: `${directory}/4.16-actions-${name}.png`, fullPage: true, animations: 'disabled' });
}

async function mockReturn(page: Page, status: Status): Promise<Backend> {
  const backend: Backend = { saved: { status, version: 3, deleted: false }, zeroStep: false, posts: [], deletes: [], next: null };
  const summary = () => ({ id: 1, documentNo: 'PRT-2026-1', businessDate: '2026-11-20', purchaseOrderId: 41, purchaseOrderDocumentNo: 'PO-2026-41',
    supplierId: 5, currency: 'USD', status: backend.saved.status, lineCount: 2, totalQuantity: 3.5,
    returnAmount: backend.saved.status === 'Posted' ? 98.37 : 109.0864, amountEstimated: backend.saved.status !== 'Posted', version: backend.saved.version });
  const posted = () => backend.saved.status === 'Posted';
  const detail = () => ({ id: 1, documentNo: 'PRT-2026-1', status: backend.saved.status, version: backend.saved.version, purchaseOrderId: 41,
    purchaseOrderNo: 'PO-2026-41', supplierId: 5, currency: 'USD', businessDate: '2026-11-20', lines: [
      { id: 11, lineNumber: 1, receiptId: 7, receiptDocumentNo: 'GR-2026-7', receiptLineId: 71, receiptLineNumber: 1, originalMovementId: 900,
        materialId: 77, warehouseId: 3, locationId: null, quantity: 2.5, receiptUnitCost: 31.123456, originalUnitCost: posted() ? 27.5 : null,
        returnableQuantity: 8, tracking: [] },
      { id: 12, lineNumber: 2, receiptId: 7, receiptDocumentNo: 'GR-2026-7', receiptLineId: 72, receiptLineNumber: 2, originalMovementId: 901,
        materialId: 78, warehouseId: 4, locationId: null, quantity: 1, receiptUnitCost: 30.5, originalUnitCost: posted() ? 29.62 : null,
        returnableQuantity: 1, tracking: [{ seqNo: 1, lotNo: null, serialNo: 'SN-0001', quantity: 1 }] }] });
  await page.route('**/api/v1/pur/purchase-returns**', async route => {
    const request = route.request();
    const url = new URL(request.url());
    const r = backend.saved;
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
      return route.fulfill({ json: { id: 1, documentNo: 'PRT-2026-1', status: r.status, version: r.version,
        approval: { status: backend.zeroStep ? 'Approved' : 'Pending' } } });
    }
    if (/\/purchase-returns\/1$/.test(url.pathname)) {
      return r.deleted ? route.fulfill({ status: 404, json: { errorCode: 'PUR.RETURN.NOT_FOUND' } }) : route.fulfill({ json: detail() });
    }
    const items = r.deleted ? [] : [summary()];
    return route.fulfill({ json: { items, totalCount: items.length, page: 1, pageSize: 20 } });
  });
  return backend;
}
async function openReturn(page: Page): Promise<void> {
  await page.goto('/pur/purchase-returns');
  await page.getByRole('button', { name: 'PRT-2026-1' }).click();
  await expect(page.getByTestId('pur-return-detail')).toBeVisible();
}
const confirmIn = (page: Page, name: string) => page.getByRole('dialog').getByRole('button', { name, exact: true }).click();

test('PUR-RET-UI-E06 SUBMIT confirms that stock waits for approval; quantity and invoiced limits name each receipt line and refuse the whole return', async ({ page, pageErrors }) => {
  pageErrors.allow(/Failed to load resource: the server responded with a status of 422/);
  const backend = await mockReturn(page, 'Draft');
  await openReturn(page);
  await expect(page.getByTestId('pur-return-submit')).toHaveText('送審');
  await expect(page.getByTestId('pur-return-delete')).toBeVisible();
  await expect(page.getByTestId('pur-return-action-hint')).toHaveCount(0);
  await capture(page, 'draft-light-zh-Hant');
  await chooseTheme(page, 'dark');
  await page.getByTestId('pur-return-submit').click();
  await expect(page.getByRole('dialog')).toContainText('PRT-2026-1');
  await expect(page.getByRole('dialog')).toContainText('最終核准後才會按原入庫成本出庫');
  await capture(page, 'submit-confirm-dark-zh-Hant');
  await confirmIn(page, '取消');
  await expect(page.getByRole('dialog')).toHaveCount(0);
  expect(backend.posts).toHaveLength(0);
  await chooseTheme(page, 'light');

  backend.next = { status: 422, body: { errorCode: 'PUR.RETURN.QUANTITY_EXCEEDED', lineNo: 2, lineNos: [2],
    receiptLines: [{ receiptLineId: 72, requested: 1, returnable: 0.5 }] } };
  await page.getByTestId('pur-return-submit').click();
  await confirmIn(page, '送審');
  await expect(page.getByTestId('pur-return-action-error')).toContainText('超過收貨行尚可退量');
  await expect(page.getByTestId('pur-return-action-lines')).toHaveText('受影響的退貨行：2（下方已標示）');
  await expect(page.getByTestId('pur-return-action-shortages')).toHaveText('收貨 GR-2026-7 #2：申請 1，尚可退 0.5');
  await expect(page.getByTestId('pur-return-line-2')).toHaveClass(/refused/);
  await expect(page.getByTestId('pur-return-detail-status')).toHaveText('草稿');
  expect(backend.saved.status).toBe('Draft');
  await capture(page, 'submit-exceeded-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, 'submit-exceeded-dark-zh-Hant'); await chooseTheme(page, 'light');

  backend.next = { status: 422, body: { errorCode: 'PUR.RETURN.INVOICED_QUANTITY_EXCEEDED', lineNos: [1],
    receiptLines: [{ receiptLineId: 71, requested: 2.5, returnable: 1, invoicedOrMatched: 7 }] } };
  await page.getByTestId('pur-return-submit').click();
  await confirmIn(page, '送審');
  await expect(page.getByTestId('pur-return-action-error')).toContainText('已開票或已與供應商發票匹配');
  await expect(page.getByTestId('pur-return-action-shortages')).toHaveText('收貨 GR-2026-7 #1：申請 2.5，扣除發票後可退 1（已開票或匹配 7）');
  expect(backend.saved).toMatchObject({ status: 'Draft', version: 3 });
  await capture(page, 'submit-invoiced-light-zh-Hant');

  await page.getByTestId('pur-return-submit').click();
  await confirmIn(page, '送審');
  await expect(page.getByText('採購退貨單 PRT-2026-1 已送審，等待審批；核准前庫存不變。')).toBeVisible();
  // 畫面與保存資料一致：送出的是畫面上的保存版本，重新讀取後的狀態／版本與後端相同。
  expect(backend.posts.at(-1)).toEqual({ path: '/api/v1/pur/purchase-returns/1/submit', body: { version: 3 } });
  expect(backend.saved).toMatchObject({ status: 'PendingApproval', version: 4 });
  await expect(page.getByTestId('pur-return-detail-status')).toHaveText('待審批');
  await expect(page.getByTestId('pur-return-row-1')).toContainText('待審批');
  await expect(page.getByTestId('pur-return-stock-hint')).toContainText('最終核准後才會出庫');
  await expect(page.getByTestId('pur-return-action-hint')).toContainText('等待審批中');
  await expect(page.getByTestId('pur-return-submit')).toHaveCount(0);
  await expect(page.getByTestId('pur-return-action-error')).toHaveCount(0);
  await capture(page, 'submitted-light-zh-Hant');
  await chooseLanguage(page, 'en');
  await expect(page.getByTestId('pur-return-action-hint')).toContainText('Waiting for approval');
  await capture(page, 'submitted-light-en');
});

test('PUR-RET-UI-E07 a version conflict re-reads the saved return; a zero-step flow reports the goods left stock at the original cost', async ({ page, pageErrors }) => {
  pageErrors.allow(/Failed to load resource: the server responded with a status of 409/);
  const backend = await mockReturn(page, 'Draft');
  await openReturn(page);
  // Someone else submitted it meanwhile: the server is already PendingApproval v5.
  backend.next = { status: 409, body: { errorCode: 'COMMON.CONCURRENCY.CONFLICT' }, apply: r => { r.status = 'PendingApproval'; r.version = 5; } };
  await page.getByTestId('pur-return-submit').click();
  await confirmIn(page, '送審');
  await expect(page.getByTestId('pur-return-action-error')).toBeVisible();
  await expect(page.getByTestId('pur-return-detail-status')).toHaveText('待審批');
  await expect(page.getByTestId('pur-return-detail')).toContainText('5');
  await expect(page.getByTestId('pur-return-row-1')).toContainText('待審批');
  expect(backend.saved).toMatchObject({ status: 'PendingApproval', version: 5 });
  await expect(page.getByTestId('pur-return-submit')).toHaveCount(0);
  await capture(page, 'conflict-light-zh-Hant');

  backend.saved = { status: 'Draft', version: 3, deleted: false };
  backend.zeroStep = true;
  await page.getByTestId('pur-return-search').click();
  await page.getByRole('button', { name: 'PRT-2026-1' }).click();
  await chooseLanguage(page, 'zh-Hans');
  await page.getByTestId('pur-return-submit').click();
  await confirmIn(page, '送审');
  await expect(page.getByText('采购退货单 PRT-2026-1 已送审并立即出库（流程没有审批步骤）。')).toBeVisible();
  expect(backend.saved).toMatchObject({ status: 'Posted', version: 4 });
  await expect(page.getByTestId('pur-return-detail-status')).toHaveText('已过账');
  await expect(page.getByTestId('pur-return-line-1')).toContainText('27.5入库原成本');
  await expect(page.getByTestId('pur-return-action-hint')).toHaveText('此退货单已过账，货品已出库，不能再修改或删除。');
  // After a reload the list shows the posted amount at the original cost, no longer an estimate.
  await page.getByTestId('pur-return-search').click();
  await expect(page.getByTestId('pur-return-row-1')).toContainText('98.37');
  await expect(page.getByTestId('pur-return-estimate-1')).toHaveCount(0);
  await capture(page, 'posted-light-zh-Hans');
  await chooseTheme(page, 'dark'); await capture(page, 'posted-dark-zh-Hans');
});

test('PUR-RET-UI-E08 a rejected return explains why it cannot be resubmitted or deleted; DELETE removes a draft from the saved list', async ({ page }) => {
  const backend = await mockReturn(page, 'Rejected');
  await openReturn(page);
  await expect(page.getByTestId('pur-return-submit')).toBeDisabled();
  await expect(page.getByTestId('pur-return-delete')).toHaveCount(0);
  await expect(page.getByTestId('pur-return-action-hint')).toHaveText('已駁回的退貨單須先修訂並儲存（回到草稿），才可再次送審或刪除。');
  await capture(page, 'rejected-light-zh-Hant');

  backend.saved = { status: 'Draft', version: 3, deleted: false };
  await page.getByTestId('pur-return-search').click();
  await page.getByRole('button', { name: 'PRT-2026-1' }).click();
  await chooseLanguage(page, 'en');
  await page.getByTestId('pur-return-delete').click();
  await expect(page.getByRole('dialog')).toContainText('never reused');
  await capture(page, 'delete-confirm-light-en');
  await confirmIn(page, 'Delete');
  await expect(page.getByText('Purchase return PRT-2026-1 was deleted.')).toBeVisible();
  expect(backend.deletes).toEqual(['?version=3']);
  expect(backend.saved.deleted).toBe(true);
  await expect(page.getByTestId('pur-return-detail')).toHaveCount(0);
  await expect(page.getByTestId('pur-return-row-1')).toHaveCount(0);
  await expect(page.getByTestId('pur-return-table')).toContainText('No purchase returns yet.');
  await capture(page, 'deleted-light-en');
});
