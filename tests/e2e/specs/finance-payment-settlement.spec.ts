import { mkdir } from 'node:fs/promises';
import type { Page, Route } from '@playwright/test';
import { chooseLanguage, chooseTheme, expect, test } from '../support/fixtures';

/**
 * WU-FI-006c2 payment write-off screens 5.15 / 5.16 against a mocked API that keeps its own state: every message on screen is
 * checked against what the mock server saved (write-off rows, payment unapplied amount and payable open amounts).
 */
const PATH = '/ap/payment-settlements';
const DIRECTORY = '../../tests/qa/FI/screenshots';

type Line = { payableId: number; amount: string };
type Doc = { id: number; documentNo: string; paymentId: number; businessDate: string; remark: string | null; status: string;
  version: number; journalId: number | null; lines: Line[] };
type Server = { docs: Doc[]; unapplied: string; open: Record<number, string>; writes: string[]; failList: boolean; refuseNext: boolean;
  /** Payables whose PUR supplier invoice number is not known: `sourceDocumentNo` is null. */
  unlabelled?: number[] };
const invoiceNo = (s: Server, payableId: number) => s.unlabelled?.includes(payableId) ? null : `INV-2026-${900 + payableId}`;

const cents = (text: string) => Math.round(Number(text) * 10000);
const plain = (units: number) => String(units / 10000);
const payment = (s: Server) => ({ id: 41, documentNo: 'PP2026120041', supplierId: 3, supplierCode: 'SUP1', supplierName: 'Acme Parts',
  businessDate: '2026-12-05', currency: 'TWD', amount: '1000', unappliedAmount: s.unapplied, bankAccountId: 9, bankAccountCode: 'BANK',
  bankAccountName: 'Main bank', bankReference: 'WD-41', status: 'Posted', version: 3, journalId: 55 });
const total = (d: Doc) => plain(d.lines.reduce((sum, l) => sum + cents(l.amount), 0));
const summary = (d: Doc) => ({ id: d.id, documentNo: d.documentNo, supplierId: 3, supplierCode: 'SUP1', supplierName: 'Acme Parts',
  businessDate: d.businessDate, currency: 'TWD', paymentId: d.paymentId, paymentDocumentNo: 'PP2026120041', totalAmount: total(d),
  lineCount: d.lines.length, status: d.status, version: d.version, journalId: d.journalId });
/** Posting date of each payable (same as its purchase source); the invoice ID is 900 + payable ID as in `source`. */
const POSTED: Record<number, string> = { 10: '2026-12-01', 11: '2026-12-02', 12: '2026-12-20' };
const detail = (s: Server, d: Doc) => ({ ...summary(d), paymentUnappliedAmount: s.unapplied, remark: d.remark,
  lines: d.lines.map((l, i) => ({ lineNo: i + 1, payableId: l.payableId, amount: l.amount, payableOpenAmount: s.open[l.payableId] ?? '0',
    postingDate: POSTED[l.payableId], purchaseInvoiceId: 900 + l.payableId,
    sourceDocumentNo: invoiceNo(s, l.payableId) })) });
const source = (s: Server, payableId: number, open: string, businessDate: string) => ({ id: 500 + payableId, supplierId: 3,
  sourceType: 'PurchaseInvoice', sourceId: 900 + payableId, sourceVersion: 1, businessDate, currency: 'TWD', baseCurrency: 'TWD',
  grossAmount: open, baseGrossAmount: open, glJournalId: 1, payableId, openAmount: open, openBaseAmount: open,
  sourceDocumentNo: invoiceNo(s, payableId) });

function seeded(): Server {
  return { unapplied: '600.5', open: { 10: '400', 11: '300.25', 12: '50' }, writes: [], failList: false, refuseNext: false,
    docs: [{ id: 1, documentNo: 'PS2026120001', paymentId: 41, businessDate: '2026-12-08', remark: null, status: 'Draft', version: 1,
      journalId: null, lines: [{ payableId: 10, amount: '400' }, { payableId: 11, amount: '200.5' }] }] };
}

