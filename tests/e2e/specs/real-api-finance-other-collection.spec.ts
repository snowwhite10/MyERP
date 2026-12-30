import { mkdir } from 'node:fs/promises';
import { expect, request, test, type APIRequestContext, type APIResponse, type Page } from '@playwright/test';
import { openMenuGroup } from '../support/fixtures';
import { realApiLogin, type RealApiTokens } from '../support/real-api';
import { companyId, sql, utf16 } from '../support/real-api-sql';

// WU-FI-007c4 (FI-OC-REAL-001–007): the other collection screens (6.4–6.6) and the income account map panel (6.35)
// against the running API, SYS approval and SQL Server. Every screen value is compared with the row SQL Server saved
// (read back with sqlcmd); posting is checked in the GL (Dr the fund account's ledger, Cr the mapped income account, same
// amount), in the cash book (one debit line on the fund account) and AR stays untouched (no receivable, allocation or
// customer collection). Arrange (admin through the MD API, never SQL): a fresh TWD bank fund account on ledger 1102, an
// income category mapped on screen (→ 4101) and an unmapped one. The AR.OTHER_COLLECTION approval flow is put back as it was.
// Run: & ./tools/scripts/Invoke-RealApiE2E.ps1 -Specs specs/real-api-finance-other-collection.spec.ts
const apiUrl = process.env['E2E_API_URL'];
const root = '/api/v1';
const DOCUMENT_TYPE = 'AR.OTHER_COLLECTION';
const INCOME_ACCOUNT = '4101';
const EXPENSE_ACCOUNT = '6102';
const BANK_LEDGER = '1102';

type User = 'finance' | 'manager' | 'admin' | 'viewer';
type SavedCollection = { id: number; documentNo: string; payerHex: string; incomeCategoryId: number; bankAccountId: number;
  amount: string; status: string; currency: string; version: number; bankReference: string; businessDate: string };
type SavedSource = { amount: string; journalId: number; incomeAccountCode: string; mappingVersion: number;
  bankReference: string; baseCurrency: string; bankAccountId: number };
type SavedMap = { incomeAccountCode: string; version: number };
type ArBalance = { receivables: number; openBase: string; allocations: number; receipts: number };
type Flow = { id: number; name: string; documentType: string; allowSelfApproval: boolean; isActive: boolean;
  steps: unknown[]; version: number };
type Ref = { id: number; code: string; name: string };

/** The live document row with the given deposit reference in the company (amount as exact `decimal(19,4)` text). */
function savedCollection(company: number, reference: string): SavedCollection | undefined {
  return sql<SavedCollection>(`SELECT id, document_no AS documentNo,
    CONVERT(varchar(max), CONVERT(varbinary(max), payer_description), 2) AS payerHex,
    income_category_id AS incomeCategoryId, bank_account_id AS bankAccountId, CONVERT(varchar(40), amount) AS amount,
    status, currency, version, bank_reference AS bankReference, CONVERT(char(10), business_date, 23) AS businessDate
    FROM ar_other_collection_doc WHERE company_id = ${company} AND bank_reference = '${reference}' AND is_deleted = 0`)[0];
}

/** Live documents (any status) using the reference: a refused duplicate must not add one. */
function referenceCount(company: number, reference: string): number {
  return sql<{ n: number }>(`SELECT COUNT(*) AS n FROM ar_other_collection_doc WHERE company_id = ${company}
    AND bank_reference = '${reference}' AND is_deleted = 0`)[0]!.n;
}

/** The immutable posted source FI wrote for the document (none until posted), with its income account code. */
function savedSource(company: number, documentId: number): SavedSource | undefined {
  return sql<SavedSource>(`SELECT CONVERT(varchar(40), s.amount) AS amount, s.gl_journal_id AS journalId,
    a.code AS incomeAccountCode, s.mapping_version AS mappingVersion, s.bank_reference AS bankReference,
    s.base_currency AS baseCurrency, s.bank_account_id AS bankAccountId
    FROM ar_other_collection_source s JOIN md_account a ON a.id = s.income_account_id
    WHERE s.company_id = ${company} AND s.source_id = ${documentId}`)[0];
}

