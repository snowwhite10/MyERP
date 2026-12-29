import { expect, request, test, type APIRequestContext, type APIResponse, type Page } from '@playwright/test';
import { realApiLogin, type RealApiTokens } from '../support/real-api';
import { companyId, sql } from '../support/real-api-sql';

// WU-SD-DOC-ACTIONS-UI and WU-MD-USAGE-GUARD (SD-DOC-ACT-REAL-001–004, ADR-309): the quotation, order and RFQ lifecycle
// buttons against the running API and SQL Server, and MD's refusal to delete the customer, supplier, tax rate and tax
// code those documents use. Every step checks the screen and the row SQL Server saved.
// Arrange through the MD APIs, never SQL writes. The approval flows used here are switched off when active, so a submit is
// approved in the same request (ADR-144), and put back as they were in afterAll.
// Run: & ./tools/scripts/Invoke-RealApiE2E.ps1 -Specs specs/real-api-document-actions.spec
const apiUrl = process.env['E2E_API_URL'];
const root = '/api/v1';
const FLOWS = ['SAL.QUOTATION', 'SAL.ORDER', 'MD.CUSTOMER', 'MD.SUPPLIER'];
type Flow = { id: number; name: string; documentType: string; allowSelfApproval: boolean; isActive: boolean; steps: unknown[]; version: number };
type Row = { status: string; isDeleted: number; version: number };

