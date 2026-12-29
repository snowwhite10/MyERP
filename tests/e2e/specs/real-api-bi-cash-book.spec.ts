import { mkdir, readFile } from 'node:fs/promises';
import { expect, request, test, type APIRequestContext, type APIResponse, type Page } from '@playwright/test';
import { realApiLogin, type RealApiTokens } from '../support/real-api';
import { companyId, sql } from '../support/real-api-sql';

// REQ_F4116.4.1 (BI-CB-REAL-001–004): the Cash & Bank Report (6.12) against the running API and SQL Server. Arrange
// (admin, through the API only): a fresh TWD bank fund account, its opening dated yesterday, then posted other
// collections and payments dated today. Screen figures must equal sums of the saved cash-book lines.
// Run: & ./tools/scripts/Invoke-RealApiE2E.ps1 -Specs specs/real-api-bi-cash-book
const apiUrl = process.env['E2E_API_URL'];
const root = '/api/v1';
const REPORT = `${root}/bi/reports/cash-book`;
const day = (offset = 0) => new Date(Date.now() + (8 * 60 * 60 + offset * 24 * 60 * 60) * 1000).toISOString().slice(0, 10);
const TODAY = day();
const YESTERDAY = day(-1);
type User = 'admin' | 'manager' | 'finance' | 'sales';
type Ref = { id: number; code: string };
type Doc = { id: number; version: number; documentNo: string };

async function json(response: Promise<APIResponse>, status = 200): Promise<any> {
  const value = await response;
  expect(value.status(), await value.text()).toBe(status);
  return value.json();
}
const grouped = (exact: string) => {
  const [whole, fraction] = exact.split('.');
  const kept = fraction!.replace(/0+$/, '');
  return `${Number(whole).toLocaleString('en-US')}${kept ? `.${kept}` : ''} TWD`;
};
const POSTED = ['fi_cash_opening', 'fi_cash_book_line', 'gl_journal', 'gl_journal_line'];
const fingerprint = () => sql<Record<string, string>>(`SELECT ${POSTED.map(t =>
  `(SELECT CONCAT(COUNT_BIG(*), ':', CHECKSUM_AGG(BINARY_CHECKSUM(*))) FROM ${t}) AS ${t}`).join(', ')}`);
const lastId = (table: string) => sql<{ id: number }>(`SELECT ISNULL(MAX(id), 0) AS id FROM ${table}`)[0]!.id;

