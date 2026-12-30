import { mkdir } from 'node:fs/promises';
import { expect, request, test, type APIRequestContext, type APIResponse, type Page } from '@playwright/test';
import { openMenuGroup } from '../support/fixtures';
import { realApiLogin, type RealApiTokens } from '../support/real-api';
import { companyId, sql, sqlArrange } from '../support/real-api-sql';

// WU-FI-006c3 (FI-PP-REAL-001–005): purchase payment screens 6.7–6.9 and payment write-off screens 6.15/6.16 against the
// running API, SYS approval and SQL Server. Every screen value is compared with the rows SQL Server saved (read back with
// sqlcmd): the payment document, the posted payment source and its unapplied amount, the write-off document and lines, the
// allocations, the payables' open amounts and both journals (payment Dr unapplied / Cr bank; write-off Dr AP / Cr unapplied).
// Arrange: two open payables come from real PUR invoices (order and receipt arranged with sqlcmd as in ADR-204 because PUR
// orders/receipts have no create API, then invoice create → MATCH → POST through the PUR API); a fresh TWD bank fund account
// through the MD API. The AP.PAYMENT / AP.SETTLEMENT approval flows are put back as they were.
// Run: & ./tools/scripts/Invoke-RealApiE2E.ps1 -Specs specs/real-api-finance-purchase-payment.spec.ts
const apiUrl = process.env['E2E_API_URL'];
const root = '/api/v1';
const PAYMENT_TYPE = 'AP.PAYMENT';
const SETTLEMENT_TYPE = 'AP.SETTLEMENT';
const BANK_LEDGER = '1102';
const PO_PRICE = 2;
const TAX = 5;

type User = 'finance' | 'manager' | 'admin' | 'purchase' | 'viewer';
type DocumentType = typeof PAYMENT_TYPE | typeof SETTLEMENT_TYPE;
type Ref = { id: number; code: string; name: string };
type Flow = { id: number; name: string; documentType: string; allowSelfApproval: boolean; isActive: boolean;
  steps: unknown[]; version: number };
type SavedPayment = { id: number; documentNo: string; supplierId: number; bankAccountId: number; bankReference: string;
  businessDate: string; currency: string; amount: string; status: string; version: number };
type SavedSource = { id: number; amount: string; unapplied: string; journalId: number; bankReference: string; baseCurrency: string };
type SavedSettlement = { id: number; documentNo: string; paymentId: number; supplierId: number; businessDate: string;
  total: string; status: string; version: number };
type Payable = { invoiceId: number; payableId: number; gross: number };

