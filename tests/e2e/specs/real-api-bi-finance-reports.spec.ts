import { mkdir, readFile } from 'node:fs/promises';
import { expect, test, type Page } from '@playwright/test';
import { realApiLogin, type RealApiTokens } from '../support/real-api';
import { companyId, sql } from '../support/real-api-sql';

// WU-BI-001c-T (BI-FIN-REAL-001–004): AP detail (7.13), AR detail (7.14) and other income／expense (7.17) against the
// running API and SQL Server. Screen totals must equal sums taken straight from the posted tables, the export must hold
// the saved set and leave one audit row, and reading must not change any posted row.
// Run: & ./tools/scripts/Invoke-RealApiE2E.ps1 -Specs specs/real-api-bi-finance-reports
const apiUrl = process.env['E2E_API_URL'];
const taipei = (offsetDays = 0) => new Date(Date.now() + (8 * 60 * 60 + offsetDays * 24 * 60 * 60) * 1000).toISOString().slice(0, 10);
const TODAY = taipei();
const FROM = taipei(-365); // 366 days inclusive, the longest range allowed

/** Every number of a totals line ('原金額 16,800 · 貸項 0') as exact 4-place scaled text. */
const numbers = (text: string) => [...text.matchAll(/-?\d[\d,]*(?:\.\d+)?/g)].map(m => fixed(m[0].replaceAll(',', '')));
function fixed(value: string): string {
  const [whole, fraction = ''] = value.split('.');
  return `${whole || '0'}.${(fraction + '0000').slice(0, 4)}`;
}

type Expected = { a: string; b: string; d: string; total: number; flagged: number };
const money = (expression: string) => `CONVERT(varchar(40), CONVERT(decimal(19,4), ISNULL(${expression}, 0)))`;
const POSTED = ['ar_posted_receivable', 'ap_posted_payable', 'ar_credit_allocation', 'ar_collection_allocation', 'ap_payment_allocation',
  'ap_purchase_credit_allocation', 'ar_other_collection_source', 'ap_other_payment_source', 'gl_journal', 'gl_journal_line'];
const fingerprint = () => sql<Record<string, number>>(`SELECT ${POSTED.map(t =>
  `(SELECT CONCAT(COUNT_BIG(*), ':', CHECKSUM_AGG(BINARY_CHECKSUM(*))) FROM ${t}) AS ${t}`).join(', ')}`);

const arAp = (company: number, table: string, credit: string) => sql<Expected>(`SELECT ${money('SUM(p.original_base_amount)')} AS a,
  ${money(`(${credit})`)} AS b, ${money('SUM(p.open_base_amount)')} AS d, COUNT(*) AS total,
  ISNULL(SUM(CASE WHEN p.open_base_amount <> 0 THEN 1 ELSE 0 END), 0) AS flagged
  FROM ${table} p WHERE p.company_id = ${company} AND p.posting_date <= '${TODAY}'`)[0]!;

const REPORTS = [
  { id: 'BI-FIN-REAL-001', path: 'ap-detail', api: 'ap-details', heading: '應付帳款明細', screen: '7.13', kind: 'ApDetail', audit: 'FI.AP_DETAIL', extra: 10 },
  { id: 'BI-FIN-REAL-002', path: 'ar-detail', api: 'ar-details', heading: '應收帳款明細', screen: '7.14', kind: 'ArDetail', audit: 'FI.AR_DETAIL', extra: 10 },
  { id: 'BI-FIN-REAL-003', path: 'other-income-expense', api: 'other-income-expenses', heading: '其他收支明細', screen: '7.17', kind: 'OtherIncomeExpense',
    audit: 'FI.OTHER_INCOME_EXPENSE', extra: 7 },
] as const;