test.describe('真實 API 現金銀行報表（SQL 讀回雙斷言）', () => {
  test.describe.configure({ mode: 'serial' });
  test.skip(!apiUrl, '需要 E2E_API_URL：請用 tools/scripts/Invoke-RealApiE2E.ps1 執行');
  test.setTimeout(120_000);
  const run = `${Date.now() % 1_000_000_000}${Math.floor(Math.random() * 100)}`;
  const tokens = {} as Record<User, RealApiTokens>;
  const apis = {} as Record<User, APIRequestContext>;
  let company: number;
  let fund: Ref;
  let bare: Ref;
  let income: Ref;
  let expense: Ref;
  let posted: Doc[];
  let problems: string[];

  async function submit(path: string, doc: { id: number; version: number }): Promise<void> {
    const result = await json(apis.admin.post(`${root}${path}/${doc.id}/submit`, { data: { version: doc.version } }));
    expect(JSON.stringify(result), `${path}: this spec needs no active approval flow`).toContain('"status":"Approved"');
  }
  async function collect(amount: string, submitIt = true): Promise<Doc> {
    const doc: Doc = await json(apis.admin.post(`${root}/ar/other-collections`, { data: { payerDescription: `E2E ${run}`, incomeCategoryId: income.id,
      bankAccountId: fund.id, bankReference: `E2E-CB-${run}-C${amount}`, businessDate: TODAY, amount, remark: null } }), 201);
    if (submitIt) await submit('/ar/other-collections', doc);
    return doc;
  }
  async function pay(amount: string): Promise<Doc> {
    const doc: Doc = await json(apis.admin.post(`${root}/ap/other-payments`, { data: { payeeDescription: `E2E ${run}`, expenseCategoryId: expense.id,
      bankAccountId: fund.id, bankReference: `E2E-CB-${run}-P${amount}`, businessDate: TODAY, amount, remark: null } }), 201);
    await submit('/ap/other-payments', doc);
    return doc;
  }
  const read = (user: User, params: Record<string, string | number>, headers: Record<string, string> = {}) =>
    apis[user].get(REPORT, { params: { fundAccountId: fund.id, from: YESTERDAY, through: TODAY, ...params }, headers });

  test.beforeAll(async () => {
    test.setTimeout(300_000); // realApiLogin may wait out the login rate-limit window
    company = companyId('TW01');
    for (const user of ['admin', 'manager', 'finance', 'sales'] as const) {
      tokens[user] = await realApiLogin(apiUrl!, user, user === 'admin' ? 'az5911' : 'Demo@2026');
      apis[user] = await request.newContext({ baseURL: apiUrl, extraHTTPHeaders: {
        Authorization: `Bearer ${tokens[user].accessToken}`, 'X-Company-Id': String(company) } });
    }
    const account = (code: string) => sql<{ id: number }>(`SELECT id FROM md_account WHERE company_id = ${company} AND code = '${code}' AND is_deleted = 0`)[0]!.id;
    const currencyId = sql<{ id: number }>(`SELECT id FROM md_currency WHERE company_id = ${company} AND is_base = 1 AND is_deleted = 0`)[0]!.id;
    const newFund = (suffix: string) => json(apis.admin.post(`${root}/md/fund-accounts`, { data: { code: `E2ECB${suffix}${run}`,
      name: `E2E Cash Book ${suffix}${run}`, currencyId, fundType: 'Bank', bankName: 'E2E Bank', bankAccountNo: `${suffix}${run}`, ledgerAccountId: account('1102') } }), 201);
    fund = await newFund('A');
    bare = await newFund('B');
    const category = async (direction: 'Income' | 'Expense', map: string, field: string, code: string): Promise<Ref> => {
      const saved: Ref = await json(apis.admin.post(`${root}/md/income-expense-categories`, { data: { code: `E2ECB${direction[0]}${run}`,
        name: `E2E ${direction} ${run}`, direction, ledgerAccountId: null } }), 201);
      await json(apis.admin.put(`${root}/gl/${map}/${saved.id}`, { data: { version: 0, [field]: code } }));
      return saved;
    };
    income = await category('Income', 'other-collection-account-map', 'incomeAccountCode', '4101');
    expense = await category('Expense', 'other-payment-account-map', 'expenseAccountCode', '6102');
    const opening = await json(apis.admin.post(`${root}/cm/cash-openings`, { data: { fundAccountId: fund.id, effectiveDate: YESTERDAY,
      amount: '1000.25', offsetAccountId: account('3101') } }), 201);
    await submit('/cm/cash-openings', { id: fund.id, version: opening.version });
    posted = [await collect('2500.1'), await pay('300.05')];
    await collect('77', false); // stays Draft and must never reach the book
  });
  test.afterAll(async () => { await Promise.all(Object.values(apis).map(api => api.dispose())); });

  async function openReport(page: Page, username: User, from: string): Promise<void> {
    await page.addInitScript(([key, value]) => localStorage.setItem(key, value),
      ['myerp.auth.session', JSON.stringify({ ...tokens[username], username })]);
    await page.goto('/');
    await expect(page.getByTestId('layout-username')).toHaveText(username);
    await expect(page.getByTestId('layout-company-select')).toContainText('TW01');
    await page.goto('/bi/cash-book');
    await page.getByTestId('bi-cb-account-pick').click();
    await page.getByTestId('erp-select-keyword').fill(fund.code);
    await page.getByTestId('erp-select-search').click();
    await page.getByTestId(`erp-select-row-${fund.id}`).click();
    if (await page.getByTestId('erp-select-dialog').isVisible()) await page.getByTestId('erp-select-confirm').click();
    await expect(page.getByTestId('bi-cb-account')).toContainText(fund.code);
    await page.getByTestId('bi-cb-from').fill(from);
    await page.getByTestId('bi-cb-through').fill(TODAY);
    await page.getByTestId('bi-cb-load').click();
    await expect(page.getByTestId('bi-cb-summary')).toBeVisible();
  }

  test.beforeEach(({ page }) => {
    problems = [];
    page.on('console', message => { if (message.type() === 'error') problems.push(message.text()); });
    page.on('pageerror', error => problems.push(error.message));
    page.on('response', response => { if (response.status() >= 500) problems.push(`${response.status()} ${response.url()}`); });
  });
  test.afterEach(() => { expect(problems).toEqual([]); });

  test('BI-CB-REAL-001 the screen and the file equal the saved cash-book lines; reading changes nothing', async ({ page }) => {
    const before = fingerprint();
    const [lastManifest, lastAudit] = [lastId('ar_report_manifest'), lastId('sys_audit_log')];
    await openReport(page, 'manager', TODAY);
    const [saved] = sql<{ opening: string; debits: string; credits: string; closing: string; total: number }>(`SELECT
      CONVERT(varchar(40), SUM(CASE WHEN business_date < '${TODAY}' THEN debit - credit ELSE 0 END)) AS opening,
      CONVERT(varchar(40), SUM(CASE WHEN business_date = '${TODAY}' THEN debit ELSE 0 END)) AS debits,
      CONVERT(varchar(40), SUM(CASE WHEN business_date = '${TODAY}' THEN credit ELSE 0 END)) AS credits,
      CONVERT(varchar(40), SUM(debit - credit)) AS closing, SUM(CASE WHEN business_date = '${TODAY}' THEN 1 ELSE 0 END) AS total
      FROM fi_cash_book_line WHERE company_id = ${company} AND fund_account_id = ${fund.id}`);
    expect(saved).toEqual({ opening: '1000.2500', debits: '2500.1000', credits: '300.0500', closing: '3200.3000', total: 2 });
    for (const key of ['opening', 'debits', 'credits', 'closing'] as const) await expect(page.getByTestId(`bi-cb-${key}`)).toHaveText(grouped(saved![key]));
    await expect(page.getByTestId('bi-cb-total')).toHaveText('2');
    await expect(page.getByTestId('bi-cb-opening-date')).toHaveText(YESTERDAY);
    const sources = page.locator('[data-testid^="bi-cb-source-"]');
    await expect(sources).toHaveText([`${posted[0]!.documentNo}其他收款`, `${posted[1]!.documentNo}其他付款`]);
    expect(sql(`SELECT report_kind AS kind, company_id AS company, member_count AS members FROM ar_report_manifest WHERE id > ${lastManifest}`))
      .toEqual([{ kind: 'CashBook', company, members: 2 }]);

    const download = page.waitForEvent('download');
    await page.getByTestId('bi-cb-export').click();
    const file = await download;
    expect(file.suggestedFilename()).toBe(`cash-book-${fund.id}-${TODAY.replaceAll('-', '')}-${TODAY.replaceAll('-', '')}.csv`);
    await expect(page.getByTestId('bi-cb-notice')).toHaveText('已匯出 2 筆異動，連同期初與期末列。');
    const lines = (await readFile(await file.path(), 'utf8')).trim().split('\r\n').map(x => x.split(','));
    expect(lines).toHaveLength(5);
    expect(lines.slice(1).map(x => x.slice(8, 11).map(v => v && Number(v)))).toEqual([['', '', 1000.25], [2500.1, 0, 3500.35], [0, 300.05, 3200.3], [2500.1, 300.05, 3200.3]]);
    expect(sql(`SELECT JSON_VALUE(changes, '$.report') AS report, JSON_VALUE(changes, '$.rowCount') AS rows, company_id AS company
      FROM sys_audit_log WHERE id > ${lastAudit} AND category = 'SECURITY' AND action = 'EXPORT'`)).toEqual([{ report: 'cash-book', rows: '2', company }]);
    expect(fingerprint()).toEqual(before);
    const path = '../../tests/qa/BI/screenshots';
    await mkdir(path, { recursive: true });
    await page.screenshot({ path: `${path}/6.12-real-exported.png`, fullPage: true, animations: 'disabled' });
  });

  test('BI-CB-REAL-002 a later posting stays out of the frozen pages and appears in a new book and in the export', async ({ page }) => {
    const first = await json(read('manager', { pageSize: 1 }));
    expect(first).toMatchObject({ opening: 0, closing: 3200.3, totalRows: 3, pageNumber: 1 });
    expect(first.lines[0]).toMatchObject({ sourceType: 'CashOpening', debit: 1000.25, documentNo: null });
    await openReport(page, 'manager', YESTERDAY);
    await expect(page.getByTestId('bi-cb-closing')).toHaveText('3,200.3 TWD');
    await collect('10');

    const seen = [first.lines[0].journalLineId];
    let token: string | null = first.nextToken;
    while (token) {
      const next: any = await json(read('manager', { pageSize: 1, continuationToken: token }));
      expect(next).toMatchObject({ closing: 3200.3, totalRows: 3, expiresAt: first.expiresAt });
      seen.push(next.lines[0].journalLineId);
      token = next.nextToken;
    }
    expect(new Set(seen).size).toBe(3);
    expect(await json(read('manager', {}))).toMatchObject({ closing: 3210.3, totalRows: 4 });
    const download = page.waitForEvent('download');
    await page.getByTestId('bi-cb-export').click();
    await download;
    await expect(page.getByTestId('bi-cb-notice')).toContainText('已匯出 4 筆異動。檔案使用比畫面較新的截點');
    await expect(page.getByTestId('bi-cb-closing')).toHaveText('3,200.3 TWD');

    // The token only serves the same request.
    const bad = first.nextToken as string;
    for (const params of [{ pageSize: 2, continuationToken: bad }, { pageSize: 1, from: TODAY, continuationToken: bad },
      { pageSize: 1, continuationToken: `${bad.slice(0, -4)}AAAA` }]) {
      expect((await read('manager', params as unknown as Record<string, string | number>)).status(), JSON.stringify(params)).toBe(400);
    }
    expect((await read('admin', { pageSize: 1, continuationToken: bad })).status(), 'another user').toBe(400);
  });

  test('BI-CB-REAL-003 view does not grant export; no grant, no sign-in and another company are refused', async ({ page }) => {
    const lastAudit = lastId('sys_audit_log');
    await openReport(page, 'finance', TODAY);
    await expect(page.getByTestId('bi-cb-export')).toBeDisabled();
    await expect(page.getByTestId('bi-cb-export-reason')).toHaveText('匯出需要現金銀行報表匯出權限。');
    const params = { fundAccountId: fund.id, from: TODAY, through: TODAY };
    expect((await apis.finance.get(`${REPORT}/export`, { params })).status()).toBe(403);
    expect((await read('sales', {})).status()).toBe(403);
    const anonymous = await request.newContext({ baseURL: apiUrl });
    try { expect((await anonymous.get(REPORT, { params })).status()).toBe(401); } finally { await anonymous.dispose(); }
    const other = await read('admin', {}, { 'X-Company-Id': String(companyId('HK01')) });
    expect(other.status(), await other.text()).toBe(404);
    expect((await read('manager', { fundAccountId: 999_999_999 })).status()).toBe(404);
    expect(sql(`SELECT id FROM sys_audit_log WHERE id > ${lastAudit} AND category = 'SECURITY' AND action = 'EXPORT'`)).toEqual([]);
  });

  test('BI-CB-REAL-004 an unknown opening, an earlier start and invalid input are named, never a zero balance', async () => {
    const lastManifest = lastId('ar_report_manifest');
    for (const [params, status, code] of [
      [{ fundAccountId: bare.id }, 422, 'FI.CASH_BOOK.OPENING_MISSING'], [{ from: day(-2) }, 422, 'FI.CASH_BOOK.BEFORE_OPENING'],
      [{ from: day(-366) }, 400, null], [{ from: TODAY, through: YESTERDAY }, 400, null], [{ pageSize: 201 }, 400, null], [{ pageSize: 0 }, 400, null],
      [{ fundAccountId: 0 }, 400, null]] as const) {
      const body = await json(read('manager', params as unknown as Record<string, string | number>), status);
      if (code) expect(body.errorCode).toBe(code);
      expect(body).not.toHaveProperty('closing');
    }
    expect(lastId('ar_report_manifest'), 'a refusal saves no frozen set').toBe(lastManifest);
  });
});
