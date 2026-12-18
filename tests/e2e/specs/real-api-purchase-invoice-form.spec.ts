import { mkdir } from 'node:fs/promises';
import { expect, request, test, type Page } from '@playwright/test';
import { chooseTheme } from '../support/fixtures';
import { realApiLogin, type RealApiTokens } from '../support/real-api';
import { companyId, sql, sqlArrange, utf16 } from '../support/real-api-sql';

// WU-PUR-008c2c (PUR-INV-REAL-008–011): screens 4.20 / 4.21 create and revise a purchase invoice against the running API
// and SQL Server. The Approved order and its Posted receipt lines are arranged with sqlcmd (ADR-204) under per-run document
// numbers; the invoice itself is only ever written through the form. Every screen amount is checked against the decimal
// values SQL Server saved (the server recomputes net / tax / gross to 4 places and rejects a mismatch).
// Run: & ./tools/scripts/Invoke-RealApiE2E.ps1 -Specs specs/real-api-purchase-invoice-form
const apiUrl = process.env['E2E_API_URL'];
const RUN = `RF2E-${Date.now().toString(36).toUpperCase()}`;
const SOURCE_DATE = '2026-11-26';
const INVOICE_DATE = '2026-11-28';
const NUMBER = `${RUN}-INV`;

type Arranged = { orderId: number; first: number; second: number };
type Header = { id: number; status: string; version: number; supplierId: number; orderId: number; currency: string; businessDate: string;
  net: string; tax: string; gross: string };
type Line = { lineNo: number; receiptLineId: number; quantity: string; unitPrice: string; taxRate: string; net: string; tax: string; gross: string };

const headers = () => sql<Header>(`SELECT id, status, version, supplier_id AS supplierId, purchase_order_id AS orderId, currency,
  CONVERT(varchar(10), business_date, 23) AS businessDate, CONVERT(varchar(40), total_net) AS net, CONVERT(varchar(40), total_tax) AS tax,
  CONVERT(varchar(40), total_gross) AS gross FROM pur_purchase_invoice WHERE supplier_invoice_number LIKE '${RUN}-%' ORDER BY id`);
const lines = (invoiceId: number) => sql<Line>(`SELECT line_no AS [lineNo], receipt_line_id AS receiptLineId,
  CONVERT(varchar(40), quantity) AS quantity, CONVERT(varchar(40), unit_price) AS unitPrice, CONVERT(varchar(40), tax_rate_percent) AS taxRate,
  CONVERT(varchar(40), net) AS net, CONVERT(varchar(40), tax) AS tax, CONVERT(varchar(40), gross) AS gross
  FROM pur_purchase_invoice_line WHERE invoice_id = ${invoiceId} ORDER BY line_no`);
const reservedTotal = (a: Arranged) => sql<{ q: string }>(`SELECT CONVERT(varchar(40), SUM(matched_reserved + posted_invoiced)) AS q
  FROM pur_purchase_receipt_line WHERE id IN (${a.first}, ${a.second})`)[0]!.q;

async function capture(page: Page, name: string): Promise<void> {
  const directory = '../../tests/qa/PUR/screenshots';
  await mkdir(directory, { recursive: true });
  await expect(page.getByTestId('erp-select-dialog')).toHaveCount(0);
  await expect(page.locator('.ant-spin-spinning')).toHaveCount(0);
  await page.screenshot({ path: `${directory}/${name}.png`, fullPage: true, animations: 'disabled' });
}