async function mockServer(page: Page, s: Server): Promise<void> {
  await page.route('**/api/v1/ap/purchase-payments**', route => route.fulfill({ json: { items: [payment(s)], totalCount: 1, page: 1, pageSize: 10 } }));
  await page.route('**/api/v1/ap/purchase-sources**', route => {
    const to = new URL(route.request().url()).searchParams.get('to') ?? '9999-12-31';
    const rows = [10, 11, 12].map(id => source(s, id, s.open[id], POSTED[id]))
      .filter(r => cents(r.openBaseAmount) > 0 && r.businessDate <= to);
    return route.fulfill({ json: { items: rows, totalCount: rows.length, page: 1, pageSize: 10 } });
  });
  await page.route('**/api/v1/ap/payment-settlements**', (route: Route) => {
    const request = route.request(); const url = new URL(request.url()); const method = request.method();
    const id = Number(/payment-settlements\/(\d+)/.exec(url.pathname)?.[1]);
    const doc = s.docs.find(d => d.id === id);
    if (method === 'GET' && !id) {
      if (s.failList) return route.fulfill({ status: 500, json: { status: 500, traceId: 'pset-trace-1' } });
      return route.fulfill({ json: { items: s.docs.map(summary), totalCount: s.docs.length, page: 1, pageSize: 20 } });
    }
    if (method === 'GET' && doc) return route.fulfill({ json: detail(s, doc) });
    if (method === 'POST' && !id) {
      const body = JSON.parse(request.postData() ?? '{}');
      s.writes.push(request.postData() ?? '');
      const created: Doc = { id: 2, documentNo: 'PS2026120002', paymentId: body.paymentId, businessDate: body.businessDate,
        remark: body.remark, status: 'Draft', version: 1, journalId: null,
        lines: body.lines.map((l: { payableId: number; amount: number }) => ({ payableId: l.payableId, amount: String(l.amount) })) };
      s.docs.unshift(created);
      return route.fulfill({ status: 201, json: detail(s, created) });
    }
    if (method === 'POST' && doc && url.pathname.endsWith('/submit')) {
      if (s.refuseNext) {
        s.refuseNext = false;
        return route.fulfill({ status: 422, json: { status: 422, errorCode: 'FI.PAYMENT_SETTLEMENT.ALLOCATION_INVALID', traceId: 'pset-422',
          lineErrors: [{ line: 2, payableId: 11, reason: 'FI.PAYMENT_SETTLEMENT.LINE.EXCEEDS_OPEN' }] } });
      }
      // Zero-step approval: post at once and reduce the payment and every payable by the saved lines.
      s.unapplied = plain(cents(s.unapplied) - cents(total(doc)));
      for (const l of doc.lines) s.open[l.payableId] = plain(cents(s.open[l.payableId]) - cents(l.amount));
      doc.status = 'Posted'; doc.version += 2; doc.journalId = 77;
      return route.fulfill({ json: { id: doc.id, documentNo: doc.documentNo, status: 'Posted', version: doc.version,
        approval: { instanceId: 9, status: 'Approved', currentStepNo: null, stepCount: 0 },
        posting: { baseCurrency: 'TWD', totalAmount: total(doc), paymentUnappliedAmount: s.unapplied, journalId: 77,
          allocations: doc.lines.map(l => ({ payableId: l.payableId, amount: l.amount, payableOpenBaseAmount: s.open[l.payableId] })) } } });
    }
    return route.fulfill({ status: 404, json: { status: 404, errorCode: 'FI.PAYMENT_SETTLEMENT.NOT_FOUND' } });
  });
}

async function capture(page: Page, name: string): Promise<void> {
  await mkdir(DIRECTORY, { recursive: true });
  await page.screenshot({ path: `${DIRECTORY}/${name}.png`, fullPage: true, animations: 'disabled' });
}

