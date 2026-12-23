// Seeded, real API screenshots for WU-DOC-P1-UI-SHOTS. This is an artifact
// capture command, not an E2E test. The launcher supplies credentials in env.
// Usage: node capture-doc-ui.mjs [all|sys|lists|fi|md|bi|sd|forms]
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
  const context = await browser.newContext({ locale: 'en-US', viewport: { width: 1280, height: 800 }, timezoneId: 'Asia/Kuala_Lumpur' });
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

  // BI reports: the seeded MY01 documents fall within this range (business dates 2026-11-15 .. 2026-12-19).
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
  // Reports that need a picked partner / account: optionally narrow the picker by keyword (a partner known to have
  // posted activity), then try the picker rows in order until one has report rows.
  const pickedReport = (prefix, pickId, keyword, tries = 8) => async () => {
    for (let i = 0; i < tries; i++) {
      await page.getByTestId(pickId).click();
      const rows = page.locator('[data-testid^="erp-select-row-"]');
      await rows.first().waitFor({ state: 'visible', timeout: 15000 });
      if (keyword) {
        await page.getByTestId('erp-select-keyword').fill(keyword);
        await page.getByTestId('erp-select-search').click();
        await page.getByTestId('erp-select-table').getByText(keyword).first().waitFor({ state: 'visible', timeout: 15000 });
      }
      if (i >= await rows.count()) { await page.keyboard.press('Escape'); return; }
      await rows.nth(i).click();
      await page.getByTestId('erp-select-confirm').click();
      await runReport(prefix);
      if (await page.locator(rowsOf(prefix)).count()) return;
      const why = await page.locator(`[data-testid="${prefix}-error"], [data-testid="${prefix}-input-error"]`).allInnerTexts();
      console.log(`  ${prefix} picker row ${i}: no rows${why.length ? ` (${why.join(' / ')})` : ''}`);
    }
  };
  // Create pages that show their form only after a source document is chosen (SD delivery／invoice／return from a
  // sales order): pick the source rows in order until the form marker appears (an order without open balance shows
  // a warning instead). Nothing is saved.
  const sourced = (pickId, marker, tries = 8) => ({ ready: pickId, prepare: async () => {
    for (let i = 0; i < tries; i++) {
      await page.getByTestId(pickId).click();
      const rows = page.locator('[data-testid^="erp-select-row-"]');
      await rows.first().waitFor({ state: 'visible', timeout: 15000 });
      if (i >= await rows.count()) { await page.keyboard.press('Escape'); return; }
      await rows.nth(i).click();
      await page.getByTestId('erp-select-confirm').click();
      try { await page.getByTestId(marker).waitFor({ state: 'visible', timeout: 5000 }); return; } catch {
        console.log(`  ${pickId} source row ${i}: no form`);
      }
    }
  } });
  async function dashboard() {
    await page.locator('input[name="from"]').fill(reportFrom);
    await page.locator('input[name="through"]').fill(reportThrough);
    await page.locator('.filters button').click();
  }
  const reportRow = prefix => `css:${rowsOf(prefix)}`;
  const loaded = (prefix, view) => ({ ready: `${prefix}-load`, prepare: report(prefix, view) });
  const picked = (prefix, pickId, keyword) => ({ ready: `${prefix}-load`, prepare: pickedReport(prefix, pickId, keyword) });
  const batches = {
    sys: [
      ['1.2', '/', 'home-title', both],
      ['1.3', '/change-password', 'password-current', both],
      ['1.4', '/personal-settings', 'personal-settings-page', both],
      ['8.58', '/sys/companies', 'sys-organization-row-MY01', both],
      ['8.59', '/sys/branches', 'sys-organization-row-KUL', both],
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
      ['7.21', '/bi/supplier-statement', reportRow('bi-stmt'), both, picked('bi-stmt', 'bi-stmt-partner-pick', 'S0005')],
      ['7.22', '/bi/other-income-expense', reportRow('bi-fin'), both, loaded('bi-fin')],
      ['7.23', '/bi/dashboard', 'revenue-value', both, { ready: 'css:input[name="from"]', prepare: dashboard }],
    ],
  };
  // SD sales lists backed by real-API documents in the Development database.
  batches.sd = [
    ['2.1', '/sal/quotations', dataRow, both],
    ['2.4', '/sal/orders', dataRow, both],
    ['2.7', '/sal/deliveries', dataRow, both],
    ['2.11', '/sal/price-rules', dataRow, both],
    ['2.14', '/sal/invoices', dataRow, both],
    ['2.16', '/sal/returns', dataRow, both],
    // Create pages light and dark; edit pages light, opened from a row-level edit link (see findEditPath).
    // The create pages start with a fixed TWD default (backlog WU-SD-DEFAULT-CURRENCY); the demo company is Malaysian (ADR-294).
    ['2.2', '/sal/quotations/new', 'sd-quote-create-save', both, { prepare: () => page.getByLabel('Currency code').first().fill('MYR') }],
    ['2.5', '/sal/orders/new', 'sd-order-create-save', both, { prepare: () => page.getByTestId('sd-order-create-currency').fill('MYR') }],
    ['2.6', '/sal/orders', 'sd-order-create-save', ['light'], { edit: { list: '/sal/orders' } }],
    ['2.8', '/sal/deliveries/new', 'sd-delivery-create-save', both, sourced('sd-delivery-create-order-pick', 'sd-delivery-create-save')],
    ['2.12', '/sal/price-rules/new', 'sd-price-rule-form-save', both],
    ['2.13', '/sal/price-rules', 'sd-price-rule-form-save', ['light'], { edit: { list: '/sal/price-rules' } }],
    ['2.15', '/sal/invoices/new', 'sd-invoice-issue-form', both, sourced('sd-invoice-issue-order-pick', 'sd-invoice-issue-form')],
    ['2.17', '/sal/returns/new', 'sd-return-create-form', both, sourced('sd-return-create-order-pick', 'sd-return-create-form')],
  ];
  // PUR / INV document forms: create pages light and dark; edit pages light, opened from the first editable
  // list document (resolved below; a list without an editable document leaves the edit interface MISSING).
  // Remaining PUR / INV list pages are light only (secondary lists).
  const edit = (list, opener) => ({ edit: { list, opener } });
  batches.forms = [
    ['4.2', '/pur/purchase-orders/new', 'pur-po-form-save', both],
    ['4.3', '/pur/purchase-orders', 'pur-po-form-save', ['light'], edit('/pur/purchase-orders', 'pur-order-edit')],
    ['4.5', '/pur/purchase-receipts/new', 'pur-gr-form-save', both],
    ['4.6', '/pur/purchase-receipts', 'pur-gr-form-save', ['light'], edit('/pur/purchase-receipts', 'pur-receipt-edit')],
    ['4.8', '/pur/requisitions', dataRow, ['light']],
    ['4.9', '/pur/requisitions/new', 'pur-form-save', both],
    ['4.10', '/pur/requisitions', 'pur-form-save', ['light'], edit('/pur/requisitions')],
    ['4.11', '/pur/rfqs', dataRow, ['light']],
    ['4.12', '/pur/rfqs/new', 'pur-rfq-form', both],
    ['4.13', '/pur/rfqs', 'pur-rfq-form', ['light'], edit('/pur/rfqs', 'pur-rfq-edit')],
    ['4.17', '/pur/purchase-returns/new', 'pur-rt-form-save', both],
    ['4.18', '/pur/purchase-returns', 'pur-rt-form-save', ['light'], edit('/pur/purchase-returns', 'pur-return-edit')],
    ['4.20', '/pur/purchase-invoices/new', 'pur-iv-form-save', both],
    ['4.21', '/pur/purchase-invoices', 'pur-iv-form-save', ['light'], edit('/pur/purchase-invoices', 'pur-invoice-edit')],
    ['5.2', '/inv/other-receipts/new', 'inv-receipt-save', both],
    ['5.3', '/inv/other-receipts', dataRow, ['light']],
    ['5.4', '/inv/other-receipts', 'inv-receipt-save', ['light'], edit('/inv/other-receipts')],
    ['5.5', '/inv/other-issues/new', 'inv-issue-save', both],
    ['5.6', '/inv/other-issues', dataRow, ['light']],
    ['5.7', '/inv/other-issues', 'inv-issue-save', ['light'], edit('/inv/other-issues')],
    ['5.9', '/inv/assemblies', dataRow, ['light']],
    ['5.10', '/inv/assemblies/new', 'inv-assembly-save', both],
    ['5.11', '/inv/assemblies', 'inv-assembly-save', ['light'], edit('/inv/assemblies')],
    ['5.12', '/inv/disassemblies', dataRow, ['light']],
    ['5.13', '/inv/disassemblies/new', 'inv-disassembly-save', both],
    ['5.14', '/inv/disassemblies', 'inv-disassembly-save', ['light'], edit('/inv/disassemblies')],
    ['5.15', '/inv/transfers/new', 'inv-transfer-save', both],
    ['5.16', '/inv/transfers', dataRow, ['light']],
    ['5.17', '/inv/transfers', 'inv-transfer-save', ['light'], edit('/inv/transfers')],
    // New stocktake: the scope step (Search creates the count snapshot, so it is not clicked).
    ['5.18', '/inv/stocktakes/new', 'inv-stocktake-create', both],
    ['5.22', '/inv/opening-stocks/new', 'inv-opening-submit', both],
    ['5.24', '/inv/stocktakes', dataRow, ['light']],
  ];
  // Find the edit route of the first editable document: a row-level edit link, otherwise open rows one by one
  // until the detail panel shows the edit link (testid `opener`). Returns null when no document is editable.
  async function findEditPath(list, opener, tries = 10) {
    await page.goto(`${base}${list}`);
    const rows = page.locator('tbody > tr.ant-table-row');
    try { await rows.first().waitFor({ state: 'visible', timeout: 15000 }); } catch { return null; }
    const rowLink = page.locator('tbody a[href$="/edit"]').first();
    if (await rowLink.count()) return await rowLink.getAttribute('href');
    if (!opener) return null;
    const count = Math.min(await rows.count(), tries);
    for (let i = 0; i < count; i++) {
      await rows.nth(i).locator('button').first().click();
      const link = page.getByTestId(opener);
      try { await link.waitFor({ state: 'visible', timeout: 3000 }); } catch { continue; }
      return await link.getAttribute('href');
    }
    return null;
  }

  // Optional comma-separated interface IDs (MYERP_DOC_SHOT_ONLY=7.17,7.23) to re-take part of a batch.
  const only = process.env.MYERP_DOC_SHOT_ONLY?.split(',').map(s => s.trim()).filter(Boolean);
  for (const [name, screens] of Object.entries(batches)) {
    if (batch !== 'all' && batch !== name) continue;
    for (let [id, path, marker, themes, opts] of screens) {
      if (only?.length && !only.includes(id)) continue;
      if (opts?.edit) {
        const found = await findEditPath(opts.edit.list, opts.edit.opener);
        if (!found) { skipped.push(`${id} no editable document in ${opts.edit.list}`); continue; }
        path = found.startsWith('http') ? new URL(found).pathname : found;
      }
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
