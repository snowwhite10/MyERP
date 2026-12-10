import { mkdir } from 'node:fs/promises';
import { expect, test, type Page } from '@playwright/test';
import { realApiLogin, type RealApiTokens } from '../support/real-api';
import { companyId, sql } from '../support/real-api-sql';

// WU-FI-009b3 (BI-SSTMT-REAL-001–002): client (7.20) and supplier (7.21) statement pages against the running API and
// SQL Server. Each page's saved manifest is read back with sqlcmd: partner kind, partner, period, currency and line
// count must equal the screen, and the export must name the same manifest.
// Run: & ./tools/scripts/Invoke-RealApiE2E.ps1 -Specs specs/real-api-bi-statements
const apiUrl = process.env['E2E_API_URL'];
const FROM = '2026-01-01';
const THROUGH = '2026-12-10';

type SavedManifest = { partnerKind: string; partnerId: number; companyId: number; fromDate: string; throughDate: string;
  baseCurrency: string; lineCount: number };

/** Screen money ('-6,100.5 TWD') as an exact 4-place scaled BigInt. */
function scaled(text: string): bigint {
  const [whole, fraction = ''] = text.replace(/[^0-9.-]/g, '').split('.');
  const sign = whole!.startsWith('-') ? -1n : 1n;
  return sign * (BigInt(whole!.replace('-', '') || '0') * 10000n + BigInt((fraction + '0000').slice(0, 4)));
}

const KINDS = [
  { id: 'BI-SSTMT-REAL-001', kind: 'client-statement', partnerKind: 'Customer', menu: 'layout-menu-bi-client-statement',
    heading: '客戶對帳單', partners: '/api/v1/md/customers', param: 'customerId', screen: '7.20' },
  { id: 'BI-SSTMT-REAL-002', kind: 'supplier-statement', partnerKind: 'Supplier', menu: 'layout-menu-bi-supplier-statement',
    heading: '供應商對帳單', partners: '/api/v1/md/suppliers', param: 'supplierId', screen: '7.21' },
] as const;

