// Seeded, real API screenshots for WU-DOC-P1-UI-SHOTS. This is an artifact
// capture command, not an E2E test. The launcher supplies credentials in env.
// Usage: node capture-doc-ui.mjs [all|sys|lists|fi|md|bi]
import { chromium } from 'playwright';
import { mkdir } from 'node:fs/promises';
import { resolve } from 'node:path';

const base = process.env.MYERP_DOC_SHOT_URL;
const username = process.env.MYERP_DOC_SHOT_USER;
const password = process.env.MYERP_DOC_SHOT_PASSWORD;
if (!base || !username || !password) throw new Error('Screenshot URL and seed credentials are required.');

const batch = process.argv[2] ?? 'all';
const output = resolve('../../docs/05-doc-sources/ui-shots/system');
await mkdir(output, { recursive: true });
const browser = await chromium.launch();
try {
  const context = await browser.newContext({ locale: 'en-US', viewport: { width: 1280, height: 800 }, timezoneId: 'Asia/Taipei' });
  const page = await context.newPage();
  const serverErrors = [];
  page.on('response', response => {
    if (response.url().includes('/api/') && response.status() >= 500) {
      serverErrors.push(`${response.status()} ${new URL(response.url()).pathname}`);
    }
  });

  const locate = marker => marker.startsWith('css:') ? page.locator(marker.slice(4)).first() : page.getByTestId(marker);

  // opts.ready: marker of the loaded page when the data marker only appears after opts.prepare (for example a
  // report that shows rows only after Load). The theme switch reloads the page, so prepare runs after it.
  async function capture(id, path, marker, theme, opts = {}) {
    const target = locate(opts.ready ?? marker);
    await page.goto(`${base}${path}`);
    await target.waitFor({ state: 'visible', timeout: 15000 });
    await page.waitForFunction(() => document.documentElement.lang === 'en');
    if (theme === 'dark') {
      await page.evaluate(() => localStorage.setItem('myerp.theme', 'dark'));
      await page.reload();
      await target.waitFor({ state: 'visible', timeout: 15000 });
      await page.waitForFunction(() => document.documentElement.classList.contains('erp-dark') &&
        !!document.querySelector('link#erp-theme-dark')?.sheet);
    } else {
      await page.evaluate(() => localStorage.setItem('myerp.theme', 'light'));
      await page.reload();
      await target.waitFor({ state: 'visible', timeout: 15000 });
      await page.waitForFunction(() => !document.documentElement.classList.contains('erp-dark'));
    }
    if (opts.prepare) {
      await opts.prepare();
      await locate(marker).waitFor({ state: 'visible', timeout: 15000 });
    }
    await page.screenshot({ path: resolve(output, `${id}-normal-${theme}-en.png`), fullPage: true, animations: 'disabled' });
    console.log(`${id} ${theme}`);
  }

  const skipped = [];
  async function captureOrSkip(id, path, marker, themes, opts) {
    for (const theme of themes) {
      try {
        await capture(id, path, marker, theme, opts);
      } catch (error) {
        // A page without data stays MISSING in the inventory rather than becoming an empty-table image.
        skipped.push(`${id} ${theme} ${path}: ${String(error.message).split('\n')[0]}`);
      }
    }
  }

  if (batch === 'all' || batch === 'sys') {
    await capture('8.62', '/login', 'login-page', 'light');
    await capture('8.62', '/login', 'login-page', 'dark');
  }
  // localStorage is unavailable on about:blank, so open the app origin first.
  await page.goto(`${base}/login`);
  await page.evaluate(() => localStorage.setItem('myerp.theme', 'light'));
  await page.reload();
  await page.getByTestId('captcha-image').waitFor({ state: 'visible' });
  await page.getByTestId('login-username').fill(username);
  await page.getByTestId('login-password').fill(password);
  await page.getByTestId('captcha-input').fill('123456');
  await page.getByTestId('login-submit').click();
  await page.getByTestId('home-title').waitFor({ state: 'visible', timeout: 15000 });

  // nz-table also marks header rows (thead tr) as .ant-table-row, so only body rows prove data.
  const dataRow = 'css:tbody > tr.ant-table-row';
  const both = ['light', 'dark'];

  // BI reports: the seeded TW01 documents fall within this range (business dates 2026-11-15 .. 2026-12-19).
  const reportFrom = '2026-11-01';
  const reportThrough = '2026-12-31';
  const rowsOf = prefix => `[data-testid="${prefix}-table"] tbody > tr.ant-table-row`;
  async function runReport(prefix) {
    // AR / AP detail reports take one as-of date instead of a range.
    if (await page.getByTestId(`${prefix}-as-of`).count()) {
      await page.getByTestId(`${prefix}-as-of`).fill(reportThrough);
    } else {
      await page.getByTestId(`${prefix}-from`).fill(reportFrom);
      await page.getByTestId(`${prefix}-through`).fill(reportThrough);
    }
    await page.getByTestId(`${prefix}-load`).click();
    // Empty / error markers are screen-reader-only, so wait for attachment rather than visibility.
    const outcome = ['empty', 'error', 'input-error'].map(s => `[data-testid="${prefix}-${s}"]`).join(', ');
    await page.locator(`${rowsOf(prefix)}, ${outcome}`).first().waitFor({ state: 'attached', timeout: 15000 });
  }
  // Load the report, then optionally open another view of the same saved set and wait for its read.
  const report = (prefix, view) => async () => {
    await runReport(prefix);
    if (!view) return;
    const read = page.waitForResponse(r => r.url().includes(`/api/v1/bi/reports/${view}?`), { timeout: 15000 });
    await page.getByTestId(`${prefix}-view-${view}`).click();
    await read;
  };
  // Reports that need a picked partner / account: try the picker rows in order until one has report rows.
  const pickedReport = (prefix, pickId, tries = 8) => async () => {
    for (let i = 0; i < tries; i++) {
      await page.getByTestId(pickId).click();
      const rows = page.locator('[data-testid^="erp-select-row-"]');
      await rows.first().waitFor({ state: 'visible', timeout: 15000 });
      if (i >= await rows.count()) { await page.keyboard.press('Escape'); return; }
      await rows.nth(i).click();
      await page.getByTestId('erp-select-confirm').click();
      await runReport(prefix);
      if (await page.locator(rowsOf(prefix)).count()) return;
      const why = await page.locator(`[data-testid="${prefix}-error"], [data-testid="${prefix}-input-error"]`).allInnerTexts();
      console.log(`  ${prefix} picker row ${i}: no rows${why.length ? ` (${why.join(' / ')})` : ''}`);
    }
  };
  async function dashboard() {
    await page.locator('input[name="from"]').fill(reportFrom);
    await page.locator('input[name="through"]').fill(reportThrough);
    await page.locator('.filters button').click();
  }
  const reportRow = prefix => `css:${rowsOf(prefix)}`;
  const loaded = (prefix, view) => ({ ready: `${prefix}-load`, prepare: report(prefix, view) });
  const picked = (prefix, pickId) => ({ ready: `${prefix}-load`, prepare: pickedReport(prefix, pickId) });
  const batches = {
    sys: [
      ['1.2', '/', 'home-title', both],
      ['1.3', '/change-password', 'password-current', both],
      ['1.4', '/personal-settings', 'personal-settings-page', both],
      ['8.58', '/sys/companies', 'sys-organization-row-TW01', both],
      ['8.59', '/sys/branches', 'sys-organization-row-TPE', both],
      ['8.60', '/sys/departments', 'sys-organization-row-ADM', both],
      ['8.64', '/sys/roles', 'sys-role-row-ADMIN', both],
      ['8.67', '/sys/number-rules', 'css:tr[data-testid^="sys-number-rule-row-"]', both],
    ],
    // Main list pages backed by seeded or real-API data in the Development database.
    // Dark variants only for the primary module lists (sprint rule: important pages).
    lists: [
      ['8.1', '/md/customers', dataRow, both],
      ['8.6', '/md/suppliers', dataRow, both],
      ['8.11', '/md/items', dataRow, both],
      ['8.17', '/md/warehouses', dataRow, both],
      ['8.20', '/md/fund-accounts', dataRow, both],
      ['8.30', '/md/customer-categories', dataRow, ['light']],
      ['8.42', '/md/income-expense-categories', dataRow, ['light']],
      ['8.45', '/md/uoms', dataRow, ['light']],
      ['8.48', '/md/settlement-methods', dataRow, ['light']],
      ['8.79', '/md/currencies', dataRow, ['light']],
      ['8.83', '/md/tax-codes', dataRow, ['light']],
      ['8.87', '/md/accounts', dataRow, ['light']],
      ['8.89', '/md/payment-terms', dataRow, ['light']],
      ['4.1', '/pur/purchase-orders', dataRow, both],
      ['4.4', '/pur/purchase-receipts', dataRow, both],
      ['4.16', '/pur/purchase-returns', dataRow, both],
      ['4.19', '/pur/purchase-invoices', dataRow, both],
      ['5.1', '/inv/stock-query', dataRow, both],
      ['5.21', '/inv/opening-stocks', dataRow, both],
      ['6.20', '/gl/periods', dataRow, both],
      ['6.22', '/gl/journals', dataRow, both],
    ],
    // FI receivable / payable list pages (light and dark: primary finance lists).
    fi: [
      ['6.4', '/ar/other-collections', dataRow, both],
      ['6.7', '/ap/purchase-payments', dataRow, both],
      ['6.10', '/ap/other-payments', dataRow, both],
      ['6.15', '/ap/payment-settlements', dataRow, both],
      ['6.17', '/ar/credit-limits', dataRow, both],
      ['6.26', '/ar/sales-collections', dataRow, both],
      ['6.29', '/ar/collection-settlements', dataRow, both],
      ['6.31', '/ar/sales-sources', dataRow, both],
      ['6.33', '/ap/purchase-sources', dataRow, both],
    ],
    // Remaining MD and SYS lists; secondary pages are light only.
    md: [
      ['8.27', '/md/processes', dataRow, ['light']],
      ['8.33', '/md/supplier-categories', dataRow, ['light']],
      ['8.36', '/md/item-categories', dataRow, ['light']],
      ['8.39', '/md/item-brands', dataRow, ['light']],
      ['8.51', '/md/process-categories', dataRow, ['light']],
      ['8.66', '/sys/audit-logs', dataRow, ['light']],
      ['8.76', '/sys/notifications', dataRow, ['light']],
    ],
    // BI 7.x reports after Load with the demo date range; extra views of one report are light only.
    bi: [
      ['7.1', '/bi/purchase-order-tracking', reportRow('bi-pot'), both, loaded('bi-pot')],
      ['7.2', '/bi/purchase-report', reportRow('bi-pur'), both, loaded('bi-pur')],
      ['7.3', '/bi/purchase-report', reportRow('bi-pur'), ['light'], loaded('bi-pur', 'purchase-by-product')],
      ['7.4', '/bi/purchase-report', reportRow('bi-pur'), ['light'], loaded('bi-pur', 'purchase-by-supplier')],
      ['7.5', '/bi/sales-order-tracking', reportRow('bi-sot'), both, loaded('bi-sot')],
      ['7.6', '/bi/sales-report', reportRow('bi-sal'), both, loaded('bi-sal')],
      ['7.7', '/bi/sales-report', reportRow('bi-sal'), ['light'], loaded('bi-sal', 'sales-by-product')],
      ['7.8', '/bi/sales-report', reportRow('bi-sal'), ['light'], loaded('bi-sal', 'sales-by-client')],
      ['7.14', '/bi/inventory-report', reportRow('bi-inv'), both, loaded('bi-inv')],
      ['7.15', '/bi/inventory-report', reportRow('bi-inv'), ['light'], loaded('bi-inv', 'inventory-flow-detail')],
      ['7.16', '/bi/inventory-report', reportRow('bi-inv'), ['light'], loaded('bi-inv', 'inventory-flow-summary')],
      ['7.17', '/bi/cash-book', reportRow('bi-cb'), both, picked('bi-cb', 'bi-cb-account-pick')],
      ['7.18', '/bi/ap-detail', reportRow('bi-fin'), both, loaded('bi-fin')],
      ['7.19', '/bi/ar-detail', reportRow('bi-fin'), both, loaded('bi-fin')],
      ['7.20', '/bi/client-statement', reportRow('bi-stmt'), both, picked('bi-stmt', 'bi-stmt-partner-pick')],
      ['7.21', '/bi/supplier-statement', reportRow('bi-stmt'), both, picked('bi-stmt', 'bi-stmt-partner-pick')],
      ['7.22', '/bi/other-income-expense', reportRow('bi-fin'), both, loaded('bi-fin')],
      ['7.23', '/bi/dashboard', 'revenue-value', both, { ready: 'css:input[name="from"]', prepare: dashboard }],
    ],
  };
  // Optional comma-separated interface IDs (MYERP_DOC_SHOT_ONLY=7.17,7.23) to re-take part of a batch.
  const only = process.env.MYERP_DOC_SHOT_ONLY?.split(',').map(s => s.trim()).filter(Boolean);
  for (const [name, screens] of Object.entries(batches)) {
    if (batch !== 'all' && batch !== name) continue;
    for (const [id, path, marker, themes, opts] of screens) {
      if (only?.length && !only.includes(id)) continue;
      if (name === 'sys') {
        for (const theme of themes) await capture(id, path, marker, theme, opts);
      } else {
        await captureOrSkip(id, path, marker, themes, opts);
      }
    }
  }
  for (const line of skipped) console.log(`SKIPPED ${line}`);
  if (serverErrors.length) throw new Error(`API failures during capture: ${serverErrors.join(', ')}`);
  await context.close();
} finally {
  await browser.close();
}