/** The FI income account map row of the category (none until first saved), with the account code. */
function savedMap(company: number, categoryId: number): SavedMap | undefined {
  return sql<SavedMap>(`SELECT a.code AS incomeAccountCode, m.version FROM gl_other_collection_account_map m
    JOIN md_account a ON a.id = m.income_account_id WHERE m.company_id = ${company} AND m.income_category_id = ${categoryId}`)[0];
}

/** Journal lines as `code:debit:credit`, in sequence order. */
function journalLines(company: number, journalId: number): string[] {
  return sql<{ line: string }>(`SELECT account_code + ':' + CONVERT(varchar(40), debit) + ':' + CONVERT(varchar(40), credit) AS line
    FROM gl_journal_line WHERE company_id = ${company} AND journal_id = ${journalId} ORDER BY sequence`).map(row => row.line);
}

/** Cash book lines of the journal as `fundAccountId:ledgerCode:debit:credit`. */
function cashBookLines(company: number, journalId: number): string[] {
  return sql<{ line: string }>(`SELECT CONVERT(varchar(20), c.fund_account_id) + ':' + a.code + ':' + CONVERT(varchar(40), c.debit)
    + ':' + CONVERT(varchar(40), c.credit) AS line FROM fi_cash_book_line c JOIN md_account a ON a.id = c.gl_account_id
    WHERE c.company_id = ${company} AND c.journal_id = ${journalId} ORDER BY c.id`).map(row => row.line);
}

/** Everything AR owns: an other collection must not add or reduce receivables, allocations or customer collections. */
function arBalance(company: number): ArBalance {
  return sql<ArBalance>(`SELECT
    (SELECT COUNT(*) FROM ar_posted_receivable WHERE company_id = ${company}) AS receivables,
    (SELECT CONVERT(varchar(40), ISNULL(SUM(open_base_amount), 0)) FROM ar_posted_receivable WHERE company_id = ${company}) AS openBase,
    (SELECT COUNT(*) FROM ar_collection_allocation WHERE company_id = ${company}) AS allocations,
    (SELECT COUNT(*) FROM ar_collection_receipt WHERE company_id = ${company}) AS receipts`)[0]!;
}

