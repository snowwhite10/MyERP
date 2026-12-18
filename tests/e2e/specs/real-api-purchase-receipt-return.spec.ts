import { mkdir } from 'node:fs/promises';
import { expect, request, test, type APIRequestContext, type Page } from '@playwright/test';
import { chooseLanguage, chooseTheme } from '../support/fixtures';
import { realApiLogin, type RealApiTokens } from '../support/real-api';
import { companyId, sql } from '../support/real-api-sql';

// WU-PUR-007e6a (PUR-RCV-REAL-001–006): screens 4.4–4.6 receipt and 4.16–4.18 return against the running API, SYS approval
// inbox, INV posting and SQL Server. purchase creates and submits through the forms, manager approves in the SYS inbox
// (one-step PUR.RECEIPT / PUR.RETURN flows set up here and put back afterwards), and every screen result is checked against
// the rows SQL Server saved (PUR documents, PO / receipt line counters, INV movements with the lot).
// Run: & ./tools/scripts/Invoke-RealApiE2E.ps1 -Specs specs/real-api-purchase-receipt-return
const apiUrl = process.env['E2E_API_URL'];
const root = '/api/v1';
const run = Date.now().toString(36).toUpperCase();
const LOT = `L-${run}`;
const ORDERED = 10;
const PRICE = 12.5;
const RECEIVED = 6;
const RETURNED = 2;
const FLOWS = ['PUR.RECEIPT', 'PUR.RETURN'] as const;

type User = 'admin' | 'purchase' | 'manager' | 'viewer';
type FlowStep = { name: string; approverType: string; roleId: number | null; userId: number | null; minAmount: number | null };
type Flow = { id: number; name: string; documentType: string; allowSelfApproval: boolean; isActive: boolean; steps: FlowStep[];
  version: number };
type Doc = { id: number; documentNo: string };

const pad = (n: number) => String(n).padStart(2, '0');
const now = new Date();
const TODAY = `${now.getFullYear()}-${pad(now.getMonth() + 1)}-${pad(now.getDate())}`;

async function json(response: Promise<import('@playwright/test').APIResponse>, status = 200) {
  const r = await response;
  expect(r.status(), await r.text()).toBe(status);
  return r.status() === 204 ? null : r.json();
}

async function capture(page: Page, name: string): Promise<void> {
  const directory = '../../tests/qa/PUR/screenshots';
  await mkdir(directory, { recursive: true });
  await expect(page.locator('.ant-spin-spinning')).toHaveCount(0);
  await page.screenshot({ path: `${directory}/${name}.png`, fullPage: true, animations: 'disabled' });
}

const receiptRow = (documentNo: string) => sql<{ id: number; status: string; version: number; orderId: number }>(
  `SELECT id, status, version, purchase_order_id AS orderId FROM pur_purchase_receipt
   WHERE document_no = '${documentNo}' AND is_deleted = 0`)[0];
const returnRow = (documentNo: string) => sql<{ id: number; status: string; version: number; orderId: number }>(
  `SELECT id, status, version, purchase_order_id AS orderId FROM pur_purchase_return
   WHERE document_no = '${documentNo}' AND is_deleted = 0`)[0];
const orderLine = (orderId: number) => sql<{ pending: string; posted: string }>(
  `SELECT CONVERT(varchar(40), pending_receipt_reserved) AS pending, CONVERT(varchar(40), posted_received) AS posted
   FROM pur_purchase_order_line WHERE purchase_order_id = ${orderId}`)[0]!;
const approval = (type: string, documentId: number) => sql<{ status: string }>(
  `SELECT status FROM sys_approval_instance WHERE document_type = '${type}' AND document_id = ${documentId} ORDER BY id`);
const movements = (itemId: number) => sql<{ sourceType: string; sourceId: number; direction: string; quantity: string; unitCost: string | null;
  warehouseId: number; lotNo: string; lotQuantity: string }>(
  `SELECT m.source_type AS sourceType, m.source_id AS sourceId, m.direction, CONVERT(varchar(40), m.quantity) AS quantity,
   CONVERT(varchar(40), m.unit_cost) AS unitCost, m.warehouse_id AS warehouseId, l.lot_no AS lotNo,
   CONVERT(varchar(40), t.quantity) AS lotQuantity
   FROM inv_stock_movement m JOIN inv_stock_movement_tracking t ON t.movement_id = m.id JOIN inv_lot l ON l.id = t.lot_id
   WHERE m.item_id = ${itemId} ORDER BY m.id`);