test.describe('真實 API BI 財務報表（SQL 讀回雙斷言）', () => {
  test.describe.configure({ mode: 'serial' });
  test.skip(!apiUrl, '需要 E2E_API_URL：請用 tools/scripts/Invoke-RealApiE2E.ps1 執行');
  test.setTimeout(120_000);
  let tokens: Record<'finance' | 'manager', RealApiTokens>;
  let problems: string[];

  test.beforeAll(async () => {
    test.setTimeout(240_000); // realApiLogin may wait out the login rate-limit window
    // FINANCE holds every FI grant including the exports; MANAGER only has VIEW on FI reports.
    tokens = { finance: await realApiLogin(apiUrl!, 'finance', 'Demo@2026'), manager: await realApiLogin(apiUrl!, 'manager', 'Demo@2026') };
  });

  async function login(page: Page, username: 'finance' | 'manager'): Promise<void> {
    await page.addInitScript(([key, value]) => localStorage.setItem(key, value),
      ['myerp.auth.session', JSON.stringify({ ...tokens[username], username })]);
    await page.goto('/');
    await expect(page.getByTestId('layout-username')).toHaveText(username);
    await expect(page.getByTestId('layout-company-select')).toContainText('TW01');
  }

  test.beforeEach(({ page }) => {
    problems = [];
    page.on('console', message => { if (message.type() === 'error') problems.push(message.text()); });
    page.on('pageerror', error => problems.push(error.message));
    page.on('response', response => { if (response.status() >= 500) problems.push(`${response.status()} ${response.url()}`); });
  });
  test.afterEach(() => { expect(problems).toEqual([]); });

  for (const r of REPORTS) {
    test(`${r.id} ${r.path} equals the posted rows and exports the saved set`, async ({ page }) => {
      const company = companyId('TW01');
      const other = r.kind === 'OtherIncomeExpense';
      const before = fingerprint();
      const lastManifest = sql<{ id: number }>('SELECT ISNULL(MAX(id), 0) AS id FROM ar_report_manifest')[0]!.id;
      const lastAudit = sql<{ id: number }>('SELECT ISNULL(MAX(id), 0) AS id FROM sys_audit_log')[0]!.id;
      await login(page, 'finance');
      await page.getByTestId(`layout-menu-bi-${r.path}`).click();
      await expect(page).toHaveURL(new RegExp(`/bi/${r.path}$`));
      await expect(page.getByRole('heading', { level: 1 })).toHaveText(r.heading);
      if (other) {
        await page.getByTestId('bi-fin-from').fill(FROM);
        await page.getByTestId('bi-fin-through').fill(TODAY);
      } else {
        await page.getByTestId('bi-fin-as-of').fill(TODAY);
        await page.getByTestId('bi-fin-zero-open').check();
      }
      const read = page.waitForResponse(x => x.url().includes(`/api/v1/fi/reports/${r.api}?`));
      await page.getByTestId('bi-fin-load').click();
      expect((await read).status()).toBe(200);
      await expect(page.getByTestId('bi-fin-summary')).toBeVisible();
      await expect(page.getByTestId('bi-fin-error')).toHaveCount(0);

      const shown = numbers(await page.getByTestId('bi-fin-totals').innerText());
      let total: number;
      if (other) {
        const side = (table: string) => sql<{ amount: string; rows: number }>(`SELECT ${money('SUM(amount)')} AS amount, COUNT(*) AS rows
          FROM ${table} WHERE company_id = ${company} AND business_date BETWEEN '${FROM}' AND '${TODAY}'`)[0]!;
        const income = side('ar_other_collection_source');
        const expense = side('ap_other_payment_source');
        total = income.rows + expense.rows;
        expect(shown.slice(0, 2)).toEqual([income.amount, expense.amount]);
        await expect(page.getByTestId('bi-fin-counts')).toHaveText(`收入 ${income.rows} 筆，支出 ${expense.rows} 筆`);
        const scaled = (value: string) => BigInt(value.replace('.', ''));
        expect(scaled(shown[2]!)).toBe(scaled(income.amount) - scaled(expense.amount));
      } else {
        const ar = r.kind === 'ArDetail';
        const table = ar ? 'ar_posted_receivable' : 'ap_posted_payable';
        const saved = arAp(company, table, ar
          ? `SELECT SUM(base_gross_amount) FROM ar_credit_allocation WHERE company_id = ${company}`
          : `SELECT SUM(base_amount) FROM ap_purchase_credit_allocation WHERE company_id = ${company}`);
        total = saved.total;
        expect([shown[0], shown[1], shown[3]]).toEqual([saved.a, saved.b, saved.d]);
        await expect(page.getByTestId('bi-fin-outstanding')).toHaveText(String(saved.flagged));
        await expect(page.locator('[data-testid^="bi-fin-source-"]').first()).toHaveText(ar ? '銷售發票' : '採購發票');
      }
      expect(total, 'demo and earlier real-API specs provide posted rows').toBeGreaterThan(0);
      await expect(page.getByTestId('bi-fin-total')).toHaveText(String(total));

      // Follow every page of the saved set; no page starts another set.
      const rows = page.locator('[data-testid^="bi-fin-row-"]');
      const seen = new Set<string>();
      for (let number = 1; ; number++) {
        await expect(page.getByTestId('bi-fin-page')).toHaveText(`第 ${number} 頁，共 ${Math.ceil(total / 50)} 頁`);
        for (const id of await rows.evaluateAll(list => list.map(x => x.getAttribute('data-testid')!))) seen.add(id);
        if (!(await page.getByTestId('bi-fin-next').isEnabled())) break;
        await page.getByTestId('bi-fin-next').click();
      }
      expect(seen.size).toBe(total);
      const manifests = sql<{ kind: string; companyId: number; members: number }>(`SELECT report_kind AS kind, company_id AS companyId,
        member_count AS members FROM ar_report_manifest WHERE id > ${lastManifest}`);
      expect(manifests).toEqual([{ kind: r.kind, companyId: company, members: total }]);

      const download = page.waitForEvent('download');
      await page.getByTestId('bi-fin-export').click();
      const file = await download;
      const compact = (date: string) => date.replaceAll('-', '');
      expect(file.suggestedFilename()).toBe(other ? `${r.path}-${compact(FROM)}-${compact(TODAY)}.csv` : `${r.path}-${compact(TODAY)}.csv`);
      await expect(page.getByTestId('bi-fin-notice')).toContainText(`已匯出 ${total} 筆`);
      expect((await readFile(await file.path(), 'utf8')).trim().split('\r\n')).toHaveLength(1 + total + r.extra);
      const audits = sql<{ report: string; rows: string; company: number }>(`SELECT JSON_VALUE(changes, '$.report') AS report,
        JSON_VALUE(changes, '$.rowCount') AS rows, company_id AS company FROM sys_audit_log
        WHERE id > ${lastAudit} AND category = 'SECURITY' AND action = 'EXPORT'`);
      expect(audits).toEqual([{ report: r.audit, rows: String(total), company }]);
      expect(fingerprint()).toEqual(before);
      expect(await page.locator('body').innerText()).not.toMatch(/\b(common|layout)\.[a-z][A-Za-z]+\.[a-z][A-Za-z.]+\b/);

      const path = '../../tests/qa/BI/screenshots';
      await mkdir(path, { recursive: true });
      await page.screenshot({ path: `${path}/${r.screen}-real-exported.png`, fullPage: true, animations: 'disabled' });
    });
  }

  test('BI-FIN-REAL-004 a manager reads the report but cannot export it on the page or through the API', async ({ page, request }) => {
    const lastAudit = sql<{ id: number }>('SELECT ISNULL(MAX(id), 0) AS id FROM sys_audit_log')[0]!.id;
    await login(page, 'manager');
    await page.goto('/bi/ap-detail');
    await page.getByTestId('bi-fin-as-of').fill(TODAY);
    const read = page.waitForResponse(x => x.url().includes('/api/v1/fi/reports/ap-details?'));
    await page.getByTestId('bi-fin-load').click();
    const exportToken = ((await (await read).json()) as { exportToken: string }).exportToken;
    await expect(page.getByTestId('bi-fin-summary')).toBeVisible();
    await expect(page.getByTestId('bi-fin-export')).toBeDisabled();
    await expect(page.getByTestId('bi-fin-export-reason')).toHaveText('匯出需要此報表的匯出權限。');
    const refused = await request.get(`${apiUrl}/api/v1/fi/reports/ap-details/export`, {
      headers: { Authorization: `Bearer ${tokens.manager.accessToken}`, 'X-Company-Id': String(companyId('TW01')) },
      params: { asOf: TODAY, includeZeroOpen: false, pageSize: 50, continuationToken: exportToken } });
    expect(refused.status()).toBe(403);
    expect(sql(`SELECT id FROM sys_audit_log WHERE id > ${lastAudit} AND category = 'SECURITY' AND action = 'EXPORT'`)).toEqual([]);
  });
});