test.describe('真實 API BI 客戶／供應商對帳單（SQL 讀回雙斷言）', () => {
  test.describe.configure({ mode: 'serial' });
  test.skip(!apiUrl, '需要 E2E_API_URL：請用 tools/scripts/Invoke-RealApiE2E.ps1 執行');
  test.setTimeout(120_000);
  let tokens: RealApiTokens;
  let consoleErrors: string[];
  let serverErrors: string[];

  test.beforeAll(async () => {
    test.setTimeout(240_000); // realApiLogin may wait out the login rate-limit window
    // MANAGER holds every BI grant (incl. statement EXPORT) and every VIEW (incl. FI AR/AP.STATEMENT.VIEW).
    tokens = await realApiLogin(apiUrl!, 'manager', 'Demo@2026');
  });

  async function login(page: Page): Promise<void> {
    await page.addInitScript(([key, value]) => localStorage.setItem(key, value),
      ['myerp.auth.session', JSON.stringify({ ...tokens, username: 'manager' })]);
    await page.goto('/');
    await expect(page.getByTestId('layout-username')).toHaveText('manager');
    await expect(page.getByTestId('layout-company-select')).toContainText('TW01');
  }

  test.beforeEach(({ page }) => {
    consoleErrors = []; serverErrors = [];
    page.on('console', message => { if (message.type() === 'error') consoleErrors.push(message.text()); });
    page.on('pageerror', error => consoleErrors.push(error.message));
    page.on('response', response => { if (response.status() >= 500) serverErrors.push(`${response.status()} ${response.url()}`); });
  });

  test.afterEach(async ({ page }) => {
    expect(await page.locator('body').innerText()).not.toMatch(/\b(common|layout)\.[a-z][A-Za-z]+\.[a-z][A-Za-z.]+\b/);
    expect(serverErrors).toEqual([]);
    expect(consoleErrors).toEqual([]);
  });

  for (const k of KINDS) {
    test(`${k.id} ${k.kind} shows and exports the manifest SQL Server saved`, async ({ page }) => {
      await login(page);
      await page.getByTestId(k.menu).click();
      await expect(page).toHaveURL(new RegExp(`/bi/${k.kind}$`));
      await expect(page.getByRole('heading', { level: 1 })).toHaveText(k.heading);
      const partnerList = page.waitForResponse(r => r.url().includes(k.partners) && r.status() === 200);
      await page.getByTestId('bi-stmt-partner-pick').click();
      const firstPartner = ((await (await partnerList).json()) as { items: { id: number; code: string; name: string }[] }).items[0];
      expect(firstPartner, `${k.partnerKind} demo master data (run --seed)`).toBeDefined();
      await page.getByTestId(`erp-select-row-${firstPartner!.id}`).click();
      await page.getByTestId('erp-select-confirm').click();
      await page.getByTestId('bi-stmt-from').fill(FROM);
      await page.getByTestId('bi-stmt-through').fill(THROUGH);
      const read = page.waitForResponse(r => r.url().includes(`/api/v1/bi/reports/${k.kind}?`));
      await page.getByTestId('bi-stmt-load').click();
      const response = await read;
      expect(response.status()).toBe(200);
      expect(new URL(response.url()).searchParams.get(k.param)).toBe(String(firstPartner!.id));
      const manifestId = Number(/"manifestId":(\d+)/.exec(await response.text())![1]);
      await expect(page.getByTestId('bi-stmt-summary-partner')).toHaveText(`${firstPartner!.code} · ${firstPartner!.name}`);
      await expect(page.getByTestId('bi-stmt-error')).toHaveCount(0);

      const [saved] = sql<SavedManifest>(`SELECT partner_kind AS partnerKind, partner_id AS partnerId, company_id AS companyId,
        CONVERT(char(10), from_date, 23) AS fromDate, CONVERT(char(10), through_date, 23) AS throughDate,
        base_currency AS baseCurrency, line_count AS lineCount FROM ar_statement_manifest WHERE id = ${manifestId}`);
      expect(saved, `manifest ${manifestId} saved by FI`).toBeDefined();
      expect(saved).toEqual({ partnerKind: k.partnerKind, partnerId: firstPartner!.id, companyId: companyId('TW01'),
        fromDate: FROM, throughDate: THROUGH, baseCurrency: saved!.baseCurrency, lineCount: saved!.lineCount });
      await expect(page.getByTestId('bi-stmt-currency')).toHaveText(saved!.baseCurrency);
      await expect(page.getByTestId('bi-stmt-total')).toHaveText(String(saved!.lineCount));
      await expect(page.getByTestId('bi-stmt-period')).toHaveText(`${FROM} – ${THROUGH}`);
      if (k.partnerKind === 'Supplier') await expect(page.getByTestId('bi-stmt-credits')).toHaveCount(0);
      // UX P2 (009b3): the summary shows each component's signed effect, so the screen figures add up to the closing.
      const shown = async (id: string) => (await page.getByTestId(id).count()) ? scaled(await page.getByTestId(id).innerText()) : 0n;
      expect(await shown('bi-stmt-opening') + await shown('bi-stmt-charges') + await shown('bi-stmt-credits')
        + await shown('bi-stmt-allocations')).toBe(await shown('bi-stmt-closing'));

      const download = page.waitForEvent('download');
      await page.getByTestId('bi-stmt-export').click();
      expect((await download).suggestedFilename()).toBe(`${k.kind}-${manifestId}.csv`);
      await expect(page.getByTestId('bi-stmt-notice')).toBeVisible();
      const path = '../../tests/qa/BI/screenshots';
      await mkdir(path, { recursive: true });
      await page.screenshot({ path: `${path}/${k.screen}-real-exported.png`, fullPage: true, animations: 'disabled' });
    });
  }
});
