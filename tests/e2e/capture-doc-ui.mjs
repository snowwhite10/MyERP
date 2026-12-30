// Seeded, real API screenshots for WU-DOC-P1-UI-SHOTS. This is an artifact
// capture command, not an E2E test. The launcher supplies credentials in env.
// Usage: node capture-doc-ui.mjs [all|sys|lists|fi|md|bi|sd|forms|dialogs]
// MYERP_DOC_SHOT_MODE=layout writes the screen layout JSON of each interface (SRS 4.5 wireframes, ADR-295) and takes
// no screenshot: light theme only, so the screenshots of SDS 4.2 stay untouched.
import { chromium } from 'playwright';
import { mkdir, writeFile } from 'node:fs/promises';
import { resolve } from 'node:path';
import { extractLayout } from './extract-ui-layout.mjs';

const base = process.env.MYERP_DOC_SHOT_URL;
const username = process.env.MYERP_DOC_SHOT_USER;
const password = process.env.MYERP_DOC_SHOT_PASSWORD;
if (!base || !username || !password) throw new Error('Screenshot URL and seed credentials are required.');

const batch = process.argv[2] ?? 'all';
// Optional comma-separated interface IDs (MYERP_DOC_SHOT_ONLY=7.17,7.23) to re-take part of a batch.
const only = process.env.MYERP_DOC_SHOT_ONLY?.split(',').map(s => s.trim()).filter(Boolean);
const output = resolve('../../docs/05-doc-sources/ui-shots/system');
const layoutMode = process.env.MYERP_DOC_SHOT_MODE === 'layout';
const layoutOutput = resolve('../../docs/05-doc-sources/ui-shots/layout');
await mkdir(layoutMode ? layoutOutput : output, { recursive: true });
const browser = await chromium.launch();
try {
  const viewport = { width: 1280, height: 800 };
  const context = await browser.newContext({ locale: 'en-US', viewport, timezoneId: 'Asia/Kuala_Lumpur' });
  const page = await context.newPage();
  // A form left open by the previous capture may ask to keep unsaved changes; leave the page so the next goto loads.
  page.on('dialog', dialog => dialog.type() === 'beforeunload' ? dialog.accept() : dialog.dismiss());
  const serverErrors = [];
  page.on('response', response => {
    if (response.url().includes('/api/') && response.status() >= 500) {
      serverErrors.push(`${response.status()} ${new URL(response.url()).pathname}`);
    }
  });

  const locate = marker => marker.startsWith('css:') ? page.locator(marker.slice(4)).first() : page.getByTestId(marker);

  // opts.wide: a wide report table scrolls inside the page or pushes the page past the window (the top bar then stops at
  // 1280 px), so widen the window until every column shows, then restore it.
  async function widenToTable() {
    // A page's own .table-scroll wrapper (finance lists) also scrolls sideways. Columns can reflow after a resize, so
    // measure again until nothing overflows (at most 4 rounds).
    for (let round = 0; round < 4; round++) {
      const overflow = await page.evaluate(() => Math.max(0, document.documentElement.scrollWidth - document.documentElement.clientWidth,
        ...[...document.querySelectorAll('.ant-table-content, .ant-table-body, .table-scroll')].map(e => e.scrollWidth - e.clientWidth)));
      if (overflow <= 0) return;
      const current = page.viewportSize();
      await page.setViewportSize({ width: current.width + overflow + 16, height: viewport.height });
      await page.waitForTimeout(400); // nz-table recalculates its scroll width after the resize
    }
  }

  // opts.ready: marker of the loaded page when the data marker only appears after opts.prepare (for example a
  // report that shows rows only after Load). The theme switch reloads the page, so prepare runs after it.
  async function capture(id, path, marker, theme, opts = {}) {
    if (layoutMode && theme === 'dark') return;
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
    } else if (!layoutMode) { // layout mode never leaves the light theme, so it needs no reload
      await page.evaluate(() => localStorage.setItem('myerp.theme', 'light'));
      await page.reload();
      await target.waitFor({ state: 'visible', timeout: 15000 });
      await page.waitForFunction(() => !document.documentElement.classList.contains('erp-dark'));
    }
    if (opts.prepare) {
      await opts.prepare();
      await locate(marker).waitFor({ state: 'visible', timeout: 15000 });
    }
    // Dialogs load their options after opening (for example the company select of 7.65): wait until no spinner shows.
    try {
      await page.waitForFunction(() => !document.querySelector('.ant-select-arrow-loading, .ant-spin-spinning, .ant-btn-loading'), null, { timeout: 10000 });
    } catch { console.log(`  ${id} ${theme}: still loading after 10 s`); }
    if (opts.wide) await widenToTable();
    try {
      await save(id, theme);
    } finally {
      if (opts.wide) await page.setViewportSize(viewport);
    }
  }

  async function save(id, theme) {
    if (layoutMode) {
      await page.waitForTimeout(400); // dialog and chart entry animations
      await writeFile(resolve(layoutOutput, `${id}.json`), await extractLayout(page), 'utf8');
      console.log(`${id} layout`);
      return;
    }
    // A filled text field keeps its focus ring and a clicked button its hover colour: blur the field and park the
    // mouse on the empty bottom-right corner so the screenshot shows the resting state.
    await page.evaluate(() => { const el = document.activeElement; if (el instanceof HTMLInputElement || el instanceof HTMLTextAreaElement) el.blur(); });
    const size = page.viewportSize(); if (size) await page.mouse.move(size.width - 2, size.height - 2);
    // A modal's mask covers only the viewport, so a full-page shot would show an undimmed page below it.
    const modalOpen = await page.locator('.ant-modal-wrap:visible').count() > 0;
    await page.screenshot({ path: resolve(output, `${id}-normal-${theme}-en.png`), fullPage: !modalOpen, animations: 'disabled' });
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

  if ((batch === 'all' || batch === 'sys') && (!only?.length || only.includes('7.57'))) {
    await capture('7.57', '/login', 'login-page', 'light');
    await capture('7.57', '/login', 'login-page', 'dark');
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
    // The cards load independently; wait for the last ones (approved orders and low stock) too.
    for (const id of ['open-ar-value', 'approved-orders-value', 'low-stock-value']) await page.getByTestId(id).waitFor({ state: 'visible', timeout: 15000 });
  }
  const reportRow = prefix => `css:${rowsOf(prefix)}`;
  const loaded = (prefix, view) => ({ ready: `${prefix}-load`, prepare: report(prefix, view) });
  const picked = (prefix, pickId, keyword) => ({ ready: `${prefix}-load`, prepare: pickedReport(prefix, pickId, keyword) });
  const batches = {
    sys: [
      ['1.1', '/', 'home-title', both],
      ['1.2', '/change-password', 'password-current', both],
      ['1.3', '/personal-settings', 'personal-settings-page', both],
      ['7.53', '/sys/companies', 'sys-organization-row-MY01', both],
      ['7.54', '/sys/branches', 'sys-organization-row-KUL', both],
      ['7.55', '/sys/departments', 'sys-organization-row-ADM', both],
      ['7.59', '/sys/roles', 'sys-role-row-ADMIN', both],
      ['7.62', '/sys/number-rules', 'css:tr[data-testid^="sys-number-rule-row-"]', both],
    ],
    // Main list pages backed by seeded or real-API data in the Development database.
    // Dark variants only for the primary module lists (sprint rule: important pages).
    lists: [
      ['7.1', '/md/customers', dataRow, both],
      ['7.6', '/md/suppliers', dataRow, both],
      ['7.11', '/md/items', dataRow, both],
      ['7.17', '/md/warehouses', dataRow, both],
      ['7.20', '/md/fund-accounts', dataRow, both],
      ['7.26', '/md/customer-categories', dataRow, ['light']],
      ['7.86', '/md/asset-classes', dataRow, ['light']],
      ['7.38', '/md/income-expense-categories', dataRow, ['light']],
      ['7.41', '/md/uoms', dataRow, ['light']],
      ['7.44', '/md/settlement-methods', dataRow, ['light']],
      ['7.73', '/md/currencies', dataRow, ['light']],
      ['7.77', '/md/tax-codes', dataRow, ['light']],
      ['7.81', '/md/accounts', dataRow, ['light']],
      ['7.83', '/md/payment-terms', dataRow, ['light']],
      ['3.1', '/pur/purchase-orders', dataRow, both],
      ['3.4', '/pur/purchase-receipts', dataRow, both],
      ['3.16', '/pur/purchase-returns', dataRow, both],
      ['3.19', '/pur/purchase-invoices', dataRow, both],
      ['4.1', '/inv/stock-query', dataRow, both],
      ['4.19', '/inv/opening-stocks', dataRow, both],
      ['5.15', '/gl/periods', dataRow, both],
      ['5.17', '/gl/journals', dataRow, both],
    ],
    // FI receivable / payable list pages (light and dark: primary finance lists).
    fi: [
      ['5.1', '/ar/other-collections', dataRow, both, { wide: true }],
      ['5.4', '/ap/purchase-payments', dataRow, both, { wide: true }],
      ['5.7', '/ap/other-payments', dataRow, both, { wide: true }],
      ['5.10', '/ap/payment-settlements', dataRow, both, { wide: true }],
      ['5.12', '/ar/credit-limits', dataRow, both],
      ['5.21', '/ar/sales-collections', dataRow, both, { wide: true }],
      ['5.24', '/ar/collection-settlements', dataRow, both],
      ['5.26', '/ar/sales-sources', dataRow, both],
      ['5.28', '/ap/purchase-sources', dataRow, both],
    ],
    // Remaining MD and SYS lists; secondary pages are light only.
    md: [
      ['7.23', '/md/processes', dataRow, ['light']],
      ['7.29', '/md/supplier-categories', dataRow, ['light']],
      ['7.32', '/md/item-categories', dataRow, ['light']],
      ['7.35', '/md/item-brands', dataRow, ['light']],
      ['7.47', '/md/process-categories', dataRow, ['light']],
      ['7.61', '/sys/audit-logs', dataRow, ['light']],
      ['7.70', '/sys/notifications', dataRow, ['light']],
    ],
    // BI 7.x reports after Load with the demo date range; extra views of one report are light only.
    bi: [
      ['6.1', '/bi/purchase-order-tracking', reportRow('bi-pot'), both, { ...loaded('bi-pot'), wide: true }],
      ['6.2', '/bi/purchase-report', reportRow('bi-pur'), both, { ...loaded('bi-pur'), wide: true }],
      ['6.3', '/bi/purchase-report', reportRow('bi-pur'), ['light'], { ...loaded('bi-pur', 'purchase-by-product'), wide: true }],
      ['6.4', '/bi/purchase-report', reportRow('bi-pur'), ['light'], { ...loaded('bi-pur', 'purchase-by-supplier'), wide: true }],
      ['6.5', '/bi/sales-order-tracking', reportRow('bi-sot'), both, { ...loaded('bi-sot'), wide: true }],
      ['6.6', '/bi/sales-report', reportRow('bi-sal'), both, { ...loaded('bi-sal'), wide: true }],
      ['6.7', '/bi/sales-report', reportRow('bi-sal'), ['light'], { ...loaded('bi-sal', 'sales-by-product'), wide: true }],
      ['6.8', '/bi/sales-report', reportRow('bi-sal'), ['light'], { ...loaded('bi-sal', 'sales-by-client'), wide: true }],
      ['6.9', '/bi/inventory-report', reportRow('bi-inv'), both, { ...loaded('bi-inv'), wide: true }],
      ['6.10', '/bi/inventory-report', reportRow('bi-inv'), ['light'], { ...loaded('bi-inv', 'inventory-flow-detail'), wide: true }],
      ['6.11', '/bi/inventory-report', reportRow('bi-inv'), ['light'], { ...loaded('bi-inv', 'inventory-flow-summary'), wide: true }],
      ['6.12', '/bi/cash-book', reportRow('bi-cb'), both, picked('bi-cb', 'bi-cb-account-pick')],
      ['6.13', '/bi/ap-detail', reportRow('bi-fin'), both, { ...loaded('bi-fin'), wide: true }],
      ['6.14', '/bi/ar-detail', reportRow('bi-fin'), both, { ...loaded('bi-fin'), wide: true }],
      ['6.15', '/bi/client-statement', reportRow('bi-stmt'), both, picked('bi-stmt', 'bi-stmt-partner-pick')],
      ['6.16', '/bi/supplier-statement', reportRow('bi-stmt'), both, picked('bi-stmt', 'bi-stmt-partner-pick', 'S0005')],
      ['6.17', '/bi/other-income-expense', reportRow('bi-fin'), both, { ...loaded('bi-fin'), wide: true }],
      ['6.18', '/bi/dashboard', 'revenue-value', both, { ready: 'css:input[name="from"]', prepare: dashboard }],
    ],
  };
  // The newest demo document is a Draft: its detail shows the lifecycle buttons (ADR-309).
  const opened = marker => ({ ready: dataRow, prepare: async () => {
    await page.locator('tbody > tr.ant-table-row').first().getByRole('button').first().click();
    await page.getByTestId(marker).waitFor();
  } });
  // SD sales lists backed by real-API documents in the Development database.
  batches.sd = [
    ['2.1', '/sal/quotations', 'sd-quotation-delete', both, opened('sd-quotation-delete')],
    ['2.4', '/sal/orders', 'sd-order-delete', both, opened('sd-order-delete')],
    ['2.7', '/sal/deliveries', 'sd-delivery-print', both, opened('sd-delivery-print')],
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
    ['3.2', '/pur/purchase-orders/new', 'pur-po-form-save', both],
    ['3.3', '/pur/purchase-orders', 'pur-po-form-save', ['light'], edit('/pur/purchase-orders', 'pur-order-edit')],
    ['3.5', '/pur/purchase-receipts/new', 'pur-gr-form-save', both],
    ['3.6', '/pur/purchase-receipts', 'pur-gr-form-save', ['light'], edit('/pur/purchase-receipts', 'pur-receipt-edit')],
    ['3.8', '/pur/requisitions', dataRow, ['light']],
    ['3.9', '/pur/requisitions/new', 'pur-form-save', both],
    ['3.10', '/pur/requisitions', 'pur-form-save', ['light'], edit('/pur/requisitions')],
    ['3.11', '/pur/rfqs', 'pur-rfq-delete', ['light'], opened('pur-rfq-delete')],
    ['3.12', '/pur/rfqs/new', 'pur-rfq-form', both],
    ['3.13', '/pur/rfqs', 'pur-rfq-form', ['light'], edit('/pur/rfqs', 'pur-rfq-edit')],
    ['3.17', '/pur/purchase-returns/new', 'pur-rt-form-save', both],
    ['3.18', '/pur/purchase-returns', 'pur-rt-form-save', ['light'], edit('/pur/purchase-returns', 'pur-return-edit')],
    ['3.20', '/pur/purchase-invoices/new', 'pur-iv-form-save', both],
    ['3.21', '/pur/purchase-invoices', 'pur-iv-form-save', ['light'], edit('/pur/purchase-invoices', 'pur-invoice-edit')],
    ['4.2', '/inv/other-receipts/new', 'inv-receipt-save', both],
    ['4.3', '/inv/other-receipts', dataRow, ['light']],
    ['4.4', '/inv/other-receipts', 'inv-receipt-save', ['light'], edit('/inv/other-receipts')],
    ['4.5', '/inv/other-issues/new', 'inv-issue-save', both],
    ['4.6', '/inv/other-issues', dataRow, ['light']],
    ['4.7', '/inv/other-issues', 'inv-issue-save', ['light'], edit('/inv/other-issues')],
    ['4.8', '/inv/assemblies', dataRow, ['light']],
    ['4.9', '/inv/assemblies/new', 'inv-assembly-save', both],
    ['4.10', '/inv/assemblies', 'inv-assembly-save', ['light'], edit('/inv/assemblies')],
    ['4.11', '/inv/disassemblies', dataRow, ['light']],
    ['4.12', '/inv/disassemblies/new', 'inv-disassembly-save', both],
    ['4.13', '/inv/disassemblies', 'inv-disassembly-save', ['light'], edit('/inv/disassemblies')],
    ['4.14', '/inv/transfers/new', 'inv-transfer-save', both],
    ['4.15', '/inv/transfers', dataRow, ['light']],
    ['4.16', '/inv/transfers', 'inv-transfer-save', ['light'], edit('/inv/transfers')],
    // New stocktake: the scope step (Search creates the count snapshot, so it is not clicked).
    ['4.17', '/inv/stocktakes/new', 'inv-stocktake-create', both],
    ['4.20', '/inv/opening-stocks/new', 'inv-opening-submit', both],
    ['4.22', '/inv/stocktakes', dataRow, ['light']],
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

  // WU-DOC-P1-SDS-ALL-SHOTS: create／edit forms, dialogs and secondary pages that open from a list page. Each step
  // clicks an opener; nothing is saved or confirmed (the confirmation box of 7.66 is captured, then the page is left).
  const click = selector => async () => {
    const target = locate(selector);
    await target.waitFor({ state: 'visible', timeout: 15000 });
    await target.click();
  };
  // Row-level Edit button of shared setup pages that have no testid on it.
  const rowEdit = rowPrefix => `css:[data-testid^="${rowPrefix}"] :is(button, a):has-text("Edit")`;
  // Open documents one by one until the detail shows an enabled opener (only Draft documents can be edited), then click it.
  const firstOpen = (openSelector, opener, tries = 10) => async () => {
    const opens = page.locator(openSelector);
    await opens.first().waitFor({ state: 'visible', timeout: 15000 });
    const count = Math.min(await opens.count(), tries);
    for (let i = 0; i < count; i++) {
      await opens.nth(i).click();
      const target = page.getByTestId(opener);
      try { await target.waitFor({ state: 'visible', timeout: 3000 }); } catch { continue; }
      await target.click();
      return;
    }
    throw new Error(`no document offers ${opener}`);
  };
  const steps = (ready, ...actions) => ({ ready, prepare: async () => { for (const action of actions) await action(); } });
  const selectRows = 'css:[data-testid^="erp-select-row-"]';
  const modal = 'css:.ant-modal-content';
  batches.dialogs = [
    ['2.10', '/sal/quotations/new', selectRows, ['light'], steps('sd-quote-create-save',
      () => page.getByLabel('Currency code').first().fill('MYR'), click('sd-quote-create-customer-pick'))],
    ['2.3', '/sal/quotations', 'sd-quote-create-form', ['light'], edit('/sal/quotations', 'sd-quote-edit-link')],
    ['2.9', '/sal/deliveries', 'sd-delivery-edit-form', ['light'], edit('/sal/deliveries', 'sd-delivery-edit-link')],
    ['3.7', '/pur/purchase-orders/new', selectRows, ['light'], steps('pur-po-form-save', click('pur-po-form-supplier'))],
    ['3.14', '/pur/rfqs', 'pur-quotation-editor', ['light'], { rfq: 'pur-rfq-quotations', ready: 'css:[data-testid^="pur-quotation-row-"]',
      prepare: async () => {
        const row = page.locator('[data-testid^="pur-quotation-row-"]').first();
        const button = row.locator('button, a').first();
        await (await button.count() ? button : row).click();
        await click('pur-quotation-revise')();
      } }],
    ['3.15', '/pur/rfqs', 'pur-comparison', ['light'], { rfq: 'pur-rfq-comparison' }],
    ['4.18', '/inv/safety-stock', selectRows, ['light'], steps('inv-safety-page', click('inv-safety-new'), click('inv-safety-pick-item'))],
    ['4.21', '/inv/tracking', 'inv-tracking-page', ['light']],
    ['4.23', '/inv/valuations', 'inv-valuation-result', ['light'], { ready: 'inv-valuation-page', prepare: async () => {
      const item = page.getByTestId('inv-valuation-item');
      await page.waitForFunction(() => document.querySelector('[data-testid="inv-valuation-item"]')?.querySelectorAll('option').length > 1);
      await item.selectOption({ index: 1 });
      await page.getByTestId('inv-valuation-cutoff').fill('2026-12-31T23:59');
      await page.getByTestId('inv-valuation-search').click();
    } }],
    ['4.24', '/inv/safety-stock', 'inv-safety-table', ['light']],
    ['4.25', '/inv/reports/stock-flow', dataRow, ['light'], { ready: 'inv-flow-table', prepare: async () => {
      await page.getByTestId('inv-flow-from').fill(reportFrom);
      await page.getByTestId('inv-flow-to').fill(reportThrough);
      await page.getByTestId('inv-flow-search').click();
    } }],
    ['5.2', '/ar/other-collections', 'fi-oc-form', both, { ...steps(dataRow, click('fi-oc-create')), wide: true }],
    ['5.3', '/ar/other-collections', 'fi-oc-form', ['light'], { ...steps(dataRow, firstOpen('[data-testid^="fi-oc-open-"]', 'fi-oc-edit')), wide: true }],
    ['5.5', '/ap/purchase-payments', 'fi-pp-form', both, { ...steps(dataRow, click('fi-pp-create')), wide: true }],
    ['5.6', '/ap/purchase-payments', 'fi-pp-form', ['light'], { ...steps(dataRow, firstOpen('[data-testid^="fi-pp-open-"]', 'fi-pp-edit')), wide: true }],
    ['5.8', '/ap/other-payments', 'fi-op-form', both, { ...steps(dataRow, click('fi-op-create')), wide: true }],
    ['5.9', '/ap/other-payments', 'fi-op-form', ['light'], { ...steps(dataRow, firstOpen('[data-testid^="fi-op-open-"]', 'fi-op-edit')), wide: true }],
    ['5.11', '/ap/payment-settlements/new', 'fi-pset-form', both],
    ['5.13', '/ar/credit-limits', 'fi-credit-form', ['light'], steps(dataRow, click('fi-credit-create'))],
    ['5.14', '/ar/credit-limits', 'fi-credit-form', ['light'], steps(dataRow, click('css:[data-testid^="fi-credit-edit-"]'))],
    ['5.16', '/gl/periods', 'fi-gl-period-form', ['light'], steps(dataRow, click('css:[data-testid^="fi-gl-period-edit-"]'))],
    ['5.18', '/gl/sales-invoice-account-map', 'fi-sales-map-form', ['light']],
    ['5.19', '/gl/purchase-invoice-account-map', 'fi-purchase-map-form', ['light']],
    ['5.20', '/gl/sales-collection-account-map', 'fi-collection-map-form', ['light']],
    ['5.22', '/ar/sales-collections/new', 'fi-receipt-form', both],
    ['5.23', '/ar/sales-collections', 'fi-receipt-form', ['light'], steps(dataRow, click('css:[data-testid^="fi-receipt-edit-"]'))],
    ['5.25', '/ar/collection-settlements/new', 'fi-settle-form', ['light']],
    ['5.27', '/ap/other-payments', 'fi-op-map-panel', ['light'], { ...steps(dataRow, click('fi-op-manage-map')), wide: true }],
    ['5.29', '/gl/purchase-payment-account-map', 'fi-payment-map-form', ['light']],
    ['5.30', '/ar/other-collections', 'fi-oc-map-panel', ['light'], { ...steps(dataRow, click('fi-oc-manage-map')), wide: true }],
    // The seed leaves the opening of CASH02 as a Draft: its form shows the saved opening above the inputs.
    ['5.31', '/cm/cash-openings', 'fi-co-form', ['light'], { ready: 'fi-co-page', prepare: async () => {
      const fund = page.getByTestId('fi-co-fund');
      const option = fund.locator('option', { hasText: 'CASH02' });
      await option.waitFor({ state: 'attached', timeout: 15000 });
      await fund.selectOption(await option.getAttribute('value'));
      await click('fi-co-edit')();
    } }],
    ['7.2', '/md/customers', 'md-customer-form', both, steps(dataRow, click('md-customer-create'))],
    ['7.3', '/md/customers', 'md-customer-form', ['light'], steps(dataRow, click('css:[data-testid^="md-customer-edit-"]'))],
    ['7.4', '/md/customers', 'md-customer-contact-dialog', ['light'], steps(dataRow, click('css:[data-testid^="md-customer-contacts-"]'))],
    ['7.5', '/md/customers', modal, ['light'], steps(dataRow, click('md-customer-import-open'))],
    ['7.7', '/md/suppliers', 'md-supplier-form', both, steps(dataRow, click('md-supplier-create'))],
    ['7.8', '/md/suppliers', 'md-supplier-form', ['light'], steps(dataRow, click('css:[data-testid^="md-supplier-edit-"]'))],
    ['7.9', '/md/suppliers', 'md-supplier-contact-dialog', ['light'], steps(dataRow, click('css:[data-testid^="md-supplier-contacts-"]'))],
    ['7.10', '/md/suppliers', modal, ['light'], steps(dataRow, click('md-supplier-import-open'))],
    ['7.12', '/md/items', 'md-item-form', both, steps(dataRow, click('md-item-create'))],
    ['7.13', '/md/items', 'md-item-form', ['light'], steps(dataRow, click('css:[data-testid^="md-item-edit-"]'))],
    ['7.14', '/md/items', modal, ['light'], steps(dataRow, click('md-item-import-open'))],
    ['7.15', '/md/items', 'md-item-image-dialog', ['light'], steps(dataRow, click('css:[data-testid^="md-item-images-"]'))],
    ['7.16', '/md/items', 'md-item-attribute-dialog', ['light'], steps(dataRow, click('css:[data-testid^="md-item-attributes-"]'))],
    ['7.71', '/md/items', 'md-item-conversion-dialog', ['light'], steps(dataRow, click('css:[data-testid^="md-item-conversions-"]'))],
    ['7.18', '/md/warehouses', 'md-warehouse-form', ['light'], steps(dataRow, click('md-warehouse-create'))],
    ['7.19', '/md/warehouses', 'md-warehouse-form', ['light'], steps(dataRow, click('css:[data-testid^="md-warehouse-edit-"]'))],
    ['7.72', '/md/warehouses', 'md-location-dialog', ['light'], steps(dataRow, click('css:[data-testid^="md-warehouse-locations-"]'))],
    ['7.21', '/md/fund-accounts', 'md-fund-form', ['light'], steps(dataRow, click('md-fund-create'))],
    ['7.22', '/md/fund-accounts', 'md-fund-form', ['light'], steps(dataRow, click(rowEdit('md-fund-row-')))],
    ['7.24', '/md/processes', 'md-process-form', ['light'], steps(dataRow, click('md-process-create'))],
    ['7.25', '/md/processes', 'md-process-form', ['light'], steps(dataRow, click(rowEdit('md-process-row-')))],
    ['7.27', '/md/customer-categories', 'md-category-form', ['light'], steps(dataRow, click('md-category-create'))],
    ['7.28', '/md/customer-categories', 'md-category-form', ['light'], steps(dataRow, click('css:[data-testid^="md-category-edit-"]'))],
    ['7.87', '/md/asset-classes', 'md-category-form', ['light'], steps(dataRow, click('md-category-create'))],
    ['7.88', '/md/asset-classes', 'md-category-form', ['light'], steps(dataRow, click('css:[data-testid^="md-category-edit-"]'))],
    ['7.30', '/md/supplier-categories', 'md-category-form', ['light'], steps(dataRow, click('md-category-create'))],
    ['7.31', '/md/supplier-categories', 'md-category-form', ['light'], steps(dataRow, click('css:[data-testid^="md-category-edit-"]'))],
    ['7.33', '/md/item-categories', 'md-item-category-form', ['light'], steps(dataRow, click('md-item-category-create'))],
    ['7.34', '/md/item-categories', 'md-item-category-form', ['light'], steps(dataRow, click('css:[data-testid^="md-item-category-edit-"]'))],
    ['7.36', '/md/item-brands', 'md-category-form', ['light'], steps(dataRow, click('md-category-create'))],
    ['7.37', '/md/item-brands', 'md-category-form', ['light'], steps(dataRow, click('css:[data-testid^="md-category-edit-"]'))],
    ['7.39', '/md/income-expense-categories', 'md-fund-form', ['light'], steps(dataRow, click('md-fund-create'))],
    ['7.40', '/md/income-expense-categories', 'md-fund-form', ['light'], steps(dataRow, click(rowEdit('md-fund-row-')))],
    ['7.42', '/md/uoms', 'md-uom-form', ['light'], steps(dataRow, click('md-uom-create'))],
    ['7.43', '/md/uoms', 'md-uom-form', ['light'], steps(dataRow, click('css:[data-testid^="md-uom-edit-"]'))],
    ['7.45', '/md/settlement-methods', 'md-category-form', ['light'], steps(dataRow, click('md-category-create'))],
    ['7.46', '/md/settlement-methods', 'md-category-form', ['light'], steps(dataRow, click('css:[data-testid^="md-category-edit-"]'))],
    ['7.48', '/md/process-categories', 'md-process-form', ['light'], steps(dataRow, click('md-process-create'))],
    ['7.49', '/md/process-categories', 'md-process-form', ['light'], steps(dataRow, click(rowEdit('md-process-row-')))],
    ['7.74', '/md/currencies', 'md-currency-form', ['light'], steps(dataRow, click('md-currency-create'))],
    ['7.75', '/md/currencies', 'md-currency-form', ['light'], steps(dataRow, click('css:[data-testid^="md-currency-edit-"]'))],
    ['7.76', '/md/currencies', 'md-rate-dialog', ['light'], steps(dataRow, click('css:[data-testid^="md-currency-rates-"]'))],
    ['7.78', '/md/tax-codes', 'md-tax-code-form', ['light'], steps(dataRow, click('css:[data-testid^="md-tax-code-edit-"]'))],
    ['7.79', '/md/tax-codes', 'md-tax-rate-dialog', ['light'], steps(dataRow, click('css:[data-testid^="md-tax-code-rates-"]'))],
    ['7.80', '/md/tax-codes', 'md-tax-calc-form', ['light'], steps(dataRow, click('css:[data-testid^="md-tax-code-calc-"]'))],
    ['7.82', '/md/accounts', 'md-account-form', ['light'], steps(dataRow, click('css:[data-testid^="md-account-edit-"]'))],
    ['7.84', '/md/payment-terms', 'md-payment-term-form', ['light'], steps(dataRow, click('md-payment-term-create'))],
    ['7.85', '/md/payment-terms', 'md-payment-term-form', ['light'], steps(dataRow, click(rowEdit('md-payment-term-row-')))],
    ['7.50', '/sys/parameters', 'sys-parameters', ['light']],
    ['7.51', '/sys/print-settings', 'print-preview', ['light']],
    ['7.52', '/sys/logo-stamp', 'sys-company-images', ['light']],
    ['7.56', '/sys/users', 'sys-user-form', ['light'], steps('sys-user-table', click('sys-user-create'))],
    ['7.58', '/sys/users', 'sys-user-table', ['light']],
    ['7.60', '/sys/users', 'sys-user-permission-form', ['light'], steps('sys-user-table', click('css:[data-testid^="sys-user-permissions-"]'))],
    ['7.63', '/sys/approval-flows', 'sys-approval-flow-form', ['light'], steps('sys-approval-flow-create', click('sys-approval-flow-create'))],
    ['7.64', '/sys/approval-delegations', 'sys-approval-delegation-form', ['light'], steps('sys-approval-delegation-create', click('sys-approval-delegation-create'))],
    ['7.65', '/sys/approvals', 'sys-approval-task-table', ['light']],
    // Shared building blocks shown on a representative real screen.
    ['7.66', '/md/customer-categories', 'erp-message-dialog', ['light'], steps(dataRow, click('css:[data-testid^="md-category-delete-"]'))],
    ['7.67', '/inv/safety-stock', selectRows, ['light'], steps('inv-safety-page', click('inv-safety-new'), click('inv-safety-pick-warehouse'))],
    ['7.68', '/md/customers', dataRow, ['light']],
    ['7.69', '/sys/ip-whitelist', 'ip-form', ['light'], steps('ip-table', click('ip-create'))],
    ['7.70', '/sys/notifications', 'sys-notifications-table', ['light']],
  ];
  // Open a sent request for quotation (one with supplier quotations) and return the route behind its `opener` link.
  async function findRfqPath(opener, tries = 10) {
    await page.goto(`${base}/pur/rfqs`);
    const rows = page.locator('tbody > tr.ant-table-row');
    try { await rows.first().waitFor({ state: 'visible', timeout: 15000 }); } catch { return null; }
    const count = Math.min(await rows.count(), tries);
    for (let i = 0; i < count; i++) {
      await rows.nth(i).locator('button').first().click();
      const link = page.getByTestId(opener);
      try { await link.waitFor({ state: 'visible', timeout: 3000 }); } catch { continue; }
      if (await page.getByTestId('pur-rfq-edit').count()) continue; // Draft: not sent, no quotations yet
      return await link.getAttribute('href');
    }
    return null;
  }

  for (const [name, screens] of Object.entries(batches)) {
    if (batch !== 'all' && batch !== name) continue;
    for (let [id, path, marker, themes, opts] of screens) {
      if (only?.length && !only.includes(id)) continue;
      if (opts?.edit) {
        const found = await findEditPath(opts.edit.list, opts.edit.opener);
        if (!found) { skipped.push(`${id} no editable document in ${opts.edit.list}`); continue; }
        path = found.startsWith('http') ? new URL(found).pathname : found;
      }
      if (opts?.rfq) {
        const found = await findRfqPath(opts.rfq);
        if (!found) { skipped.push(`${id} no sent request for quotation in /pur/rfqs`); continue; }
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