test.describe('真實 API 採購發票建立／修訂表單（畫面金額＝SQL 保存值）', () => {
  test.describe.configure({ mode: 'serial' });
  test.skip(!apiUrl, '需要 E2E_API_URL：請用 tools/scripts/Invoke-RealApiE2E.ps1 執行');
  test.setTimeout(180_000);

  const tokens: Partial<Record<'purchase' | 'viewer', RealApiTokens>> = {};
  let company = 0; let supplierId = 0; let supplierLabel = ''; let source: Arranged;
  const orderNo = `${RUN}-PO`;
  let consoleErrors: string[]; let serverErrors: string[]; let allowedConsole: RegExp[];

  test.beforeAll(async () => {
    test.setTimeout(240_000); // realApiLogin may wait out the login rate-limit window
    tokens.purchase = await realApiLogin(apiUrl!, 'purchase', 'Demo@2026');
    tokens.viewer = await realApiLogin(apiUrl!, 'viewer', 'Demo@2026');
    company = companyId('TW01');
    const supplier = sql<{ id: number; code: string; nameHex: string }>(`SELECT TOP 1 id, code,
      CONVERT(varchar(max), CONVERT(varbinary(max), name), 2) AS nameHex FROM md_supplier
      WHERE company_id = ${company} AND is_deleted = 0 ORDER BY id`)[0];
    const items = sql<{ id: number }>(`SELECT TOP 2 id FROM md_item WHERE company_id = ${company} AND is_deleted = 0 ORDER BY id`);
    const userId = sql<{ id: number }>(`SELECT id FROM sys_user WHERE normalized_username = 'PURCHASE'`)[0]!.id;
    expect(supplier, 'TW01 supplier: run --seed').toBeTruthy();
    expect(items, 'TW01 items: run --seed').toHaveLength(2);
    supplierId = supplier!.id; supplierLabel = `${supplier!.code} · ${utf16(supplier!.nameHex)} · TWD`;
    const [a, b] = items.map(x => x.id);
    // One Approved order with two lines (1.005 TWD at 5 %, 12.345678 TWD at 0 %) and one Posted receipt of 10 and 5.
    // Filtered unique indexes on document_no need QUOTED_IDENTIFIER ON, which sqlcmd leaves OFF.
    source = sqlArrange<Arranged>(`SET QUOTED_IDENTIFIER ON;
      DECLARE @o bigint, @l1 bigint, @l2 bigint, @r bigint, @r1 bigint, @r2 bigint;
      INSERT dbo.pur_purchase_order(company_id, document_no, business_date, supplier_id, currency, base_currency_code, exchange_rate, status,
        is_deleted, created_at, created_by, version)
        VALUES (${company}, '${orderNo}', '${SOURCE_DATE}', ${supplierId}, 'TWD', 'TWD', 1, 'Approved', 0, '${SOURCE_DATE}', ${userId}, 1);
      SET @o = SCOPE_IDENTITY();
      INSERT dbo.pur_purchase_order_line(company_id, purchase_order_id, line_no, material_id, quantity, unit_price, tax_rate_percent,
        created_at, created_by, version) VALUES (${company}, @o, 1, ${a}, 10, 1.005, 5, '${SOURCE_DATE}', ${userId}, 1);
      SET @l1 = SCOPE_IDENTITY();
      INSERT dbo.pur_purchase_order_line(company_id, purchase_order_id, line_no, material_id, quantity, unit_price, tax_rate_percent,
        created_at, created_by, version) VALUES (${company}, @o, 2, ${b}, 5, 12.345678, 0, '${SOURCE_DATE}', ${userId}, 1);
      SET @l2 = SCOPE_IDENTITY();
      INSERT dbo.pur_purchase_receipt(company_id, document_no, business_date, purchase_order_id, supplier_id, currency, status, is_deleted,
        created_at, created_by, version)
        VALUES (${company}, N'${RUN}-GR', '${SOURCE_DATE}', @o, ${supplierId}, 'TWD', 'Posted', 0, '${SOURCE_DATE}', ${userId}, 1);
      SET @r = SCOPE_IDENTITY();
      INSERT dbo.pur_purchase_receipt_line(company_id, purchase_receipt_id, purchase_order_line_id, line_no, material_id, posted_received,
        posted_returned, pending_return_reserved, posted_invoiced, matched_reserved, created_at, created_by, version)
        VALUES (${company}, @r, @l1, 1, ${a}, 10, 0, 0, 0, 0, '${SOURCE_DATE}', ${userId}, 1); SET @r1 = SCOPE_IDENTITY();
      INSERT dbo.pur_purchase_receipt_line(company_id, purchase_receipt_id, purchase_order_line_id, line_no, material_id, posted_received,
        posted_returned, pending_return_reserved, posted_invoiced, matched_reserved, created_at, created_by, version)
        VALUES (${company}, @r, @l2, 2, ${b}, 5, 0, 0, 0, 0, '${SOURCE_DATE}', ${userId}, 1); SET @r2 = SCOPE_IDENTITY()`,
    'SELECT @o AS orderId, @r1 AS first, @r2 AS second')[0]!;
  });

  async function login(page: Page, username: 'purchase' | 'viewer'): Promise<void> {
    await page.addInitScript(([key, value]) => localStorage.setItem(key, value),
      ['myerp.auth.session', JSON.stringify({ ...tokens[username], username })]);
    await page.goto('/');
    await expect(page.getByTestId('layout-username')).toHaveText(username);
    await expect(page.getByTestId('layout-company-select')).toContainText('TW01');
  }

  async function pickOrder(page: Page): Promise<void> {
    await page.getByTestId('pur-iv-form-order').click();
    await page.getByTestId('erp-select-keyword').fill(orderNo);
    await page.getByTestId('erp-select-search').click();
    await page.getByTestId(`erp-select-row-${source.orderId}`).click();
    await page.getByTestId('erp-select-confirm').click();
    await expect(page.getByTestId('erp-select-dialog')).toHaveCount(0);
  }

  async function openList(page: Page): Promise<void> {
    await page.goto('/pur/purchase-invoices');
    await page.getByTestId('pur-invoice-keyword').fill(RUN);
    await page.getByTestId('pur-invoice-search').click();
  }

  test.beforeEach(({ page }) => {
    consoleErrors = []; serverErrors = []; allowedConsole = [];
    page.on('console', message => { if (message.type() === 'error') consoleErrors.push(message.text()); });
    page.on('pageerror', error => consoleErrors.push(error.message));
    page.on('response', response => { if (response.status() >= 500) serverErrors.push(`${response.status()} ${response.url()}`); });
  });

  test.afterEach(async ({ page }) => {
    expect(await page.locator('body').innerText()).not.toMatch(/\b(pur|common|layout|errors)\.[a-z][A-Za-z]+\.[a-z][A-Za-z.]+\b/);
    expect(serverErrors).toEqual([]);
    expect(consoleErrors.filter(message => !allowedConsole.some(pattern => pattern.test(message)))).toEqual([]);
  });

  test('PUR-INV-REAL-008 the 4.20 form saves one Draft whose saved amounts equal the screen, without reserving the receipt', async ({ page }) => {
    await login(page, 'purchase');
    await openList(page);
    await page.getByTestId('pur-invoice-new').click();
    const form = page.getByTestId('pur-iv-form');
    await pickOrder(page);
    await expect(form.getByTestId('pur-iv-form-supplier')).toHaveText(supplierLabel);
    await expect(form.getByTestId('pur-iv-form-open-0')).toHaveText('已收 10 · 已退 0 · 待退 0 · 已開票 0 · 比對預留 0 · 可開票 10');
    await expect(form.getByTestId('pur-iv-form-price-0')).toHaveValue('1.005');
    await expect(form.getByTestId('pur-iv-form-price-1')).toHaveValue('12.345678');
    await expect(form.getByTestId('pur-iv-form-rate-0')).toHaveValue('5');
    await form.getByTestId('pur-iv-form-number').fill(NUMBER);
    await form.getByTestId('pur-iv-form-date').fill(INVOICE_DATE);
    await form.getByTestId('pur-iv-form-quantity-0').fill('3');
    await form.getByTestId('pur-iv-form-quantity-1').fill('2.5');
    await form.getByTestId('pur-iv-form-price-1').fill('12.5');
    await expect(form.getByTestId('pur-iv-form-amounts-0')).toHaveText('未稅 3.015 · 稅額 0.1508 · 含稅 3.1658 TWD');
    await expect(form.getByTestId('pur-iv-form-amounts-1')).toHaveText('未稅 31.25 · 稅額 0 · 含稅 31.25 TWD');
    await expect(form.getByTestId('pur-iv-form-total-gross')).toHaveText('34.4158 TWD');
    await capture(page, '4.20-real-filled-light-zh-Hant');
    await form.getByTestId('pur-iv-form-save').click();
    await expect(page.getByText(`採購發票 ${NUMBER} 已儲存為草稿（2 行）。比對前不會預留收貨數量。`)).toBeVisible();
    await expect(page.getByTestId('pur-invoice-detail')).toHaveAttribute('aria-label', NUMBER);
    await expect(page.getByTestId('pur-invoice-detail-status')).toHaveText('草稿');
    await expect(page.getByTestId('pur-invoice-detail')).toContainText('34.4158');

    // Data: exactly one Draft with the screen's 4-place amounts; the receipt lines keep nothing reserved or invoiced.
    const [saved, ...more] = headers();
    expect(more).toEqual([]);
    expect(saved).toMatchObject({ status: 'Draft', version: 1, supplierId, orderId: source.orderId, currency: 'TWD',
      businessDate: INVOICE_DATE, net: '34.2650', tax: '0.1508', gross: '34.4158' });
    expect(lines(saved!.id)).toEqual([
      { lineNo: 1, receiptLineId: source.first, quantity: '3.000000', unitPrice: '1.005000', taxRate: '5.0000',
        net: '3.0150', tax: '0.1508', gross: '3.1658' },
      { lineNo: 2, receiptLineId: source.second, quantity: '2.500000', unitPrice: '12.500000', taxRate: '0.0000',
        net: '31.2500', tax: '0.0000', gross: '31.2500' }]);
    expect(Number(reservedTotal(source))).toBe(0);
    await capture(page, '4.20-real-saved-light-zh-Hant');
  });

  test('PUR-INV-REAL-009 the 4.21 form revises the Draft from its detail and SQL keeps the new version and amounts', async ({ page }) => {
    const before = headers()[0]!;
    await login(page, 'purchase');
    await openList(page);
    await page.getByTestId(`pur-invoice-view-${before.id}`).click();
    await page.getByTestId('pur-invoice-edit').click();
    const form = page.getByTestId('pur-iv-form');
    await expect(form.getByTestId('pur-iv-form-title')).toHaveText(`修改採購發票 ${NUMBER}`);
    await expect(form.getByTestId('pur-iv-form-order-locked')).toContainText(orderNo);
    await expect(form.getByTestId('pur-iv-form-quantity-0')).toHaveValue('3');
    await expect(form.getByTestId('pur-iv-form-price-1')).toHaveValue('12.5');
    await form.getByTestId('pur-iv-form-quantity-0').fill('4');
    await form.getByTestId('pur-iv-form-price-1').fill('12.345678');
    await expect(form.getByTestId('pur-iv-form-amounts-0')).toHaveText('未稅 4.02 · 稅額 0.201 · 含稅 4.221 TWD');
    await expect(form.getByTestId('pur-iv-form-amounts-1')).toHaveText('未稅 30.8642 · 稅額 0 · 含稅 30.8642 TWD');
    await expect(form.getByTestId('pur-iv-form-total-gross')).toHaveText('35.0852 TWD');
    await chooseTheme(page, 'dark'); await capture(page, '4.21-real-filled-dark-zh-Hant'); await chooseTheme(page, 'light');
    await form.getByTestId('pur-iv-form-save').click();
    await expect(page.getByText(`採購發票 ${NUMBER} 修改已儲存（2 行）。`)).toBeVisible();
    await expect(page.getByTestId('pur-invoice-detail')).toContainText('35.0852');

    // Data: same invoice, version +1, half-away-from-zero 30.864195 → 30.8642 exactly as the screen showed.
    const [saved, ...more] = headers();
    expect(more).toEqual([]);
    expect(saved).toMatchObject({ id: before.id, status: 'Draft', version: before.version + 1, net: '34.8842', tax: '0.2010',
      gross: '35.0852' });
    expect(lines(saved!.id).map(l => [l.lineNo, l.receiptLineId, l.quantity, l.unitPrice, l.net, l.tax, l.gross])).toEqual([
      [1, source.first, '4.000000', '1.005000', '4.0200', '0.2010', '4.2210'],
      [2, source.second, '2.500000', '12.345678', '30.8642', '0.0000', '30.8642']]);
    expect(Number(reservedTotal(source))).toBe(0);
  });

  test('PUR-INV-REAL-010 a supplier invoice number already saved is refused with 409 and nothing new is written', async ({ page }) => {
    allowedConsole.push(/Failed to load resource: the server responded with a status of 409/);
    const before = headers();
    const savedLines = lines(before[0]!.id);
    await login(page, 'purchase');
    await page.goto('/pur/purchase-invoices/new');
    const form = page.getByTestId('pur-iv-form');
    await pickOrder(page);
    await form.getByTestId('pur-iv-form-number').fill(NUMBER);
    await form.getByTestId('pur-iv-form-date').fill(INVOICE_DATE);
    await form.getByTestId('pur-iv-form-quantity-0').fill('1');
    await form.getByTestId('pur-iv-form-save').click();
    await expect(form.getByTestId('pur-iv-form-number-error'))
      .toHaveText('此供應商已有相同的發票號（包括已刪除的發票），請確認號碼。沒有儲存任何內容。');
    await expect(form.getByTestId('pur-iv-form-error')).toContainText('採購發票未儲存，沒有任何變更。');
    await expect(form.getByTestId('pur-iv-form-number')).toBeFocused();
    await expect(page).toHaveURL(/\/purchase-invoices\/new$/);
    await expect(form.getByTestId('pur-iv-form-quantity-0')).toHaveValue('1');
    // Data: still the one revised invoice, unchanged.
    expect(headers()).toEqual(before);
    expect(lines(before[0]!.id)).toEqual(savedLines);
    await capture(page, '4.20-real-409-light-zh-Hant');
  });

  test('PUR-INV-REAL-011 viewer sees the invoice without new or edit, /new is forbidden and the form APIs answer 403', async ({ page }) => {
    const invoice = headers()[0]!;
    await login(page, 'viewer');
    await openList(page);
    await expect(page.locator('[data-testid^="pur-invoice-row-"]')).toHaveCount(1);
    await expect(page.getByTestId('pur-invoice-new')).toHaveCount(0);
    await page.getByTestId(`pur-invoice-view-${invoice.id}`).click();
    await expect(page.getByTestId('pur-invoice-detail-status')).toHaveText('草稿');
    await expect(page.getByTestId('pur-invoice-edit')).toHaveCount(0);
    await page.goto('/pur/purchase-invoices/new');
    await expect(page).toHaveURL(/\/forbidden$/);
    await page.goto(`/pur/purchase-invoices/${invoice.id}/edit`);
    await expect(page).toHaveURL(/\/forbidden$/);
    await expect(page.getByTestId('pur-iv-form')).toHaveCount(0);
    const api = await request.newContext({ baseURL: apiUrl,
      extraHTTPHeaders: { Authorization: `Bearer ${tokens.viewer!.accessToken}`, 'X-Company-Id': String(company) } });
    try {
      expect((await api.get('/api/v1/pur/invoices/order-options')).status()).toBe(403);
      expect((await api.get(`/api/v1/pur/invoices/${invoice.id}/edit`)).status()).toBe(403);
      const post = await api.post('/api/v1/pur/invoices', { data: { supplierId, purchaseOrderId: source.orderId, currency: 'TWD',
        businessDate: INVOICE_DATE, supplierInvoiceNumber: `${RUN}-VIEWER`, lines: [{ lineNumber: 1, receiptLineId: source.first,
          quantity: '1', unitPrice: '1.005', taxRatePercent: '5', net: '1.0050', tax: '0.0503', gross: '1.0553' }] } });
      expect(post.status()).toBe(403);
    } finally { await api.dispose(); }
    // Data: the viewer wrote nothing.
    expect(headers()).toEqual([invoice]);
    await capture(page, '4.20-real-viewer-forbidden-light-zh-Hant');
  });
});