test.describe('真實 API 採購收貨 → 審批入庫 → 退貨 → 審批出庫（畫面與 SQL 雙斷言）', () => {
  test.describe.configure({ mode: 'serial' });
  test.skip(!apiUrl, '需要 E2E_API_URL：請用 tools/scripts/Invoke-RealApiE2E.ps1 執行');
  test.setTimeout(180_000);

  const tokens: Partial<Record<User, RealApiTokens>> = {};
  const apis: Partial<Record<User, APIRequestContext>> = {};
  const restore: { flow: Flow | null; created: number | null }[] = [];
  let tw01 = 0;
  let item = { id: 0, code: '' };
  let warehouse = { id: 0, code: '' };
  let order: Doc & { lineId: number } = { id: 0, documentNo: '', lineId: 0 };
  let receipt: Doc = { id: 0, documentNo: '' };
  let purchaseReturn: Doc = { id: 0, documentNo: '' };
  let consoleErrors: string[]; let serverErrors: string[];

  test.beforeAll(async () => {
    test.setTimeout(300_000); // realApiLogin may wait out the login rate-limit window
    tw01 = companyId('TW01');
    for (const [user, password] of [['admin', 'az5911'], ['purchase', 'Demo@2026'], ['manager', 'Demo@2026'],
      ['viewer', 'Demo@2026']] as const) {
      tokens[user] = await realApiLogin(apiUrl!, user, password);
      apis[user] = await request.newContext({ baseURL: apiUrl, extraHTTPHeaders: {
        Authorization: `Bearer ${tokens[user]!.accessToken}`, 'X-Company-Id': String(tw01) } });
    }
    const admin = apis.admin!;
    const purchase = apis.purchase!;

    // One manager step for receipts and returns; afterAll puts each flow back exactly as it was.
    const managerId = sql<{ id: number }>(`SELECT id FROM sys_user WHERE username = 'manager'`)[0]!.id;
    const flows = await json(admin.get(`${root}/sys/approval-flows?pageSize=100`));
    for (const documentType of FLOWS) {
      const input = { name: `E2E ${documentType} ${run}`, allowSelfApproval: false,
        steps: [{ name: 'E2E 主管核准', approverType: 'User', roleId: null, userId: managerId, minAmount: null }] };
      const summary = flows.items.find((flow: Flow) => flow.documentType === documentType);
      if (summary) {
        const existing: Flow = await json(admin.get(`${root}/sys/approval-flows/${summary.id}`));
        await json(admin.put(`${root}/sys/approval-flows/${existing.id}`, { data: { ...input, isActive: true, version: existing.version } }));
        restore.push({ flow: existing, created: null });
      } else {
        const created = await json(admin.post(`${root}/sys/approval-flows`, { data: { ...input, documentType } }), 201);
        restore.push({ flow: null, created: created.id });
      }
    }
    expect(sql(`SELECT id FROM sys_approval_flow WHERE document_type = 'PUR.ORDER' AND is_active = 1`),
      'PUR.ORDER must have no active approval flow so the order is Approved on submit').toEqual([]);

    // A lot-tracked item, its own warehouse and a 5 % input tax: stock and lots stay isolated to this run.
    const uom = await json(admin.post(`${root}/md/uoms`, { data: { code: `E2EPU${run}`, name: `E2E 採購個 ${run}`, decimalPlaces: 0 } }), 201);
    item = await json(admin.post(`${root}/md/items`, { data: { code: `E2EPI${run}`, name: `E2E 批號物料 ${run}`,
      specification: null, baseUomId: uom.id, brandId: null, categoryId: null, trackingMode: 'Lot' } }), 201);
    warehouse = await json(admin.post(`${root}/md/warehouses`, { data: { code: `E2EPW${run}`, name: `E2E 收貨倉 ${run}`,
      address: null, contactName: null, phone: null } }), 201);
    const tax = await json(admin.post(`${root}/md/tax-codes`, { data: { code: `E2EPT${run}`, name: `E2E 進項稅 ${run}`, taxType: 'Input' } }), 201);
    const rate = await json(admin.post(`${root}/md/tax-codes/${tax.id}/rates`, { data: { effectiveFrom: '2020-01-01', effectiveTo: null, ratePercent: 5 } }), 201);
    const supplierId = sql<{ id: number }>(`SELECT TOP 1 id FROM md_supplier WHERE company_id = ${tw01} AND is_deleted = 0
      AND is_active = 1 AND review_status = 'Approved' ORDER BY id`)[0]?.id;
    expect(supplierId, 'TW01 approved supplier: run --seed').toBeTruthy();

    // purchase: an Approved TWD order of 10 × 12.5 (base net 125 → unit cost 12.5).
    const draft = await json(purchase.post(`${root}/pur/purchase-orders`, { data: { supplierId, businessDate: TODAY,
      remark: `E2E 收退貨 ${run}`, lines: [{ lineNo: 1, itemId: item.id, requisitionLineId: null, quantity: ORDERED,
        unitPrice: PRICE, currencyCode: 'TWD', taxRateId: rate.id }] } }), 201);
    const submitted = await json(purchase.post(`${root}/pur/purchase-orders/${draft.id}/submit`, { data: { version: draft.version } }));
    expect(submitted.status, 'the order is Approved on submit').toBe('Approved');
    order = { id: draft.id, documentNo: draft.documentNo, lineId: draft.lines[0].id };
  });

  test.afterAll(async () => {
    const admin = apis.admin;
    try {
      for (const { flow, created } of restore) {
        const id = flow?.id ?? created!;
        const current: Flow = await json(admin!.get(`${root}/sys/approval-flows/${id}`));
        const data = flow
          ? { name: flow.name, allowSelfApproval: flow.allowSelfApproval, isActive: flow.isActive, steps: flow.steps, version: current.version }
          : { name: current.name, allowSelfApproval: current.allowSelfApproval, isActive: false, steps: current.steps, version: current.version };
        await json(admin!.put(`${root}/sys/approval-flows/${id}`, { data }));
      }
    } finally {
      await Promise.all(Object.values(apis).map(api => api?.dispose()));
    }
  });

  test.beforeEach(({ page }) => {
    consoleErrors = []; serverErrors = [];
    page.on('console', message => { if (message.type() === 'error') consoleErrors.push(message.text()); });
    page.on('pageerror', error => consoleErrors.push(error.message));
    page.on('response', response => { if (response.status() >= 500) serverErrors.push(`${response.status()} ${response.url()}`); });
  });

  test.afterEach(async ({ page }) => {
    expect(await page.locator('body').innerText()).not.toMatch(/\b(pur|sys|common|layout|errors)\.[a-z][A-Za-z]+\.[a-z][A-Za-z.]+\b/);
    expect(serverErrors).toEqual([]);
    expect(consoleErrors).toEqual([]);
  });

  async function login(page: Page, user: User): Promise<void> {
    await page.addInitScript(([key, value]) => localStorage.setItem(key, value),
      ['myerp.auth.session', JSON.stringify({ ...tokens[user], username: user })]);
    await page.goto('/');
    await expect(page.getByTestId('layout-username')).toHaveText(user);
    await expect(page.getByTestId('layout-company-select')).toContainText('TW01');
  }

  /** Picks one row of an erp-select dialog after searching for `keyword`. */
  async function pick(page: Page, opener: ReturnType<Page['getByTestId']>, keyword: string, rowId: number): Promise<void> {
    await opener.click();
    await page.getByTestId('erp-select-keyword').fill(keyword);
    await page.getByTestId('erp-select-search').click();
    await page.getByTestId(`erp-select-row-${rowId}`).click();
    await page.getByTestId('erp-select-confirm').click();
    await expect(page.getByTestId('erp-select-dialog')).toHaveCount(0);
  }

  async function openDetail(page: Page, list: '/pur/purchase-receipts' | '/pur/purchase-returns', prefix: 'receipt' | 'return',
    doc: Doc): Promise<void> {
    await page.goto(list);
    await page.getByTestId(`pur-${prefix}-keyword`).fill(doc.documentNo);
    await page.getByTestId(`pur-${prefix}-search`).click();
    await page.getByRole('button', { name: doc.documentNo, exact: true }).click();
    await expect(page.getByTestId(`pur-${prefix}-detail`)).toContainText(doc.documentNo);
  }

  async function approveInInbox(page: Page, documentNo: string, comment: string): Promise<void> {
    await login(page, 'manager');
    await page.goto('/sys/approvals');
    await page.getByTestId('sys-approval-search').fill(documentNo);
    await page.getByTestId('sys-approval-search-button').click();
    await expect(page.getByTestId(`sys-approval-task-${documentNo}`)).toBeVisible();
    await page.getByTestId(`sys-approval-approve-${documentNo}`).click();
    await page.getByTestId('sys-approval-comment').fill(comment);
    await page.locator('.ant-modal-footer .ant-btn-primary').click();
    await expect(page.getByTestId('sys-approval-notice')).toContainText(documentNo);
    await expect(page.getByTestId(`sys-approval-task-${documentNo}`)).toHaveCount(0);
  }

  test('PUR-RCV-REAL-001 4.5 saves a lot receipt draft and 4.4 submits it for approval without touching stock', async ({ page }) => {
    await login(page, 'purchase');
    await page.goto('/pur/purchase-receipts');
    await page.getByTestId('pur-receipt-new').click();
    const form = page.getByTestId('pur-gr-form');
    await pick(page, form.getByTestId('pur-gr-form-order'), order.documentNo, order.id);
    await expect(form.getByTestId('pur-gr-form-open-0')).toHaveText(`訂購 ${ORDERED} · 已收 0 · 待審 0 · 可收 ${ORDERED}`);
    await expect(form.getByTestId('pur-gr-form-cost-0')).toHaveText(`單位成本（本位幣）${PRICE}`);
    await form.getByTestId('pur-gr-form-date').fill(TODAY);
    await form.getByTestId('pur-gr-form-quantity-0').fill(String(RECEIVED));
    await pick(page, form.getByTestId('pur-gr-form-warehouse-0'), warehouse.code, warehouse.id);
    await form.getByTestId('pur-gr-form-lot-add-0').click();
    await form.getByTestId('pur-gr-form-lot-0-0').fill(LOT);
    await form.getByTestId('pur-gr-form-lot-qty-0-0').fill(String(RECEIVED));
    await form.getByTestId('pur-gr-form-lot-made-0-0').fill(TODAY);
    await capture(page, '4.5-real-filled-light-zh-Hant');
    await form.getByTestId('pur-gr-form-save').click();

    const success = page.getByText(/^採購收貨 GR\S+ 已儲存為草稿（明細 1 行）。送審並核准前庫存不變。$/);
    await expect(success).toBeVisible();
    const documentNo = (await success.innerText()).split(' ')[1]!;
    const saved = receiptRow(documentNo)!;
    expect(saved).toMatchObject({ status: 'Draft', orderId: order.id });
    receipt = { id: saved.id, documentNo };
    // Data: one line of exactly 6 at the order's base unit cost, the lot captured, nothing reserved or posted yet.
    expect(sql(`SELECT l.line_no AS [lineNo], CONVERT(varchar(40), l.quantity) AS quantity, CONVERT(varchar(40), l.unit_cost) AS unitCost,
      l.warehouse_id AS warehouseId, l.material_id AS itemId, t.lot_no AS lotNo, CONVERT(varchar(40), t.quantity) AS lotQuantity,
      CONVERT(varchar(10), t.manufacture_date, 23) AS made
      FROM pur_purchase_receipt_line l JOIN pur_purchase_receipt_line_tracking t ON t.line_id = l.id
      WHERE l.purchase_receipt_id = ${saved.id}`)).toEqual([{ lineNo: 1, quantity: '6.000000', unitCost: '12.500000',
      warehouseId: warehouse.id, itemId: item.id, lotNo: LOT, lotQuantity: '6.000000', made: TODAY }]);
    expect(orderLine(order.id)).toEqual({ pending: '0.000000', posted: '0.000000' });
    await expect(page.getByTestId('pur-receipt-detail-status')).toHaveText('草稿');
    await capture(page, '4.4-real-draft-light-zh-Hant');

    await page.getByTestId('pur-receipt-submit').click();
    await expect(page.getByRole('dialog')).toContainText(documentNo);
    await page.getByRole('dialog').getByRole('button', { name: '送審', exact: true }).click();
    await expect(page.getByText(`採購收貨單 ${documentNo} 已送審，等待審批；核准前庫存不變。`)).toBeVisible();
    await expect(page.getByTestId('pur-receipt-detail-status')).toHaveText('待審批');
    await expect(page.getByTestId(`pur-receipt-row-${saved.id}`)).toContainText('待審批');
    await expect(page.getByTestId('pur-receipt-submit')).toHaveCount(0);
    // Data: PendingApproval, the order line reserves 6, a pending SYS instance and still no INV movement.
    expect(receiptRow(documentNo)).toMatchObject({ status: 'PendingApproval', version: saved.version + 1 });
    expect(orderLine(order.id)).toEqual({ pending: '6.000000', posted: '0.000000' });
    expect(approval('PUR.RECEIPT', saved.id).map(a => a.status)).toEqual(['Pending']);
    expect(movements(item.id)).toEqual([]);
    await capture(page, '4.4-real-pending-light-zh-Hant');
    await chooseTheme(page, 'dark'); await capture(page, '4.4-real-pending-dark-zh-Hant'); await chooseTheme(page, 'light');
  });

  test('PUR-RCV-REAL-002 manager approves the receipt in the SYS inbox and INV receives the lot at the saved cost', async ({ page }) => {
    expect(receiptRow(receipt.documentNo)?.status).toBe('PendingApproval');
    await approveInInbox(page, receipt.documentNo, '數量與批號已核對');
    // Data: Posted, the reservation moves to posted, one inbound INV movement of 6 × 12.5 into this warehouse and lot.
    expect(receiptRow(receipt.documentNo)?.status).toBe('Posted');
    expect(approval('PUR.RECEIPT', receipt.id).map(a => a.status)).toEqual(['Approved']);
    expect(orderLine(order.id)).toEqual({ pending: '0.000000', posted: '6.000000' });
    expect(sql(`SELECT CONVERT(varchar(40), posted_received) AS received FROM pur_purchase_receipt_line
      WHERE purchase_receipt_id = ${receipt.id}`)).toEqual([{ received: '6.000000' }]);
    const posted = movements(item.id);
    expect(posted).toHaveLength(1);
    expect(posted[0]).toMatchObject({ sourceType: 'PURCHASE_INBOUND', direction: 'In', sourceId: receipt.id, quantity: '6.000000',
      unitCost: '12.500000', warehouseId: warehouse.id,
      lotNo: LOT, lotQuantity: '6.000000' });
  });

  test('PUR-RCV-REAL-003 4.4 shows the posted receipt with its lot and cost and no further actions, in two languages', async ({ page }) => {
    await login(page, 'purchase');
    await openDetail(page, '/pur/purchase-receipts', 'receipt', receipt);
    await expect(page.getByTestId('pur-receipt-detail-status')).toHaveText('已過帳');
    await expect(page.getByTestId('pur-receipt-line-1')).toContainText(LOT);
    await expect(page.getByTestId('pur-receipt-line-1')).toContainText('12.5');
    // 007e7a/e7b: saved references show code · name from MD, the order line shows the order number.
    await expect(page.getByTestId('pur-receipt-line-1')).toContainText(`E2EPI${run} · E2E 批號物料 ${run}`);
    await expect(page.getByTestId('pur-receipt-line-1')).toContainText(`E2EPW${run} · E2E 收貨倉 ${run}`);
    await expect(page.getByTestId('pur-receipt-line-1')).toContainText(`${order.documentNo} #1`);
    await expect(page.getByTestId('pur-receipt-detail-order')).toHaveText(order.documentNo);
    await expect(page.getByTestId('pur-receipt-detail-supplier')).not.toHaveText(/^#/);
    await expect(page.getByTestId('pur-receipt-action-hint')).toHaveText('此收貨單已入庫過帳，不能再修改或刪除。');
    await expect(page.getByTestId('pur-receipt-submit')).toHaveCount(0);
    await expect(page.getByTestId('pur-receipt-edit')).toHaveCount(0);
    await capture(page, '4.4-real-posted-light-zh-Hant');
    await chooseLanguage(page, 'en');
    await expect(page.getByTestId('pur-receipt-detail-status')).toHaveText('Posted');
    await capture(page, '4.4-real-posted-light-en');
    await chooseLanguage(page, 'zh-Hant');
  });

  test('PUR-RCV-REAL-004 4.17 saves a partial lot return of the posted receipt and 4.16 submits it', async ({ page }) => {
    await login(page, 'purchase');
    await page.goto('/pur/purchase-returns');
    await page.getByTestId('pur-return-new').click();
    const form = page.getByTestId('pur-rt-form');
    await pick(page, form.getByTestId('pur-rt-form-order'), order.documentNo, order.id);
    await expect(form.getByTestId('pur-rt-form-open-0')).toHaveText(`已收 ${RECEIVED} · 已退 0 · 待退 0 · 可退 ${RECEIVED}`);
    await expect(form.getByTestId('pur-rt-form-uninvoiced-0')).toHaveText(`已開票或已比對 0 · 未開票可退 ${RECEIVED}`);
    await expect(form.getByTestId('pur-rt-form-warehouse-0')).toContainText(warehouse.code);
    await expect(form.getByTestId('pur-rt-form-lot-captured-0-0')).toHaveText(String(RECEIVED));
    await form.getByTestId('pur-rt-form-date').fill(TODAY);
    await form.getByTestId('pur-rt-form-quantity-0').fill(String(RETURNED));
    await form.getByTestId('pur-rt-form-lot-qty-0-0').fill(String(RETURNED));
    await capture(page, '4.17-real-filled-light-zh-Hant');
    await form.getByTestId('pur-rt-form-save').click();

    const success = page.getByText(/^採購退貨 \S+ 已儲存為草稿（1 行）。送審並核准前庫存不變。$/);
    await expect(success).toBeVisible();
    const documentNo = (await success.innerText()).split(' ')[1]!;
    const saved = returnRow(documentNo)!;
    expect(saved).toMatchObject({ status: 'Draft', orderId: order.id });
    purchaseReturn = { id: saved.id, documentNo };
    const receiptLineId = sql<{ id: number }>(`SELECT id FROM pur_purchase_receipt_line WHERE purchase_receipt_id = ${receipt.id}`)[0]!.id;
    expect(sql(`SELECT l.receipt_line_id AS receiptLineId, CONVERT(varchar(40), l.quantity) AS quantity, l.warehouse_id AS warehouseId,
      t.lot_no AS lotNo, CONVERT(varchar(40), t.quantity) AS lotQuantity
      FROM pur_purchase_return_line l JOIN pur_purchase_return_line_tracking t ON t.line_id = l.id
      WHERE l.purchase_return_id = ${saved.id}`)).toEqual([{ receiptLineId, quantity: '2.000000', warehouseId: warehouse.id,
      lotNo: LOT, lotQuantity: '2.000000' }]);
    await expect(page.getByTestId('pur-return-detail-status')).toHaveText('草稿');
    await capture(page, '4.16-real-draft-light-zh-Hant');

    await page.getByTestId('pur-return-submit').click();
    await expect(page.getByRole('dialog')).toContainText(documentNo);
    await page.getByRole('dialog').getByRole('button', { name: '送審', exact: true }).click();
    await expect(page.getByText(`採購退貨單 ${documentNo} 已送審，等待審批；核准前庫存不變。`)).toBeVisible();
    await expect(page.getByTestId('pur-return-detail-status')).toHaveText('待審批');
    await expect(page.getByTestId(`pur-return-row-${saved.id}`)).toContainText('待審批');
    // Data: PendingApproval, the receipt line reserves 2 for return, a pending SYS instance and stock unchanged.
    expect(returnRow(documentNo)).toMatchObject({ status: 'PendingApproval', version: saved.version + 1 });
    expect(sql(`SELECT CONVERT(varchar(40), pending_return_reserved) AS pending, CONVERT(varchar(40), posted_returned) AS returned
      FROM pur_purchase_receipt_line WHERE id = ${receiptLineId}`)).toEqual([{ pending: '2.000000', returned: '0.000000' }]);
    expect(approval('PUR.RETURN', saved.id).map(a => a.status)).toEqual(['Pending']);
    expect(movements(item.id)).toHaveLength(1);
    await capture(page, '4.16-real-pending-light-zh-Hant');
  });

  test('PUR-RCV-REAL-005 manager approves the return and INV issues the lot at the original receipt cost', async ({ page }) => {
    await approveInInbox(page, purchaseReturn.documentNo, '退回瑕疵品');
    // Data: Posted, reserve → returned, one outbound INV movement of 2 from the same lot; outbound movements carry no cost
    // (INV values them), the original receipt cost 12.5 is saved on the return line.
    expect(returnRow(purchaseReturn.documentNo)?.status).toBe('Posted');
    expect(approval('PUR.RETURN', purchaseReturn.id).map(a => a.status)).toEqual(['Approved']);
    expect(sql(`SELECT CONVERT(varchar(40), pending_return_reserved) AS pending, CONVERT(varchar(40), posted_returned) AS returned
      FROM pur_purchase_receipt_line WHERE purchase_receipt_id = ${receipt.id}`)).toEqual([{ pending: '0.000000', returned: '2.000000' }]);
    const all = movements(item.id);
    expect(all).toHaveLength(2);
    expect(all[1]).toMatchObject({ sourceType: 'PURCHASE_RETURN', sourceId: purchaseReturn.id, quantity: '2.000000', unitCost: null,
      warehouseId: warehouse.id,
      lotNo: LOT, lotQuantity: '2.000000' });
    expect(all[1]!.direction).toBe('Out');
    expect(sql(`SELECT CONVERT(varchar(40), original_unit_cost) AS cost FROM pur_purchase_return_line
      WHERE purchase_return_id = ${purchaseReturn.id}`)).toEqual([{ cost: '12.500000' }]);
  });

  test('PUR-RCV-REAL-006 4.16 shows the posted return at the original cost and 4.5 offers only the remaining order quantity', async ({ page }) => {
    await login(page, 'purchase');
    await openDetail(page, '/pur/purchase-returns', 'return', purchaseReturn);
    await expect(page.getByTestId('pur-return-detail-status')).toHaveText('已過帳');
    await expect(page.getByTestId('pur-return-line-1')).toContainText(LOT);
    await expect(page.getByTestId('pur-return-line-1')).toContainText(receipt.documentNo);
    await expect(page.getByTestId('pur-return-line-1')).toContainText(`E2EPI${run} · E2E 批號物料 ${run}`);
    await expect(page.getByTestId('pur-return-line-1')).toContainText(`E2EPW${run} · E2E 收貨倉 ${run}`);
    await expect(page.getByTestId('pur-return-detail-supplier')).not.toHaveText(/^#/);
    await expect(page.getByTestId(`pur-return-estimate-${purchaseReturn.id}`)).toHaveCount(0);
    await expect(page.getByTestId(`pur-return-row-${purchaseReturn.id}`)).toContainText('25');
    await expect(page.getByTestId('pur-return-submit')).toHaveCount(0);
    await capture(page, '4.16-real-posted-light-zh-Hant');
    await chooseTheme(page, 'dark'); await capture(page, '4.16-real-posted-dark-zh-Hant'); await chooseTheme(page, 'light');

    // The receipt form no longer offers the received quantity: 4 still open on the order.
    await page.goto('/pur/purchase-receipts/new');
    await pick(page, page.getByTestId('pur-gr-form-order'), order.documentNo, order.id);
    await expect(page.getByTestId('pur-gr-form-open-0')).toHaveText(`訂購 ${ORDERED} · 已收 ${RECEIVED} · 待審 0 · 可收 ${ORDERED - RECEIVED}`);
  });

  test('PUR-RCV-REAL-007 viewer reads receipt and return without create, submit or edit', async ({ page }) => {
    await login(page, 'viewer');
    await openDetail(page, '/pur/purchase-receipts', 'receipt', receipt);
    await expect(page.getByTestId('pur-receipt-detail-status')).toHaveText('已過帳');
    await expect(page.getByTestId('pur-receipt-new')).toHaveCount(0);
    await expect(page.getByTestId('pur-receipt-submit')).toHaveCount(0);
    await openDetail(page, '/pur/purchase-returns', 'return', purchaseReturn);
    await expect(page.getByTestId('pur-return-detail-status')).toHaveText('已過帳');
    await expect(page.getByTestId('pur-return-new')).toHaveCount(0);
    await expect(page.getByTestId('pur-return-submit')).toHaveCount(0);
    await expect(page.getByTestId('pur-return-delete')).toHaveCount(0);
    await capture(page, '4.16-real-viewer-light-zh-Hant');
  });
});