const journalCount = (company: number) => sql<{ n: number }>(`SELECT COUNT(*) AS n FROM gl_journal WHERE company_id = ${company}`)[0]!.n;
const exact = (amount: number) => `${amount}.0000`;
const grouped = (amount: number) => amount.toLocaleString('en-US');
const today = () => { const d = new Date(); return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`; };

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

test.describe('真實 API 其他收款（SQL 讀回雙斷言）', () => {
  test.describe.configure({ mode: 'serial' });
  test.skip(!apiUrl, '需要 E2E_API_URL：請用 tools/scripts/Invoke-RealApiE2E.ps1 執行');
  test.setTimeout(180_000);

  const run = `${Date.now() % 1_000_000_000}${Math.floor(Math.random() * 100)}`;
  const tokens: Partial<Record<User, RealApiTokens>> = {};
  const apis: Partial<Record<User, APIRequestContext>> = {};
  let tw01: number;
  let fund: Ref;
  let mapped: Ref;
  let unmapped: Ref;
  let mappingVersion: number | undefined;
  let originalFlow: Flow | undefined;
  let flowTouched = false;
  let draftReference: string | undefined;
  let consoleErrors: string[];
  let serverErrors: string[];
  let allowedConsole: RegExp[];

  test.beforeAll(async () => {
    test.setTimeout(300_000); // realApiLogin may wait out the login rate-limit window
    tw01 = companyId('TW01');
    for (const [user, password] of [['finance', 'Demo@2026'], ['manager', 'Demo@2026'], ['admin', 'az5911'],
      ['viewer', 'Demo@2026']] as const) {
      tokens[user] = await realApiLogin(apiUrl!, user, password);
      apis[user] = await request.newContext({ baseURL: apiUrl, extraHTTPHeaders: {
        Authorization: `Bearer ${tokens[user]!.accessToken}`, 'X-Company-Id': String(tw01) } });
    }
    const admin = apis.admin!;
    const [base] = sql<{ id: number; code: string }>(`SELECT id, code FROM md_currency
      WHERE company_id = ${tw01} AND is_base = 1 AND is_deleted = 0`);
    expect(base?.code, 'TW01 base currency: run --seed (ADR-105)').toBe('TWD');
    const [ledger] = sql<{ id: number }>(`SELECT id FROM md_account WHERE company_id = ${tw01} AND code = '${BANK_LEDGER}' AND is_deleted = 0`);
    expect(ledger, `TW01 account ${BANK_LEDGER}: run --seed (ADR-105)`).toBeDefined();
    fund = await json(admin.post(`${root}/md/fund-accounts`, { data: { code: `E2EOCB${run}`, name: `E2E 收款銀行 ${run}`,
      currencyId: base!.id, fundType: 'Bank', bankName: 'E2E Bank', bankAccountNo: run, ledgerAccountId: ledger!.id } }), 201);
    mapped = await json(admin.post(`${root}/md/income-expense-categories`, { data: { code: `E2EOCM${run}`,
      name: `E2E 租金收入 ${run}`, direction: 'Income', ledgerAccountId: null } }), 201);
    unmapped = await json(admin.post(`${root}/md/income-expense-categories`, { data: { code: `E2EOCU${run}`,
      name: `E2E 未對照收入 ${run}`, direction: 'Income', ledgerAccountId: null } }), 201);
    const flows = await json(admin.get(`${root}/sys/approval-flows?pageSize=100`));
    const summary: Flow | undefined = flows.items.find((flow: Flow) => flow.documentType === DOCUMENT_TYPE);
    originalFlow = summary ? await json(admin.get(`${root}/sys/approval-flows/${summary.id}`)) : undefined;
  });

  test.afterAll(async () => {
    const admin = apis.admin;
    try {
      if (admin && flowTouched) {
        const flows = await json(admin.get(`${root}/sys/approval-flows?pageSize=100`));
        const now: Flow | undefined = flows.items.find((flow: Flow) => flow.documentType === DOCUMENT_TYPE);
        if (now) {
          const current: Flow = await json(admin.get(`${root}/sys/approval-flows/${now.id}`));
          const restore = originalFlow
            ? { name: originalFlow.name, allowSelfApproval: originalFlow.allowSelfApproval, isActive: originalFlow.isActive,
                steps: originalFlow.steps, version: current.version }
            : { name: current.name, allowSelfApproval: current.allowSelfApproval, isActive: false, steps: current.steps,
                version: current.version };
          await json(admin.put(`${root}/sys/approval-flows/${now.id}`, { data: restore }));
        }
      }
    } finally {
      await Promise.all(Object.values(apis).map(api => api?.dispose()));
    }
  });

  /** Sets the AR.OTHER_COLLECTION flow: no steps (inactive) or one step approved by `manager`, self-approval off. */
  async function setFlow(steps: 'none' | 'manager'): Promise<void> {
    const admin = apis.admin!;
    flowTouched = true;
    const flows = await json(admin.get(`${root}/sys/approval-flows?pageSize=100`));
    const existing: Flow | undefined = flows.items.find((flow: Flow) => flow.documentType === DOCUMENT_TYPE);
    if (steps === 'none') {
      if (!existing?.isActive) return;
      const current: Flow = await json(admin.get(`${root}/sys/approval-flows/${existing.id}`));
      await json(admin.put(`${root}/sys/approval-flows/${existing.id}`, { data: { name: current.name,
        allowSelfApproval: current.allowSelfApproval, isActive: false, steps: current.steps, version: current.version } }));
      return;
    }
    const users = await json(admin.get(`${root}/sys/users?pageSize=100`));
    const managerId = users.items.find((user: { username: string }) => user.username === 'manager')?.id;
    expect(managerId).toBeTruthy();
    const input = { name: `E2E ${DOCUMENT_TYPE}`, allowSelfApproval: false,
      steps: [{ name: 'E2E 主管核准', approverType: 'User', roleId: null, userId: managerId, minAmount: null }] };
    if (existing) {
      const current: Flow = await json(admin.get(`${root}/sys/approval-flows/${existing.id}`));
      await json(admin.put(`${root}/sys/approval-flows/${existing.id}`, { data: { ...input, isActive: true, version: current.version } }));
    } else {
      await json(admin.post(`${root}/sys/approval-flows`, { data: { ...input, documentType: DOCUMENT_TYPE } }), 201);
    }
  }

  async function login(page: Page, username: 'finance' | 'viewer' = 'finance'): Promise<void> {
    await page.addInitScript(([key, value]) => localStorage.setItem(key, value),
      ['myerp.auth.session', JSON.stringify({ ...tokens[username], username })]);
    await page.goto('/');
    await expect(page.getByTestId('home-title')).toBeVisible();
    await expect(page.getByTestId('layout-username')).toHaveText(username);
    await expect(page.getByTestId('layout-company-select')).toContainText('TW01');
  }

  /** Filters the list to one deposit reference so the row is on the first page whatever else is saved. */
  async function showOnly(page: Page, reference: string): Promise<void> {
    await page.getByTestId('fi-oc-keyword').fill(reference);
    await page.getByTestId('fi-oc-search').click();
  }

  /** Creates a Draft through the API (finance) for tests that start from a saved document. */
  async function apiDraft(reference: string, amount: number, category = mapped): Promise<{ id: number; version: number; documentNo: string }> {
    return json(apis.finance!.post(`${root}/ar/other-collections`, { data: { payerDescription: `E2E 付款人 ${reference}`,
      incomeCategoryId: category.id, bankAccountId: fund.id, bankReference: reference, businessDate: today(),
      amount: String(amount), remark: null } }), 201);
  }

  /** Searches and picks one option in the editor's category or fund select. */
  async function choose(page: Page, kind: 'category' | 'fund', item: Ref): Promise<void> {
    const search = page.getByPlaceholder(kind === 'category' ? '搜尋收入類別…' : '搜尋資金帳戶…');
    await search.fill(item.code);
    await search.locator('xpath=following-sibling::button[1]').click();
    await page.getByTestId(`fi-oc-${kind}`).selectOption({ label: `${item.code} · ${item.name}` });
  }

  /** Fills and saves the create form; the caller asserts the outcome. */
  async function createOnScreen(page: Page, payer: string, reference: string, amount: number): Promise<void> {
    await page.getByTestId('fi-oc-create').click();
    await page.getByTestId('fi-oc-payer').fill(`  ${payer}  `);
    await choose(page, 'category', mapped);
    await choose(page, 'fund', fund);
    await page.getByTestId('fi-oc-reference').fill(`  ${reference}  `);
    await page.getByTestId('fi-oc-date').fill(today());
    await page.getByTestId('fi-oc-amount').fill(String(amount));
    await page.getByTestId('fi-oc-save').click();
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

  test('FI-OC-REAL-001 finance maps the income category on screen: a non-revenue account is refused with no write, 4101 is saved', async ({ page }) => {
    allowedConsole.push(/Failed to load resource: the server responded with a status of 422/);
    expect(savedMap(tw01, mapped.id), 'a new category has no map row').toBeUndefined();
    await login(page);
    await openMenuGroup(page, 'layout-menu-fi');
    await page.getByTestId('layout-menu-fi-other-collections').click();
    await expect(page).toHaveURL(/\/ar\/other-collections$/);
    await page.getByTestId('fi-oc-manage-map').click();
    const panel = page.getByTestId('fi-oc-map-panel');
    const row = page.getByTestId(`fi-oc-map-row-${mapped.id}`);
    await expect(row).toContainText(`${mapped.code} · ${mapped.name}`);
    await expect(row).toContainText('缺少收入科目對照，請聯絡科目設定人員');
    await page.getByTestId(`fi-oc-map-edit-${mapped.id}`).click();

    // An expense account is not revenue: the field says why and nothing is saved.
    await page.getByTestId('fi-oc-map-code').fill(EXPENSE_ACCOUNT);
    await page.getByTestId('fi-oc-map-save').click();
    await expect(page.getByTestId('fi-oc-map-code-error')).toContainText('這不是收入科目');
    await expect(page.getByTestId('fi-oc-map-notice')).toHaveCount(0);
    expect(savedMap(tw01, mapped.id), '422 writes no map row').toBeUndefined();
    await capture(page, '5.30-real-not-revenue-light-zh-Hant');

    await page.getByTestId('fi-oc-map-code').fill(INCOME_ACCOUNT);
    await page.getByTestId('fi-oc-map-save').click();
    await expect(page.getByTestId('fi-oc-map-notice'))
      .toContainText(`${mapped.code} · ${mapped.name} 的收入科目已儲存為 ${INCOME_ACCOUNT}，收款可用狀態已更新。`);
    const map = savedMap(tw01, mapped.id);
    expect(map).toEqual({ incomeAccountCode: INCOME_ACCOUNT, version: 1 });
    mappingVersion = map!.version;
    await expect(row).toContainText(INCOME_ACCOUNT);
    await expect(row).toContainText('可供過帳');
    await expect(page.getByTestId(`fi-oc-map-row-${unmapped.id}`)).toContainText('缺少收入科目對照，請聯絡科目設定人員');
    await expect(panel).toBeVisible();
    await capture(page, '5.30-real-saved-light-zh-Hant');

    // Saving the same account again changes nothing: a warning and the same SQL version.
    await page.getByTestId(`fi-oc-map-edit-${mapped.id}`).click();
    await page.getByTestId('fi-oc-map-save').click();
    await expect(page.getByTestId('fi-oc-map-notice')).toContainText(`沒有變更：${mapped.code} · ${mapped.name} 已使用 ${INCOME_ACCOUNT}。`);
    expect(savedMap(tw01, mapped.id)).toEqual({ incomeAccountCode: INCOME_ACCOUNT, version: 1 });
  });

  test('FI-OC-REAL-002 finance creates and edits a draft on screen; SQL matches every field and nothing is posted', async ({ page }) => {
    expect(mappingVersion, 'FI-OC-REAL-001 must map the category first').toBeDefined();
    const ar = arBalance(tw01);
    const amount = 10_000 + Math.floor(Math.random() * 9_000);
    const reference = `E2E-OC-${run}-A`;
    const payer = `E2E 承租人 ${run}`;
    await login(page);
    await page.goto('/ar/other-collections');
    await createOnScreen(page, payer, reference, amount);
    await expect(page.getByTestId('fi-oc-notice')).toContainText('收款已儲存，列表已更新。');

    const saved = savedCollection(tw01, reference);
    expect(saved, 'one draft saved with the trimmed reference').toBeDefined();
    expect(saved).toMatchObject({ incomeCategoryId: mapped.id, bankAccountId: fund.id, amount: exact(amount),
      status: 'Draft', currency: 'TWD', bankReference: reference, businessDate: today(), version: 1 });
    expect(utf16(saved!.payerHex)).toBe(payer);
    // AR.OTHER_COLLECTION number rule seeded with FinanceNumberRuleSeeds: OC + year-month + 4 digits.
    expect(saved!.documentNo).toMatch(new RegExp(`^OC${today().slice(0, 4)}${today().slice(5, 7)}\\d{4}$`));
    const editor = page.getByTestId('fi-oc-editor');
    await expect(editor).toContainText(saved!.documentNo);
    await expect(editor).toContainText('草稿');
    await expect(editor).toContainText(`${grouped(amount)} TWD`);

    // Edit on screen: a new amount and payer are saved as version 2.
    const edited = amount + 500;
    await page.getByTestId('fi-oc-edit').click();
    await page.getByTestId('fi-oc-payer').fill(`${payer} 修`);
    await page.getByTestId('fi-oc-amount').fill(String(edited));
    await page.getByTestId('fi-oc-save').click();
    await expect(page.getByTestId('fi-oc-notice')).toContainText('收款已儲存，列表已更新。');
    const changed = savedCollection(tw01, reference)!;
    expect(changed).toMatchObject({ id: saved!.id, amount: exact(edited), status: 'Draft', version: 2 });
    expect(utf16(changed.payerHex)).toBe(`${payer} 修`);
    await expect(editor).toContainText(`${grouped(edited)} TWD`);

    await showOnly(page, reference);
    const row = page.getByTestId(`fi-oc-row-${saved!.id}`);
    await expect(row).toContainText(saved!.documentNo);
    await expect(row).toContainText(`${grouped(edited)} TWD`);
    await expect(row).toContainText('草稿');
    await expect(page.getByTestId(`fi-oc-map-${saved!.id}`)).toHaveText('可供過帳');
    expect(savedSource(tw01, saved!.id), 'a draft has no GL effect').toBeUndefined();
    expect(arBalance(tw01), 'a draft does not touch AR').toEqual(ar);
    await capture(page, '5.1-real-draft-light-zh-Hant');
    draftReference = reference;
  });

  test('FI-OC-REAL-003 with no approval steps submit posts at once: Dr bank / Cr income, one cash-book debit, AR unchanged', async ({ page }) => {
    expect(draftReference, 'FI-OC-REAL-002 must pass first').toBeDefined();
    await setFlow('none');
    const draft = savedCollection(tw01, draftReference!)!;
    const ar = arBalance(tw01);
    await login(page);
    await page.goto('/ar/other-collections');
    await showOnly(page, draft.bankReference);
    await page.getByTestId(`fi-oc-open-${draft.id}`).click();
    await page.getByTestId('fi-oc-submit').click();
    await expect(page.getByTestId('fi-oc-notice'), 'zero-step submit posts at once, so the notice must not say it waits')
      .toContainText(`收款 ${draft.documentNo} 已核准並過帳`);
    await expect(page.getByTestId('fi-oc-notice')).not.toContainText('等待審批');
    const editor = page.getByTestId('fi-oc-editor');
    await expect(editor).toContainText('已過帳');
    await expect(editor).toContainText('此收款正在審批或已過帳');
    for (const action of ['edit', 'submit', 'delete']) await expect(page.getByTestId(`fi-oc-${action}`)).toHaveCount(0);

    expect(savedCollection(tw01, draft.bankReference)).toMatchObject({ status: 'Posted', amount: draft.amount });
    const source = savedSource(tw01, draft.id);
    expect(source).toMatchObject({ amount: draft.amount, incomeAccountCode: INCOME_ACCOUNT, mappingVersion,
      bankReference: draft.bankReference, baseCurrency: 'TWD', bankAccountId: fund.id });
    expect(journalLines(tw01, source!.journalId)).toEqual([`${BANK_LEDGER}:${draft.amount}:0.0000`,
      `${INCOME_ACCOUNT}:0.0000:${draft.amount}`]);
    expect(cashBookLines(tw01, source!.journalId), 'one cash-book debit on the fund account').toEqual([
      `${fund.id}:${BANK_LEDGER}:${draft.amount}:0.0000`]);
    expect(arBalance(tw01), 'an other collection is not an AR collection').toEqual(ar);
    await expect(editor).toContainText(`#${source!.journalId}`);
    await expect(page.getByTestId(`fi-oc-row-${draft.id}`)).toContainText(`#${source!.journalId}`);
    await expect(page.getByTestId(`fi-oc-row-${draft.id}`)).toContainText('已過帳');
    await capture(page, '5.1-real-posted-light-zh-Hant');

    // The API re-read agrees with the screen and SQL.
    const detail = await json(apis.finance!.get(`${root}/ar/other-collections/${draft.id}`));
    expect(detail).toMatchObject({ status: 'Posted', journalId: source!.journalId, documentNo: draft.documentNo });
  });

  test('FI-OC-REAL-004 with one SYS step submit only waits; the manager approval posts it', async ({ page }) => {
    await setFlow('manager');
    const amount = 20_000 + Math.floor(Math.random() * 9_000);
    const reference = `E2E-OC-${run}-B`;
    const draft = await apiDraft(reference, amount);
    const ar = arBalance(tw01);
    await login(page);
    await page.goto('/ar/other-collections');
    await showOnly(page, reference);
    await page.getByTestId(`fi-oc-open-${draft.id}`).click();
    await page.getByTestId('fi-oc-submit').click();
    await expect(page.getByTestId('fi-oc-notice')).toContainText(`收款 ${draft.documentNo} 已送審，正在等待審批，尚未過帳。`);
    await expect(page.getByTestId('fi-oc-editor')).toContainText('待審批');
    await expect(page.getByTestId('fi-oc-withdraw')).toBeVisible();
    await expect(page.getByTestId('fi-oc-edit')).toHaveCount(0);
    expect(savedCollection(tw01, reference)).toMatchObject({ status: 'Pending', amount: exact(amount) });
    expect(savedSource(tw01, draft.id), 'pending approval has no GL effect').toBeUndefined();
    await expect(page.getByTestId(`fi-oc-row-${draft.id}`)).toContainText('待審批');
    await capture(page, '5.1-real-pending-light-zh-Hant');

    const [instance] = sql<{ id: number }>(`SELECT TOP 1 id FROM sys_approval_instance WHERE company_id = ${tw01}
      AND document_type = '${DOCUMENT_TYPE}' AND document_id = ${draft.id} ORDER BY id DESC`);
    expect(instance).toBeDefined();
    const pending = await json(apis.manager!.get(`${root}/sys/approvals/${instance!.id}`));
    const approved = await json(apis.manager!.post(`${root}/sys/approvals/${instance!.id}/approve`, {
      data: { comment: 'E2E 核准其他收款', version: pending.version } }));
    expect(approved.status).toBe('Approved');

    await page.getByTestId('fi-oc-search').click();
    await expect(page.getByTestId(`fi-oc-row-${draft.id}`)).toContainText('已過帳');
    expect(savedCollection(tw01, reference)).toMatchObject({ status: 'Posted' });
    const source = savedSource(tw01, draft.id);
    expect(source).toMatchObject({ amount: exact(amount), incomeAccountCode: INCOME_ACCOUNT, bankAccountId: fund.id });
    expect(journalLines(tw01, source!.journalId)).toEqual([`${BANK_LEDGER}:${exact(amount)}:0.0000`,
      `${INCOME_ACCOUNT}:0.0000:${exact(amount)}`]);
    expect(cashBookLines(tw01, source!.journalId)).toEqual([`${fund.id}:${BANK_LEDGER}:${exact(amount)}:0.0000`]);
    await expect(page.getByTestId(`fi-oc-row-${draft.id}`)).toContainText(`#${source!.journalId}`);
    expect(arBalance(tw01)).toEqual(ar);
  });

  test('FI-OC-REAL-005 a deposit reference already used on the fund account is refused with 409 beside the field', async ({ page }) => {
    expect(draftReference, 'FI-OC-REAL-002 must save the reference first').toBeDefined();
    allowedConsole.push(/Failed to load resource: the server responded with a status of 409/);
    await login(page);
    await page.goto('/ar/other-collections');
    await createOnScreen(page, `E2E 重複參考 ${run}`, draftReference!, 1_234);
    await expect(page.getByTestId('fi-oc-reference-error')).toContainText('這個資金帳戶的存入參考已被使用，請改用其他參考。');
    await expect(page.getByTestId('fi-oc-write-error'), 'the 409 reason is shown once, beside the field').toHaveCount(0);
    await expect(page.getByTestId('fi-oc-notice')).toHaveCount(0);
    await expect(page.getByTestId('fi-oc-reload'), 'a duplicate reference is fixed in place, not by reloading').toHaveCount(0);
    await expect(page.getByTestId('fi-oc-amount'), 'the typed value is kept for retry').toHaveValue('1234');
    expect(referenceCount(tw01, draftReference!), 'the refused create adds no row').toBe(1);
    await capture(page, '5.2-real-duplicate-reference-light-zh-Hant');
  });

  test('FI-OC-REAL-006 an unmapped category is refused at submit with 422; the draft stays unposted', async ({ page }) => {
    await setFlow('none');
    const reference = `E2E-OC-${run}-D`;
    const draft = await apiDraft(reference, 4_000, unmapped);
    const ar = arBalance(tw01);
    const journals = journalCount(tw01);
    allowedConsole.push(/Failed to load resource: the server responded with a status of 422/);
    await login(page);
    await page.goto('/ar/other-collections');
    await showOnly(page, reference);
    await expect(page.getByTestId(`fi-oc-map-${draft.id}`)).toHaveText('缺少收入科目對照，請聯絡科目設定人員');
    await page.getByTestId(`fi-oc-open-${draft.id}`).click();
    await page.getByTestId('fi-oc-submit').click();
    await expect(page.getByTestId('fi-oc-write-error')).toContainText('缺少收入科目對照；送審前請科目設定人員補上。');
    await expect(page.getByTestId('fi-oc-notice')).toHaveCount(0);
    await expect(page.getByTestId('fi-oc-submit')).toBeVisible();
    expect(savedCollection(tw01, reference)).toMatchObject({ status: 'Draft', version: draft.version });
    expect(savedSource(tw01, draft.id)).toBeUndefined();
    expect(savedMap(tw01, unmapped.id)).toBeUndefined();
    expect(journalCount(tw01)).toBe(journals);
    expect(sql<{ n: number }>(`SELECT COUNT(*) AS n FROM sys_approval_instance WHERE company_id = ${tw01}
      AND document_type = '${DOCUMENT_TYPE}' AND document_id = ${draft.id}`)[0]!.n, 'the SYS round is rolled back').toBe(0);
    expect(arBalance(tw01)).toEqual(ar);
    await capture(page, '5.3-real-mapping-missing-light-zh-Hant');
  });

  test('FI-OC-REAL-007 viewer reads collections and maps without any write action; the API refuses writes with 403', async ({ page }) => {
    const reference = `E2E-OC-${run}-D`;
    const saved = savedCollection(tw01, reference);
    expect(saved, 'FI-OC-REAL-006 must create the draft first').toBeDefined();
    const map = savedMap(tw01, mapped.id);
    await login(page, 'viewer');
    await openMenuGroup(page, 'layout-menu-fi');
    await page.getByTestId('layout-menu-fi-other-collections').click();
    await expect(page.getByTestId('fi-oc-create')).toHaveCount(0);
    await showOnly(page, reference);
    await expect(page.getByTestId(`fi-oc-row-${saved!.id}`)).toContainText(saved!.documentNo);
    await page.getByTestId(`fi-oc-open-${saved!.id}`).click();
    await expect(page.getByTestId('fi-oc-editor')).toContainText('草稿');
    for (const action of ['edit', 'submit', 'withdraw', 'delete']) await expect(page.getByTestId(`fi-oc-${action}`)).toHaveCount(0);
    await page.getByTestId('fi-oc-manage-map').click();
    await expect(page.getByTestId('fi-oc-map-readonly')).toBeVisible();
    await expect(page.getByTestId(`fi-oc-map-row-${mapped.id}`)).toContainText(INCOME_ACCOUNT);
    await expect(page.getByTestId(`fi-oc-map-edit-${mapped.id}`)).toHaveCount(0);
    // The API agrees: viewer cannot submit or remap, and nothing changed.
    const denied = await apis.viewer!.post(`${root}/ar/other-collections/${saved!.id}/submit`, { data: { version: saved!.version } });
    expect(denied.status()).toBe(403);
    const remap = await apis.viewer!.put(`${root}/gl/other-collection-account-map/${unmapped.id}`, { data: {
      version: 0, incomeAccountCode: INCOME_ACCOUNT } });
    expect(remap.status()).toBe(403);
    expect(savedCollection(tw01, reference)).toMatchObject({ status: 'Draft', version: saved!.version });
    expect(savedMap(tw01, mapped.id)).toEqual(map);
    expect(savedMap(tw01, unmapped.id)).toBeUndefined();
    await capture(page, '5.1-real-viewer-light-zh-Hant');
  });
});