test('FI-PSET-UI-101 list: refused submit names the line, posting shows each payable reduction equal to the server, empty and 500', async ({ page, pageErrors }) => {
  const s = seeded();
  s.refuseNext = true;
  pageErrors.allowApi5xx(/\/api\/v1\/ap\/payment-settlements/, 500);
  pageErrors.allow(/^console: Failed to load resource: the server responded with a status of (422|500)/);
  await mockServer(page, s);
  await page.goto(PATH);
  await expect(page.getByTestId('fi-pset-total-1')).toHaveText('600.5 TWD');
  await expect(page.getByTestId('fi-pset-journal-1')).toHaveText('尚未過帳');
  await expect(page.locator('erp-payment-settlement-page .hint')).toContainText('只有核准並過帳的核銷單才會減少應付');
  await capture(page, '5.10-normal-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, '5.10-normal-dark-zh-Hant');
  await chooseLanguage(page, 'en');
  await expect(page.getByTestId('fi-pset-journal-1')).toHaveText('Not posted yet');
  // Headers stay on one line but the row actions must still be fully visible inside the table area (no hidden scroll).
  const clipped = await page.evaluate(() => {
    const box = document.querySelector('erp-payment-settlement-page .table-scroll')!.getBoundingClientRect();
    const action = document.querySelector('[data-testid="fi-pset-submit-1"]')!.getBoundingClientRect();
    return action.right > box.right + 0.5;
  });
  expect(clipped).toBe(false);
  await capture(page, '5.10-normal-dark-en');
  await chooseTheme(page, 'light'); await capture(page, '5.10-normal-light-en');
  await chooseLanguage(page, 'zh-Hans');
  await expect(page.getByTestId('fi-pset-journal-1')).toHaveText('尚未过账');
  await capture(page, '5.10-normal-light-zh-Hans');
  await chooseTheme(page, 'dark'); await capture(page, '5.10-normal-dark-zh-Hans');
  await chooseLanguage(page, 'zh-Hant'); await chooseTheme(page, 'light');

  await page.getByTestId('fi-pset-submit-1').click();
  await expect(page.getByTestId('fi-pset-error')).toContainText('部分明細無法核銷');
  await expect(page.getByTestId('fi-pset-line-error-2')).toHaveText('第 2 行（應付 INV-2026-911）：金額超過此應付目前的未清金額（可能已被其他核銷沖抵）。');
  await expect(page.getByTestId('fi-pset-notice')).toHaveCount(0);
  expect(s.docs[0].status).toBe('Draft');
  expect(s.open[11]).toBe('300.25');
  await capture(page, '5.10-line-errors-light-zh-Hant');

  await page.getByTestId('fi-pset-submit-1').click();
  await expect(page.getByTestId('fi-pset-notice')).toContainText('核銷單 PS2026120001 已核准並過帳（傳票 #77）：2 筆應付共沖抵 600.5 TWD。付款 PP2026120041 尚餘未核銷 0 TWD。');
  // The reductions on screen are exactly what the server now holds.
  await expect(page.getByTestId('fi-pset-reduction-10')).toHaveText(`應付 #10：減少 400，目前未清 ${s.open[10]}`);
  await expect(page.getByTestId('fi-pset-reduction-11')).toHaveText(`應付 #11：減少 200.5，目前未清 ${s.open[11]}`);
  expect([s.open[10], s.open[11], s.unapplied]).toEqual(['0', '99.75', '0']);
  await expect(page.getByTestId('fi-pset-status-1')).toHaveText('已過帳');
  await expect(page.getByTestId('fi-pset-journal-1')).toHaveText('#77');
  await expect(page.getByTestId('fi-pset-submit-1')).toHaveCount(0);
  await page.getByTestId('fi-pset-view-1').click();
  await expect(page.getByTestId('fi-pset-line-open-2')).toHaveText('99.75');
  await expect(page.getByTestId('fi-pset-detail-unapplied')).toHaveText('0 TWD');
  // WU-FI-006c5b: the open write-off is in the URL, so a reload (or a shared link) shows the same detail and journal.
  await expect(page).toHaveURL(/[?&]settlement=1(&|$)/);
  await page.reload();
  await expect(page.getByTestId('fi-pset-detail-journal')).toHaveText('#77');
  await expect(page.getByTestId('fi-pset-line-open-2')).toHaveText('99.75');
  // Narrow headers (line count / amount / journal) stay on one line instead of one character per line.
  const heights = await page.locator('[data-testid="fi-pset-table"] thead th')
    .evaluateAll(cells => cells.map(cell => cell.getBoundingClientRect().height));
  expect(Math.max(...heights)).toBeLessThan(64);
  await capture(page, '5.10-posted-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, '5.10-posted-dark-zh-Hant');
  await chooseTheme(page, 'light');

  s.docs = [];
  await page.getByTestId('fi-pset-search').click();
  await expect(page.getByTestId('fi-pset-table')).toContainText('尚無付款核銷單。');
  await capture(page, '5.10-empty-light-zh-Hant');
  s.failList = true;
  await page.getByTestId('fi-pset-search').click();
  await expect(page.getByTestId('fi-pset-error')).toContainText('pset-trace-1');
  await expect(page.getByTestId('fi-pset-table')).toContainText('無法載入列表');
  await capture(page, '5.10-server-error-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, '5.10-server-error-dark-zh-Hant');
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= document.documentElement.clientWidth)).toBe(true);
});

test('FI-PSET-UI-102 create: payment, payables as of the date, screen checks, exact save; the list notice equals the saved draft', async ({ page }) => {
  const s = seeded();
  s.docs = [];
  await mockServer(page, s);
  await page.goto(PATH);
  await page.getByTestId('fi-pset-new').click();
  await expect(page).toHaveURL(/\/ap\/payment-settlements\/new$/);
  await expect(page.getByTestId('fi-pset-add-lines')).toBeDisabled();
  await expect(page.getByTestId('fi-pset-add-hint')).toHaveText('請先選擇付款；應付會按其供應商列出。');
  await page.getByTestId('fi-pset-save').click();
  await expect(page.getByTestId('fi-pset-issue-paymentId')).toHaveText('請選擇已過帳的付款。');
  await expect(page.getByTestId('fi-pset-issue-lines')).toHaveText('請至少加入一筆應付。');
  await capture(page, '5.11-validation-light-zh-Hant');
  await page.getByTestId('fi-pset-payment-pick').click();
  await expect(page.getByTestId('erp-select-cell-41-unapplied')).toHaveText('600.5 TWD');
  await page.getByTestId('erp-select-row-41').click(); await page.getByTestId('erp-select-confirm').click();
  await expect(page.getByTestId('fi-pset-form-payment')).toHaveText('PP2026120041');
  await expect(page.getByTestId('fi-pset-form-supplier')).toHaveText('供應商：SUP1 · Acme Parts');
  await page.getByTestId('fi-pset-date').fill('2026-12-04');
  await page.getByTestId('fi-pset-save').click();
  await expect(page.getByTestId('fi-pset-issue-businessDate')).toHaveText('核銷日期不可早於付款日期（2026-12-05）。');
  await page.getByTestId('fi-pset-date').fill('2026-12-10');
  await page.getByTestId('fi-pset-add-lines').click();
  await expect(page.getByTestId('erp-select-description')).toContainText('核銷日期或之前過帳');
  // #12 is posted after the write-off date, so only #10 and #11 are offered.
  await expect(page.locator('[data-testid^="erp-select-row-"]')).toHaveCount(2);
  await page.getByTestId('erp-select-row-10').click(); await page.getByTestId('erp-select-row-11').click();
  await page.getByTestId('erp-select-confirm').click();
  await expect(page.getByTestId('fi-pset-form-amount-10')).toHaveValue('400');
  await expect(page.getByTestId('fi-pset-form-amount-11')).toHaveValue('200.5');
  await page.getByTestId('fi-pset-form-amount-11').fill('300.2501');
  await page.getByTestId('fi-pset-save').click();
  await expect(page.getByTestId('fi-pset-line-issue-11')).toHaveText('金額超過此應付的未清金額。');
  await expect(page.getByTestId('fi-pset-issue-lines')).toHaveText('合計（700.2501）超過付款的未核銷金額（600.5）。');
  await capture(page, '5.11-line-issues-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, '5.11-line-issues-dark-zh-Hant');
  await chooseTheme(page, 'light');
  expect(s.writes).toHaveLength(0);
  await page.getByTestId('fi-pset-form-amount-11').fill('200.1234');
  await expect(page.getByTestId('fi-pset-line-issue-11')).toHaveCount(0);
  await expect(page.getByTestId('fi-pset-form-remaining')).toHaveText('0.3766');
  await page.getByTestId('fi-pset-save').click();
  await expect(page).toHaveURL(/\/ap\/payment-settlements$/);
  expect(s.writes).toEqual(['{"paymentId":41,"businessDate":"2026-12-10","remark":null,'
    + '"lines":[{"payableId":10,"amount":400},{"payableId":11,"amount":200.1234}]}']);
  await expect(page.getByTestId('fi-pset-notice')).toHaveText('已儲存草稿核銷單 PS2026120002：2 行共 600.1234 TWD。送審、核准並過帳前不會減少任何應付。');
  await expect(page.getByTestId('fi-pset-total-2')).toHaveText('600.1234 TWD');
  // Saving a draft reserves nothing.
  expect([s.unapplied, s.open[10], s.open[11]]).toEqual(['600.5', '400', '300.25']);
  await capture(page, '5.10-created-light-zh-Hant');
  await chooseLanguage(page, 'en');
  await page.getByTestId('fi-pset-edit-2').click();
  await expect(page.getByTestId('fi-pset-form-no')).toHaveText('PS2026120002');
  await expect(page.getByTestId('fi-pset-form-total')).toHaveText('600.1234');
  // Saved lines keep their posting date and purchase invoice after reopening (WU-FI-006c5).
  await expect(page.getByTestId('fi-pset-form-line-10')).toContainText('INV-2026-910');
  await expect(page.getByTestId('fi-pset-form-line-10')).toContainText('2026-12-01');
  await expect(page.getByTestId('fi-pset-form-line-11')).toContainText('INV-2026-911');
  await expect(page.getByTestId('fi-pset-form-line-11')).toContainText('2026-12-02');
  await capture(page, '5.11-edit-light-en');
  await chooseTheme(page, 'dark'); await capture(page, '5.11-edit-dark-en');
});

test('FI-SETLBL-001/002/004/008 supplier invoice numbers with #id fallback in the picker, draft, refusal and saved detail; IDs and amounts agree', async ({ page, pageErrors }) => {
  pageErrors.allow(/^console: Failed to load resource: the server responded with a status of 422/);
  const s = seeded();
  s.docs = []; s.unlabelled = [11]; s.refuseNext = true;
  await mockServer(page, s);
  await page.goto(`${PATH}/new`);
  await page.getByTestId('fi-pset-payment-pick').click();
  await page.getByTestId('erp-select-row-41').click(); await page.getByTestId('erp-select-confirm').click();
  await page.getByTestId('fi-pset-date').fill('2026-12-10');
  await page.getByTestId('fi-pset-add-lines').click();
  await expect(page.getByTestId('erp-select-cell-10-payableId')).toHaveText('INV-2026-910');
  await expect(page.getByTestId('erp-select-cell-11-payableId')).toHaveText('#11');
  await expect(page.getByTestId('erp-select-cell-11-openAmount')).toHaveText('300.25 TWD');
  await page.screenshot({ path: `${DIRECTORY}/5.11-picker-labels-light-zh-Hant.png`, animations: 'disabled' }); // viewport: the dialog mask covers only the viewport
  await page.getByTestId('erp-select-row-10').click(); await page.getByTestId('erp-select-row-11').click();
  await page.getByTestId('erp-select-confirm').click();
  await expect(page.getByTestId('fi-pset-form-line-10')).toContainText('INV-2026-910');
  await expect(page.getByTestId('fi-pset-form-line-11')).toContainText('#11');
  await page.getByTestId('fi-pset-save').click();
  await expect(page.getByTestId('fi-pset-status-2')).toHaveText('草稿');
  const lines = [{ payableId: 10, amount: '400' }, { payableId: 11, amount: '200.5' }];
  expect(s.docs).toHaveLength(1);
  expect(s.docs[0]).toMatchObject({ status: 'Draft', lines });

  await page.getByTestId('fi-pset-submit-2').click();
  await expect(page.getByTestId('fi-pset-line-error-2')).toContainText('第 2 行（應付 #11）');
  await expect(page.getByTestId('fi-pset-notice')).toHaveCount(0);
  expect([s.docs[0].status, s.open[10], s.open[11], s.unapplied]).toEqual(['Draft', '400', '300.25', '600.5']);
  await chooseTheme(page, 'dark'); await capture(page, '5.10-mixed-labels-dark-zh-Hant'); await chooseTheme(page, 'light');

  await page.getByTestId('fi-pset-submit-2').click();
  await expect(page.getByTestId('fi-pset-status-2')).toHaveText('已過帳');
  await page.getByTestId('fi-pset-view-2').click();
  await expect(page.getByTestId('fi-pset-line-1')).toContainText('INV-2026-910');
  await expect(page.getByTestId('fi-pset-line-2')).toContainText('#11');
  await expect(page.getByTestId('fi-pset-line-open-2')).toHaveText('99.75');
  expect([s.open[10], s.open[11], s.unapplied]).toEqual(['0', '99.75', '0']);
});