const exact = (amount: number | string) => Number(amount).toFixed(4);
const grouped = (amount: number) => amount.toLocaleString('en-US', { maximumFractionDigits: 4 });
const today = () => { const d = new Date(); return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`; };

function savedPayment(company: number, reference: string): SavedPayment | undefined {
  return sql<SavedPayment>(`SELECT id, document_no AS documentNo, supplier_id AS supplierId, bank_account_id AS bankAccountId,
    bank_reference AS bankReference, CONVERT(char(10), business_date, 23) AS businessDate, currency,
    CONVERT(varchar(40), amount) AS amount, status, version
    FROM ap_purchase_payment_doc WHERE company_id = ${company} AND bank_reference = '${reference}' AND is_deleted = 0`)[0];
}

/** The immutable posted payment FI wrote for the document (none until posted) with its committed unapplied amount. */
function savedSource(company: number, documentId: number): SavedSource | undefined {
  return sql<SavedSource>(`SELECT id, CONVERT(varchar(40), amount) AS amount, CONVERT(varchar(40), unapplied_amount) AS unapplied,
    gl_journal_id AS journalId, bank_reference AS bankReference, base_currency AS baseCurrency
    FROM ap_payment_source WHERE company_id = ${company} AND source_id = ${documentId}`)[0];
}

function savedSettlement(company: number, documentNo: string): SavedSettlement | undefined {
  return sql<SavedSettlement>(`SELECT id, document_no AS documentNo, payment_id AS paymentId, supplier_id AS supplierId,
    CONVERT(char(10), business_date, 23) AS businessDate, CONVERT(varchar(40), total_amount) AS total, status, version
    FROM ap_payment_settlement_doc WHERE company_id = ${company} AND document_no = '${documentNo}' AND is_deleted = 0`)[0];
}

/** Saved write-off lines as `payableId:amount`, in line order. */
function settlementLines(company: number, documentId: number): string[] {
  return sql<{ line: string }>(`SELECT CONVERT(varchar(20), payable_id) + ':' + CONVERT(varchar(40), amount) AS line
    FROM ap_payment_settlement_doc_line WHERE company_id = ${company} AND settlement_doc_id = ${documentId}
    ORDER BY line_no`).map(row => row.line);
}

/** The newest write-off document of the payment (the screen only reports its number after saving). */
function newestSettlementNo(company: number, paymentDocumentId: number): string | undefined {
  return sql<{ no: string }>(`SELECT TOP 1 document_no AS no FROM ap_payment_settlement_doc WHERE company_id = ${company}
    AND payment_id = ${paymentDocumentId} AND is_deleted = 0 ORDER BY id DESC`)[0]?.no;
}

function openBase(company: number, payableId: number): string {
  return sql<{ open: string }>(`SELECT CONVERT(varchar(40), open_base_amount) AS [open] FROM ap_posted_payable
    WHERE company_id = ${company} AND id = ${payableId}`)[0]!.open;
}

function journalLines(company: number, journalId: number): string[] {
  return sql<{ line: string }>(`SELECT account_code + ':' + CONVERT(varchar(40), debit) + ':' + CONVERT(varchar(40), credit) AS line
    FROM gl_journal_line WHERE company_id = ${company} AND journal_id = ${journalId} ORDER BY sequence`).map(row => row.line);
}

function count(table: string, company: number): number {
  return sql<{ n: number }>(`SELECT COUNT(*) AS n FROM ${table} WHERE company_id = ${company}`)[0]!.n;
}

async function capture(page: Page, name: string): Promise<void> {
  const path = '../../tests/qa/FI/screenshots';
  await mkdir(path, { recursive: true });
  await page.screenshot({ path: `${path}/${name}.png`, fullPage: true, animations: 'disabled' });
}

async function json(response: Promise<APIResponse>, status = 200): Promise<any> {
  const value = await response;
  expect(value.status(), await value.text()).toBe(status);
  return value.status() === 204 ? undefined : value.json();
}

test.describe('真實 API 採購付款與付款核銷（SQL 讀回雙斷言）', () => {
  test.describe.configure({ mode: 'serial' });
  test.skip(!apiUrl, '需要 E2E_API_URL：請用 tools/scripts/Invoke-RealApiE2E.ps1 執行');
  test.setTimeout(180_000);

  const run = `${Date.now() % 1_000_000_000}${Math.floor(Math.random() * 100)}`;
  const tokens: Partial<Record<User, RealApiTokens>> = {};
  const apis: Partial<Record<User, APIRequestContext>> = {};
  const originalFlows: Partial<Record<DocumentType, Flow | null>> = {};
  const touchedFlows = new Set<DocumentType>();
  let tw01: number;
  let supplier: Ref;
  let fund: Ref;
  let unappliedAccount: string;
  let payableAccount: string;
  let payableA: Payable;
  let payableB: Payable;
  let paymentReference: string | undefined;
  let consoleErrors: string[];
  let serverErrors: string[];
  let allowedConsole: RegExp[];

  /** One open payable: an Approved order line (qty × 2 TWD, 5 %) and a Posted receipt (sqlcmd), then a PUR invoice posted to FI. */
  async function arrangePayable(suffix: string, quantity: number): Promise<Payable> {
    const no = `E2EPP${run}-${suffix}`;
    const userId = sql<{ id: number }>(`SELECT id FROM sys_user WHERE normalized_username = 'PURCHASE'`)[0]!.id;
    const materialId = sql<{ id: number }>(`SELECT TOP 1 id FROM md_item WHERE company_id = ${tw01} AND is_deleted = 0 ORDER BY id`)[0]!.id;
    const date = today();
    // Filtered unique indexes on document_no need QUOTED_IDENTIFIER ON, which sqlcmd leaves OFF.
    const source = sqlArrange<{ orderId: number; receiptLineId: number }>(`SET QUOTED_IDENTIFIER ON;
      DECLARE @o bigint, @ol bigint, @r bigint, @rl bigint;
      INSERT dbo.pur_purchase_order(company_id, document_no, business_date, supplier_id, currency, base_currency_code, exchange_rate, status,
        is_deleted, created_at, created_by, version)
        VALUES (${tw01}, N'${no}-PO', '${date}', ${supplier.id}, 'TWD', 'TWD', 1, 'Approved', 0, '${date}', ${userId}, 1); SET @o = SCOPE_IDENTITY();
      INSERT dbo.pur_purchase_order_line(company_id, purchase_order_id, line_no, material_id, quantity, unit_price, tax_rate_percent,
        created_at, created_by, version) VALUES (${tw01}, @o, 1, ${materialId}, ${quantity}, ${PO_PRICE}, ${TAX}, '${date}', ${userId}, 1);
      SET @ol = SCOPE_IDENTITY();
      INSERT dbo.pur_purchase_receipt(company_id, document_no, business_date, purchase_order_id, supplier_id, currency, status, is_deleted,
        created_at, created_by, version)
        VALUES (${tw01}, N'${no}-GR', '${date}', @o, ${supplier.id}, 'TWD', 'Posted', 0, '${date}', ${userId}, 1); SET @r = SCOPE_IDENTITY();
      INSERT dbo.pur_purchase_receipt_line(company_id, purchase_receipt_id, purchase_order_line_id, line_no, material_id, posted_received,
        posted_returned, pending_return_reserved, posted_invoiced, matched_reserved, created_at, created_by, version)
        VALUES (${tw01}, @r, @ol, 1, ${materialId}, ${quantity}, 0, 0, 0, 0, '${date}', ${userId}, 1); SET @rl = SCOPE_IDENTITY()`,
    'SELECT @o AS orderId, @rl AS receiptLineId')[0]!;
    const purchase = apis.purchase!;
    const net = quantity * PO_PRICE; const tax = net * TAX / 100;
    const invoice = await json(purchase.post(`${root}/pur/invoices`, { data: { supplierId: supplier.id, purchaseOrderId: source.orderId,
      currency: 'TWD', businessDate: date, supplierInvoiceNumber: no, lines: [{ lineNumber: 1, receiptLineId: source.receiptLineId,
        quantity, unitPrice: PO_PRICE, taxRatePercent: TAX, net, tax, gross: net + tax }] } }), 201);
    const matched = await json(purchase.post(`${root}/pur/invoices/${invoice.id}/match?version=${invoice.version}`));
    expect(matched.status).toBe('Matched');
    await json(purchase.post(`${root}/pur/invoices/${invoice.id}/post?version=${matched.version}`));
    const payableId = sql<{ id: number }>(`SELECT fi_payable_id AS id FROM pur_purchase_invoice WHERE id = ${invoice.id}`)[0]!.id;
    expect(openBase(tw01, payableId)).toBe(exact(net + tax));
    return { invoiceId: invoice.id, payableId, gross: net + tax };
  }

  async function currentFlow(type: DocumentType): Promise<Flow | undefined> {
    const flows = await json(apis.admin!.get(`${root}/sys/approval-flows?pageSize=100`));
    const summary: Flow | undefined = flows.items.find((flow: Flow) => flow.documentType === type);
    return summary ? json(apis.admin!.get(`${root}/sys/approval-flows/${summary.id}`)) : undefined;
  }

  /** Sets the flow of `type`: no steps (inactive) or one step approved by `manager`, self-approval off. */
  async function setFlow(type: DocumentType, steps: 'none' | 'manager'): Promise<void> {
    const admin = apis.admin!;
    if (!(type in originalFlows)) originalFlows[type] = (await currentFlow(type)) ?? null;
    touchedFlows.add(type);
    const existing = await currentFlow(type);
    if (steps === 'none') {
      if (!existing?.isActive) return;
      await json(admin.put(`${root}/sys/approval-flows/${existing.id}`, { data: { name: existing.name,
        allowSelfApproval: existing.allowSelfApproval, isActive: false, steps: existing.steps, version: existing.version } }));
      return;
    }
    const users = await json(admin.get(`${root}/sys/users?pageSize=100`));
    const managerId = users.items.find((user: { username: string }) => user.username === 'manager')?.id;
    expect(managerId).toBeTruthy();
    const input = { name: `E2E ${type}`, allowSelfApproval: false,
      steps: [{ name: 'E2E 主管核准', approverType: 'User', roleId: null, userId: managerId, minAmount: null }] };
    if (existing) {
      await json(admin.put(`${root}/sys/approval-flows/${existing.id}`, { data: { ...input, isActive: true, version: existing.version } }));
    } else {
      await json(admin.post(`${root}/sys/approval-flows`, { data: { ...input, documentType: type } }), 201);
    }
  }

  test.beforeAll(async () => {
    test.setTimeout(420_000); // realApiLogin may wait out the login rate-limit window (five users)
    tw01 = companyId('TW01');
    for (const [user, password] of [['finance', 'Demo@2026'], ['manager', 'Demo@2026'], ['admin', 'az5911'],
      ['purchase', 'Demo@2026'], ['viewer', 'Demo@2026']] as const) {
      tokens[user] = await realApiLogin(apiUrl!, user, password);
      apis[user] = await request.newContext({ baseURL: apiUrl, extraHTTPHeaders: {
        Authorization: `Bearer ${tokens[user]!.accessToken}`, 'X-Company-Id': String(tw01) } });
    }
    const [found] = sql<Ref>(`SELECT TOP 1 id, code, name FROM md_supplier WHERE company_id = ${tw01} AND is_deleted = 0
      AND is_active = 1 AND review_status = 'Approved' ORDER BY id`);
    expect(found, 'TW01 approved supplier: run --seed').toBeDefined();
    supplier = found!;
    const [base] = sql<{ id: number; code: string }>(`SELECT id, code FROM md_currency
      WHERE company_id = ${tw01} AND is_base = 1 AND is_deleted = 0`);
    expect(base?.code, 'TW01 base currency: run --seed (ADR-105)').toBe('TWD');
    const [ledger] = sql<{ id: number }>(`SELECT id FROM md_account WHERE company_id = ${tw01} AND code = '${BANK_LEDGER}' AND is_deleted = 0`);
    expect(ledger, `TW01 account ${BANK_LEDGER}: run --seed (ADR-105)`).toBeDefined();
    fund = await json(apis.admin!.post(`${root}/md/fund-accounts`, { data: { code: `E2EPPB${run}`, name: `E2E 付款銀行 ${run}`,
      currencyId: base!.id, fundType: 'Bank', bankName: 'E2E Bank', bankAccountNo: run, ledgerAccountId: ledger!.id } }), 201);
    // The demo seed configures the payment accounts (ADR-254: 1191 / 2101); configure them if a database predates it.
    let map = await json(apis.finance!.get(`${root}/gl/purchase-payment-account-map`));
    if (!map.configured) {
      map = (await json(apis.finance!.put(`${root}/gl/purchase-payment-account-map`, { data: { version: map.version,
        unappliedPaymentAccountCode: '1191', payableAccountCode: '2101' } }))).map;
    }
    unappliedAccount = map.unappliedPaymentAccount.code;
    payableAccount = map.payableAccount.code;
    payableA = await arrangePayable('A', 1000); // 2,100 TWD
    payableB = await arrangePayable('B', 500); // 1,050 TWD
    await setFlow(PAYMENT_TYPE, 'none');
    await setFlow(SETTLEMENT_TYPE, 'none');
  });

  test.afterAll(async () => {
    const admin = apis.admin;
    try {
      for (const type of touchedFlows) {
        const current = await currentFlow(type);
        if (!admin || !current) continue;
        const original = originalFlows[type];
        const restore = original
          ? { name: original.name, allowSelfApproval: original.allowSelfApproval, isActive: original.isActive, steps: original.steps,
              version: current.version }
          : { name: current.name, allowSelfApproval: current.allowSelfApproval, isActive: false, steps: current.steps,
              version: current.version };
        await json(admin.put(`${root}/sys/approval-flows/${current.id}`, { data: restore }));
      }
    } finally {
      await Promise.all(Object.values(apis).map(api => api?.dispose()));
    }
  });

  async function login(page: Page, username: 'finance' | 'viewer' = 'finance'): Promise<void> {
    await page.addInitScript(([key, value]) => localStorage.setItem(key, value),
      ['myerp.auth.session', JSON.stringify({ ...tokens[username], username })]);
    await page.goto('/');
    await expect(page.getByTestId('home-title')).toBeVisible();
    await expect(page.getByTestId('layout-username')).toHaveText(username);
    await expect(page.getByTestId('layout-company-select')).toContainText('TW01');
  }

  async function showPayment(page: Page, reference: string): Promise<void> {
    await page.getByTestId('fi-pp-keyword').fill(reference);
    await page.getByTestId('fi-pp-search').click();
  }

  async function showSettlement(page: Page, documentNo: string): Promise<void> {
    await page.getByTestId('fi-pset-keyword').fill(documentNo);
    await page.getByTestId('fi-pset-search').click();
  }

  /** Creates a posted payment through the API (zero-step flow) for tests that start from a saved posted payment. */
  async function apiPayment(reference: string, amount: number): Promise<{ id: number; version: number; documentNo: string }> {
    return json(apis.finance!.post(`${root}/ap/purchase-payments`, { data: { supplierId: supplier.id, bankAccountId: fund.id,
      bankReference: reference, businessDate: today(), amount: String(amount), remark: null } }), 201);
  }

  async function apiSettlement(paymentId: number, payableId: number, amount: number): Promise<{ id: number; version: number; documentNo: string }> {
    return json(apis.finance!.post(`${root}/ap/payment-settlements`, { data: { paymentId, businessDate: today(), remark: null,
      lines: [{ payableId, amount: String(amount) }] } }), 201);
  }

  /** Opens the payable picker, narrows it to one purchase invoice ID and adds that payable. */
  async function addPayable(page: Page, payable: Payable): Promise<void> {
    await page.getByTestId('fi-pset-add-lines').click();
    await page.getByTestId('erp-select-keyword').fill(String(payable.invoiceId));
    await page.getByTestId('erp-select-search').click();
    await expect(page.getByTestId(`erp-select-cell-${payable.payableId}-openAmount`)).toHaveText(`${grouped(payable.gross)} TWD`);
    await page.getByTestId(`erp-select-row-${payable.payableId}`).click();
    await page.getByTestId('erp-select-confirm').click();
  }

  test.beforeEach(({ page }) => {
    consoleErrors = []; serverErrors = []; allowedConsole = [];
    page.on('console', message => { if (message.type() === 'error') consoleErrors.push(message.text()); });
    page.on('pageerror', error => consoleErrors.push(error.message));
    page.on('response', response => { if (response.status() >= 500) serverErrors.push(`${response.status()} ${response.url()}`); });
  });

  test.afterEach(async ({ page }) => {
    expect(await page.locator('body').innerText()).not.toMatch(/\b(fi|common|layout|errors)\.[a-zA-Z][A-Za-z_]+\.[A-Za-z][A-Za-z_.]+\b/);
    expect(serverErrors).toEqual([]);
    expect(consoleErrors.filter(message => !allowedConsole.some(pattern => pattern.test(message)))).toEqual([]);
  });

  test('FI-PP-REAL-001 finance saves a payment on screen and zero-step submit posts it unapplied: Dr unapplied / Cr bank, payables unchanged', async ({ page }) => {
    const amount = 3500;
    const reference = `E2E-PP-${run}-A`;
    const payables = count('ap_posted_payable', tw01);
    await login(page);
    await openMenuGroup(page, 'layout-menu-fi');
    await page.getByTestId('layout-menu-fi-purchase-payments').click();
    await expect(page).toHaveURL(/\/ap\/purchase-payments/);
    await expect(page.getByTestId('fi-pp-map-warning')).toHaveCount(0);
    await page.getByTestId('fi-pp-create').click();
    await page.getByPlaceholder('搜尋供應商…').fill(supplier.code);
    await page.getByPlaceholder('搜尋供應商…').locator('xpath=following-sibling::button[1]').click();
    await page.getByTestId('fi-pp-supplier').selectOption({ label: `${supplier.code} · ${supplier.name}` });
    await page.getByPlaceholder('搜尋資金帳戶…').fill(fund.code);
    await page.getByPlaceholder('搜尋資金帳戶…').locator('xpath=following-sibling::button[1]').click();
    await page.getByTestId('fi-pp-fund').selectOption({ label: `${fund.code} · ${fund.name}` });
    await page.getByTestId('fi-pp-reference').fill(`  ${reference}  `);
    await page.getByTestId('fi-pp-date').fill(today());
    await page.getByTestId('fi-pp-amount').fill(String(amount));
    await page.getByTestId('fi-pp-save').click();
    await expect(page.getByTestId('fi-pp-notice')).toContainText('付款已儲存，列表已更新。');

    const saved = savedPayment(tw01, reference);
    expect(saved, 'one draft saved with the trimmed reference').toBeDefined();
    expect(saved).toMatchObject({ supplierId: supplier.id, bankAccountId: fund.id, amount: exact(amount), status: 'Draft',
      currency: 'TWD', bankReference: reference, businessDate: today(), version: 1 });
    // AP.PAYMENT number rule seeded by FinanceNumberRuleSeeds: PY + year-month + 4 digits.
    expect(saved!.documentNo).toMatch(new RegExp(`^PY${today().slice(0, 4)}${today().slice(5, 7)}\\d{4}$`));
    await expect(page.getByTestId('fi-pp-saved-no')).toContainText(saved!.documentNo);
    await expect(page.getByTestId('fi-pp-saved-amount')).toContainText(`${grouped(amount)} TWD`);
    expect(savedSource(tw01, saved!.id), 'a draft has no posted payment').toBeUndefined();
    await showPayment(page, reference);
    await expect(page.getByTestId(`fi-pp-row-${saved!.id}`)).toContainText('尚未過帳');
    await capture(page, '5.5-real-draft-light-zh-Hant');

    await page.getByTestId('fi-pp-submit').click();
    await expect(page.getByTestId('fi-pp-notice')).toContainText(
      `付款 ${saved!.documentNo} 已核准並過帳為未核銷付款；應付帳款要到付款核銷核准後才會減少。`);
    await expect(page.getByTestId('fi-pp-saved-status')).toContainText('已過帳');
    await expect(page.getByTestId('fi-pp-edit')).toHaveCount(0);
    expect(savedPayment(tw01, reference)).toMatchObject({ status: 'Posted', amount: exact(amount) });
    const source = savedSource(tw01, saved!.id);
    expect(source).toMatchObject({ amount: exact(amount), unapplied: exact(amount), bankReference: reference, baseCurrency: 'TWD' });
    expect(journalLines(tw01, source!.journalId)).toEqual([`${unappliedAccount}:${exact(amount)}:0.0000`,
      `${BANK_LEDGER}:0.0000:${exact(amount)}`]);
    expect(count('ap_posted_payable', tw01), 'posting a payment creates no payable').toBe(payables);
    expect([openBase(tw01, payableA.payableId), openBase(tw01, payableB.payableId)], 'payables stay open until a write-off posts')
      .toEqual([exact(payableA.gross), exact(payableB.gross)]);
    const row = page.getByTestId(`fi-pp-row-${saved!.id}`);
    await expect(row).toContainText('已過帳');
    await expect(row).toContainText(`#${source!.journalId}`);
    await expect(page.getByTestId(`fi-pp-unapplied-${saved!.id}`)).toHaveText(`${grouped(amount)} TWD`);
    await capture(page, '5.6-real-posted-light-zh-Hant');
    // Only payments with something left to apply: the posted payment is listed.
    await page.getByTestId('fi-pp-unapplied-only').check();
    await page.getByTestId('fi-pp-search').click();
    await expect(page).toHaveURL(/unappliedOnly=true/);
    await expect(row).toBeVisible();
    paymentReference = reference;
  });

  test('FI-PP-REAL-002 finance writes the payment off against two payables on screen; posting reduces each payable and the unapplied amount exactly', async ({ page }) => {
    expect(paymentReference, 'FI-PP-REAL-001 must pass first').toBeDefined();
    const payment = savedPayment(tw01, paymentReference!)!;
    const source = savedSource(tw01, payment.id)!;
    const allocations = count('ap_payment_allocation', tw01);
    await login(page);
    await openMenuGroup(page, 'layout-menu-fi');
    await page.getByTestId('layout-menu-fi-payment-settlements').click();
    await expect(page).toHaveURL(/\/ap\/payment-settlements/);
    await page.getByTestId('fi-pset-new').click();
    await page.getByTestId('fi-pset-payment-pick').click();
    await page.getByTestId('erp-select-keyword').fill(payment.bankReference);
    await page.getByTestId('erp-select-search').click();
    await page.getByTestId(`erp-select-row-${payment.id}`).click();
    await page.getByTestId('erp-select-confirm').click();
    await expect(page.getByTestId('fi-pset-form-payment')).toHaveText(payment.documentNo);
    await expect(page.getByTestId('fi-pset-form-supplier')).toHaveText(`供應商：${supplier.code} · ${supplier.name}`);
    await page.getByTestId('fi-pset-date').fill(today());
    await addPayable(page, payableA);
    await addPayable(page, payableB);
    // New lines start at what can still be applied: A in full (2,100), B capped by the 1,400 left → its open 1,050.
    await expect(page.getByTestId(`fi-pset-form-amount-${payableA.payableId}`)).toHaveValue('2100');
    await expect(page.getByTestId(`fi-pset-form-amount-${payableB.payableId}`)).toHaveValue('1050');
    await page.getByTestId(`fi-pset-form-amount-${payableB.payableId}`).fill('900.25');
    await expect(page.getByTestId('fi-pset-form-remaining')).toHaveText('499.75');
    await capture(page, '5.11-real-create-light-zh-Hant');
    await page.getByTestId('fi-pset-save').click();
    await expect(page).toHaveURL(/\/ap\/payment-settlements$/);

    const documentNo = newestSettlementNo(tw01, payment.id);
    expect(documentNo).toMatch(new RegExp(`^PS${today().slice(0, 4)}${today().slice(5, 7)}\\d{4}$`));
    const draft = savedSettlement(tw01, documentNo!)!;
    expect(draft).toMatchObject({ paymentId: payment.id, supplierId: supplier.id, businessDate: today(), total: '3000.2500',
      status: 'Draft', version: 1 });
    expect(settlementLines(tw01, draft.id)).toEqual([`${payableA.payableId}:2100.0000`, `${payableB.payableId}:900.2500`]);
    await expect(page.getByTestId('fi-pset-notice')).toHaveText(
      `已儲存草稿核銷單 ${documentNo}：2 行共 3,000.25 TWD。送審、核准並過帳前不會減少任何應付。`);
    // Saving a draft reserves nothing.
    expect(savedSource(tw01, payment.id)!.unapplied).toBe(source.unapplied);
    expect([openBase(tw01, payableA.payableId), openBase(tw01, payableB.payableId)]).toEqual([exact(payableA.gross), exact(payableB.gross)]);
    await showSettlement(page, documentNo!);
    await expect(page.getByTestId(`fi-pset-total-${draft.id}`)).toHaveText('3,000.25 TWD');
    await expect(page.getByTestId(`fi-pset-journal-${draft.id}`)).toHaveText('尚未過帳');

    await page.getByTestId(`fi-pset-submit-${draft.id}`).click();
    await expect(page.getByTestId(`fi-pset-status-${draft.id}`)).toHaveText('已過帳');
    expect(savedSettlement(tw01, documentNo!)!.status).toBe('Posted');
    const [writeOff] = sql<{ id: number; journalId: number; total: string; paymentSourceId: number }>(`SELECT id,
      gl_journal_id AS journalId, CONVERT(varchar(40), total_amount) AS total, payment_id AS paymentSourceId
      FROM ap_payment_settlement WHERE company_id = ${tw01} AND source_id = ${draft.id}`);
    expect(writeOff).toMatchObject({ total: '3000.2500', paymentSourceId: source.id });
    expect(journalLines(tw01, writeOff!.journalId)).toEqual([`${payableAccount}:3000.2500:0.0000`,
      `${unappliedAccount}:0.0000:3000.2500`]);
    expect(sql<{ line: string }>(`SELECT CONVERT(varchar(20), payable_id) + ':' + CONVERT(varchar(40), amount) AS line
      FROM ap_payment_allocation WHERE company_id = ${tw01} AND settlement_id = ${writeOff!.id} ORDER BY payable_id`).map(r => r.line))
      .toEqual([`${payableA.payableId}:2100.0000`, `${payableB.payableId}:900.2500`]); // A was posted first, so its id is lower
    expect(count('ap_payment_allocation', tw01)).toBe(allocations + 2);
    expect(savedSource(tw01, payment.id)!.unapplied).toBe('499.7500');
    expect([openBase(tw01, payableA.payableId), openBase(tw01, payableB.payableId)]).toEqual(['0.0000', '149.7500']);
    // The notice and each reduction are exactly what SQL Server now holds.
    await expect(page.getByTestId('fi-pset-notice')).toHaveText(`核銷單 ${documentNo} 已核准並過帳（傳票 #${writeOff!.journalId}）：`
      + `2 筆應付共沖抵 3,000.25 TWD。付款 ${payment.documentNo} 尚餘未核銷 499.75 TWD。`);
    await expect(page.getByTestId(`fi-pset-reduction-${payableA.payableId}`)).toHaveText(`應付 #${payableA.payableId}：減少 2,100，目前未清 0`);
    await expect(page.getByTestId(`fi-pset-reduction-${payableB.payableId}`)).toHaveText(`應付 #${payableB.payableId}：減少 900.25，目前未清 149.75`);
    await expect(page.getByTestId(`fi-pset-journal-${draft.id}`)).toHaveText(`#${writeOff!.journalId}`);
    await expect(page.getByTestId(`fi-pset-submit-${draft.id}`)).toHaveCount(0);
    await capture(page, '5.10-real-posted-light-zh-Hant');
    await page.getByTestId(`fi-pset-view-${draft.id}`).click();
    await expect(page.getByTestId('fi-pset-detail-unapplied')).toHaveText('499.75 TWD');
    await expect(page.getByTestId('fi-pset-line-open-2')).toHaveText('149.75');
    await expect(page.getByTestId('fi-pset-line-open-1')).toHaveText('0');

    // The payment list shows the committed unapplied amount from the same source row.
    await page.goto(`/ap/purchase-payments?keyword=${encodeURIComponent(payment.bankReference)}`);
    await showPayment(page, payment.bankReference);
    await expect(page.getByTestId(`fi-pp-unapplied-${payment.id}`)).toHaveText('499.75 TWD');
  });

  test('FI-PP-REAL-003 with one SYS step a payment only waits; the manager approval posts it', async ({ page }) => {
    await setFlow(PAYMENT_TYPE, 'manager');
    const amount = 1200;
    const reference = `E2E-PP-${run}-B`;
    const draft = await apiPayment(reference, amount);
    await login(page);
    await page.goto('/ap/purchase-payments');
    await showPayment(page, reference);
    await page.getByTestId(`fi-pp-open-${draft.id}`).click();
    await page.getByTestId('fi-pp-submit').click();
    await expect(page.getByTestId('fi-pp-notice')).toContainText(`付款 ${draft.documentNo} 已送審，正在等待審批，尚未過帳。`);
    await expect(page.getByTestId('fi-pp-saved-status')).toContainText('待審批');
    await expect(page.getByTestId('fi-pp-withdraw')).toBeVisible();
    await expect(page.getByTestId('fi-pp-edit')).toHaveCount(0);
    expect(savedPayment(tw01, reference)).toMatchObject({ status: 'Pending', amount: exact(amount) });
    expect(savedSource(tw01, draft.id), 'pending approval has no GL or AP effect').toBeUndefined();
    await expect(page.getByTestId(`fi-pp-row-${draft.id}`)).toContainText('尚未過帳');
    await capture(page, '5.6-real-pending-light-zh-Hant');

    const [instance] = sql<{ id: number }>(`SELECT TOP 1 id FROM sys_approval_instance WHERE company_id = ${tw01}
      AND document_type = '${PAYMENT_TYPE}' AND document_id = ${draft.id} ORDER BY id DESC`);
    expect(instance).toBeDefined();
    const pending = await json(apis.manager!.get(`${root}/sys/approvals/${instance!.id}`));
    const approved = await json(apis.manager!.post(`${root}/sys/approvals/${instance!.id}/approve`, {
      data: { comment: 'E2E 核准採購付款', version: pending.version } }));
    expect(approved.status).toBe('Approved');

    await page.getByTestId('fi-pp-search').click();
    await expect(page.getByTestId(`fi-pp-row-${draft.id}`)).toContainText('已過帳');
    expect(savedPayment(tw01, reference)).toMatchObject({ status: 'Posted' });
    const source = savedSource(tw01, draft.id);
    expect(source).toMatchObject({ amount: exact(amount), unapplied: exact(amount) });
    expect(journalLines(tw01, source!.journalId)).toEqual([`${unappliedAccount}:${exact(amount)}:0.0000`,
      `${BANK_LEDGER}:0.0000:${exact(amount)}`]);
    await expect(page.getByTestId(`fi-pp-row-${draft.id}`)).toContainText(`#${source!.journalId}`);
    await expect(page.getByTestId(`fi-pp-unapplied-${draft.id}`)).toHaveText(`${grouped(amount)} TWD`);
    await setFlow(PAYMENT_TYPE, 'none');
  });

  test('FI-PP-REAL-004 a write-off over what another write-off already applied is refused per line with 422; nothing changes', async ({ page }) => {
    expect(paymentReference, 'FI-PP-REAL-001 must pass first').toBeDefined();
    const payment = savedPayment(tw01, paymentReference!)!;
    // Two drafts each apply 100 of payable B (open 149.75); the first posts, so the second now exceeds what is open.
    const first = await apiSettlement(payment.id, payableB.payableId, 100);
    const second = await apiSettlement(payment.id, payableB.payableId, 100);
    const done = await json(apis.finance!.post(`${root}/ap/payment-settlements/${first.id}/submit`, { data: { version: first.version } }));
    expect(done.status).toBe('Posted');
    expect(openBase(tw01, payableB.payableId)).toBe('49.7500');
    expect(savedSource(tw01, payment.id)!.unapplied).toBe('399.7500');
    const allocations = count('ap_payment_allocation', tw01);
    const journals = count('gl_journal', tw01);
    allowedConsole.push(/Failed to load resource: the server responded with a status of 422/);
    await login(page);
    await page.goto('/ap/payment-settlements');
    await showSettlement(page, second.documentNo);
    await page.getByTestId(`fi-pset-submit-${second.id}`).click();
    await expect(page.getByTestId('fi-pset-line-error-1')).toHaveText(
      `第 1 行（應付 #${payableB.payableId}）：金額超過此應付目前的未清金額（可能已被其他核銷沖抵）。`);
    await expect(page.getByTestId('fi-pset-notice')).toHaveCount(0);
    await expect(page.getByTestId(`fi-pset-status-${second.id}`)).toHaveText('草稿');
    expect(savedSettlement(tw01, second.documentNo)).toMatchObject({ status: 'Draft', version: second.version });
    expect(openBase(tw01, payableB.payableId)).toBe('49.7500');
    expect(savedSource(tw01, payment.id)!.unapplied).toBe('399.7500');
    expect(count('ap_payment_allocation', tw01)).toBe(allocations);
    expect(count('gl_journal', tw01)).toBe(journals);
    expect(sql<{ n: number }>(`SELECT COUNT(*) AS n FROM sys_approval_instance WHERE company_id = ${tw01}
      AND document_type = '${SETTLEMENT_TYPE}' AND document_id = ${second.id}`)[0]!.n, 'no SYS round is kept').toBe(0);
    await capture(page, '5.10-real-line-error-light-zh-Hant');
  });

  test('FI-PP-REAL-005 viewer reads payments and write-offs without any write action; the API refuses writes', async ({ page }) => {
    expect(paymentReference, 'FI-PP-REAL-001 must pass first').toBeDefined();
    const payment = savedPayment(tw01, paymentReference!)!;
    const documentNo = newestSettlementNo(tw01, payment.id)!;
    const draft = savedSettlement(tw01, documentNo)!;
    await login(page, 'viewer');
    await openMenuGroup(page, 'layout-menu-fi');
    await page.getByTestId('layout-menu-fi-purchase-payments').click();
    await expect(page.getByTestId('fi-pp-create')).toHaveCount(0);
    await showPayment(page, payment.bankReference);
    await expect(page.getByTestId(`fi-pp-row-${payment.id}`)).toContainText(payment.documentNo);
    await page.getByTestId(`fi-pp-open-${payment.id}`).click();
    await expect(page.getByTestId('fi-pp-saved-status')).toContainText('已過帳');
    for (const action of ['edit', 'submit', 'withdraw', 'delete']) await expect(page.getByTestId(`fi-pp-${action}`)).toHaveCount(0);
    await page.goto('/ap/payment-settlements');
    await expect(page.getByTestId('fi-pset-new')).toHaveCount(0);
    await showSettlement(page, documentNo);
    await expect(page.getByTestId(`fi-pset-status-${draft.id}`)).toHaveText('草稿');
    for (const action of ['edit', 'submit', 'withdraw', 'delete']) await expect(page.getByTestId(`fi-pset-${action}-${draft.id}`)).toHaveCount(0);
    await capture(page, '5.10-real-viewer-light-zh-Hant');
    const denied = await apis.viewer!.post(`${root}/ap/payment-settlements/${draft.id}/submit`, { data: { version: draft.version } });
    expect(denied.status()).toBe(403);
    const deniedPayment = await apis.viewer!.post(`${root}/ap/purchase-payments`, { data: { supplierId: supplier.id,
      bankAccountId: fund.id, bankReference: `E2E-PP-${run}-V`, businessDate: today(), amount: '1', remark: null } });
    expect(deniedPayment.status()).toBe(403);
    expect(savedSettlement(tw01, documentNo)).toMatchObject({ status: 'Draft', version: draft.version });
    expect(savedPayment(tw01, `E2E-PP-${run}-V`)).toBeUndefined();
  });
});