const pad = (n: number) => String(n).padStart(2, '0');
const inDays = (days: number) => { const d = new Date(); d.setDate(d.getDate() + days); return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`; };
const row = (table: 'sal_quotation' | 'sal_order' | 'pur_rfq', id: number) => sql<Row>(`SELECT status,
  CONVERT(int, is_deleted) AS isDeleted, version FROM ${table} WHERE id = ${id}`)[0];
const deleted = (table: 'md_customer' | 'md_supplier' | 'md_tax_code' | 'md_tax_rate', id: number) => sql<{ isDeleted: number }>(
  `SELECT CONVERT(int, is_deleted) AS isDeleted FROM ${table} WHERE id = ${id}`)[0]!.isDeleted;
async function json(response: Promise<APIResponse>, status = 200): Promise<any> {
  const value = await response;
  expect(value.status(), await value.text()).toBe(status);
  return value.status() === 204 ? null : value.json();
}

test.describe('真實 API 單據按鈕與主檔刪除保護', () => {
  test.describe.configure({ mode: 'serial' });
  test.skip(!apiUrl, '需要 E2E_API_URL：請用 tools/scripts/Invoke-RealApiE2E.ps1 執行');
  test.setTimeout(120_000);
  const run = `${Date.now() % 1_000_000_000}${Math.floor(Math.random() * 100)}`;
  const suspended: Flow[] = [];
  let tokens: RealApiTokens, api: APIRequestContext;
  let customer: any, supplier: any, item: any, tax: any, rate: any;

  const line = () => ({ lineNo: 1, itemId: item.id, quantity: 2, unitPrice: 100, discountRate: 0, currencyCode: 'TWD',
    taxRateId: rate.id, overrideReason: `E2E ${run}` });
  const newQuotation = () => json(api.post(`${root}/sal/quotations`, { data: { customerId: customer.id, businessDate: inDays(0),
    expiryDate: inDays(30), remark: null, lines: [line()] } }), 201);
  const newOrder = () => json(api.post(`${root}/sal/orders`, { data: { customerId: customer.id, businessDate: inDays(0),
    currencyCode: 'TWD', remark: null, lines: [line()] } }), 201);
  const refuse = async (path: string, code: string) => expect((await json(api.delete(root + path), 409)).errorCode).toBe(code);

  test.beforeAll(async () => {
    test.setTimeout(300_000); // realApiLogin may wait out the login rate-limit window
    const tw01 = companyId('TW01');
    tokens = await realApiLogin(apiUrl!, 'admin', 'az5911');
    api = await request.newContext({ baseURL: apiUrl, extraHTTPHeaders: {
      Authorization: `Bearer ${tokens.accessToken}`, 'X-Company-Id': String(tw01) } });
    const flows = await json(api.get(`${root}/sys/approval-flows?pageSize=100`));
    for (const summary of flows.items.filter((x: Flow) => FLOWS.includes(x.documentType) && x.isActive)) {
      const flow: Flow = await json(api.get(`${root}/sys/approval-flows/${summary.id}`));
      await json(api.put(`${root}/sys/approval-flows/${flow.id}`, { data: { name: flow.name,
        allowSelfApproval: flow.allowSelfApproval, isActive: false, steps: flow.steps, version: flow.version } }));
      suspended.push(flow);
    }
    const uom = await json(api.post(`${root}/md/uoms`, { data: { code: `E2EDU${run}`, name: `E2E ${run}`, decimalPlaces: 0 } }), 201);
    item = await json(api.post(`${root}/md/items`, { data: { code: `E2EDP${run}`, name: `E2E 單據物料 ${run}`,
      specification: null, baseUomId: uom.id, brandId: null, categoryId: null } }), 201);
    tax = await json(api.post(`${root}/md/tax-codes`, { data: { code: `E2EDT${run}`, name: `E2E 稅 ${run}`, taxType: 'Output' } }), 201);
    rate = await json(api.post(`${root}/md/tax-codes/${tax.id}/rates`, { data: { effectiveFrom: '2020-01-01', effectiveTo: null, ratePercent: 5 } }), 201);
    const partner = async (kind: 'customers' | 'suppliers', code: string) => {
      const created = await json(api.post(`${root}/md/${kind}`, { data: { code, name: `E2E 單據對象 ${run}`,
        categoryId: null, defaultPaymentTermId: null, defaultSettlementMethodId: null } }), 201);
      await json(api.post(`${root}/md/${kind}/${created.id}/submit`, { data: { version: created.version } }));
      const saved = await json(api.get(`${root}/md/${kind}?keyword=${code}`));
      expect(saved.items[0].reviewStatus).toBe('Approved');
      return saved.items[0];
    };
    customer = await partner('customers', `E2EDC${run}`);
    supplier = await partner('suppliers', `E2EDS${run}`);
    await json(api.post(`${root}/ar/credit-limits`, { data: { customerId: customer.id, effectiveFrom: inDays(-1),
      effectiveTo: inDays(30), amount: 1_000_000 } }), 201);
  });

  test.afterAll(async () => {
    try {
      for (const flow of suspended) {
        const current: Flow = await json(api.get(`${root}/sys/approval-flows/${flow.id}`));
        await json(api.put(`${root}/sys/approval-flows/${flow.id}`, { data: { name: flow.name,
          allowSelfApproval: flow.allowSelfApproval, isActive: flow.isActive, steps: flow.steps, version: current.version } }));
      }
    } finally { await api?.dispose(); }
  });

  test.beforeEach(async ({ page }) => {
    await page.addInitScript(([key, value]) => localStorage.setItem(key, value),
      ['myerp.auth.session', JSON.stringify({ ...tokens, username: 'admin' })]);
    await page.goto('/');
    await expect(page.getByTestId('layout-company-select')).toContainText('TW01');
  });
  const press = async (page: Page, id: string) => { await page.getByTestId(id).click(); await page.getByTestId('erp-message-ok').click(); };

  test('SD-DOC-ACT-REAL-001 quotation submit and void change the saved status; a draft is deleted', async ({ page }) => {
    const quotation = await newQuotation(), draft = await newQuotation();
    const open = async (saved: any) => {
      await page.goto(`/sal/quotations?keyword=${saved.documentNo}`);
      await page.getByTestId(`sd-quote-row-${saved.id}`).getByRole('button').click();
    };
    await open(quotation);
    await press(page, 'sd-quotation-submit');
    await expect(page.getByTestId('sd-quote-action-notice')).toContainText(quotation.documentNo);
    await expect(page.getByTestId(`sd-quote-row-${quotation.id}`)).toContainText('已核准');
    expect(row('sal_quotation', quotation.id)).toMatchObject({ status: 'Approved', isDeleted: 0 });
    await press(page, 'sd-quotation-void');
    await expect(page.getByTestId(`sd-quote-row-${quotation.id}`)).toContainText('已作廢');
    expect(row('sal_quotation', quotation.id)).toMatchObject({ status: 'Voided', isDeleted: 0 });

    await open(draft);
    await press(page, 'sd-quotation-delete');
    await expect(page.getByTestId('sd-quote-action-notice')).toContainText('已刪除');
    await expect(page.getByTestId(`sd-quote-row-${draft.id}`)).toHaveCount(0);
    expect(row('sal_quotation', draft.id)).toMatchObject({ status: 'Draft', isDeleted: 1 });
  });

  test('SD-DOC-ACT-REAL-002 an approved order without delivery is cancelled; a draft is deleted', async ({ page }) => {
    const created = await newOrder(), draft = await newOrder();
    const order = (await json(api.post(`${root}/sal/orders/${created.id}/submit`, { data: { version: created.version } }))).order;
    expect(order.status).toBe('Approved');
    const open = async (saved: any) => {
      await page.goto(`/sal/orders?keyword=${saved.documentNo}`);
      await page.getByTestId(`sd-order-open-${saved.id}`).click();
    };
    await open(order);
    await press(page, 'sd-order-cancel');
    await expect(page.getByTestId(`sd-order-row-status-${order.id}`)).toHaveText('已取消');
    expect(row('sal_order', order.id)).toMatchObject({ status: 'Cancelled', isDeleted: 0 });
    await open(draft);
    await press(page, 'sd-order-delete');
    await expect(page.getByTestId('sd-order-submit-notice')).toContainText('已刪除');
    await expect(page.getByTestId(`sd-order-row-${draft.id}`)).toHaveCount(0);
    expect(row('sal_order', draft.id)).toMatchObject({ status: 'Draft', isDeleted: 1 });
  });

  test('SD-DOC-ACT-REAL-003 the customer, tax rate and tax code of saved sales documents cannot be deleted', async ({ page }) => {
    await page.goto(`/md/customers?keyword=${customer.code}`);
    await page.getByTestId(`md-customer-delete-${customer.code}`).click();
    await page.locator('.ant-popover-buttons button').last().click();
    await expect(page.getByText('有單據、價格規則或有效的信用額度使用此客戶，請改為停用。')).toBeVisible();
    expect(deleted('md_customer', customer.id)).toBe(0);
    await refuse(`/md/tax-codes/${tax.id}/rates/${rate.id}?version=${rate.version}`, 'MD.TAX_RATE.IN_USE');
    expect(deleted('md_tax_rate', rate.id)).toBe(0);
    expect(deleted('md_tax_code', tax.id)).toBe(0);
  });

  test('SD-DOC-ACT-REAL-004 an RFQ keeps its supplier; deleting the draft RFQ on screen releases it', async ({ page }) => {
    const rfq = await json(api.post(`${root}/pur/rfqs`, { data: { businessDate: inDays(0), replyDeadline: inDays(7), remark: null,
      supplierIds: [supplier.id], lines: [{ lineNo: 1, itemId: item.id, requisitionLineId: null, requiredDate: inDays(14), quantity: 1, remark: null }] } }), 201);
    await refuse(`/md/suppliers/${supplier.id}?version=${supplier.version}`, 'MD.SUPPLIER.IN_USE');
    expect(deleted('md_supplier', supplier.id)).toBe(0);
    await page.goto(`/pur/rfqs?keyword=${rfq.documentNo}`);
    await page.getByTestId(`pur-rfq-row-${rfq.id}`).getByRole('button').click();
    await expect(page.getByTestId('pur-rfq-detail')).toContainText(`${item.code} · ${item.name}`);
    await expect(page.getByTestId('pur-rfq-detail')).toContainText(supplier.code);
    await press(page, 'pur-rfq-delete');
    await expect(page.getByTestId(`pur-rfq-row-${rfq.id}`)).toHaveCount(0);
    expect(row('pur_rfq', rfq.id)).toMatchObject({ status: 'Draft', isDeleted: 1 });
    await json(api.delete(`${root}/md/suppliers/${supplier.id}?version=${supplier.version}`), 204);
    expect(deleted('md_supplier', supplier.id)).toBe(1);
  });
});
