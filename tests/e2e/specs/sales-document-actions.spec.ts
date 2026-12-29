import { mkdir } from 'node:fs/promises';
import type { Page } from '@playwright/test';
import { chooseLanguage, chooseTheme, expect, test } from '../support/fixtures';

/** WU-SD-DOC-ACTIONS-UI (ADR-309): quotation submit / void / delete on 2.1 and order cancel / delete on 2.4. */
const base = { id: 41, documentNo: 'DOC-0041', customerId: 7, customerName: 'Saved customer', customerCode: 'C-7',
  businessDate: '2026-12-20', expiryDate: '2027-01-31', isExpired: false, currencyCode: 'TWD', baseCurrencyCode: 'TWD',
  exchangeRate: 1, sourceQuotationId: null, originalNet: 1250, originalTax: 0, originalGross: 1250, baseNet: 1250, baseTax: 0,
  baseGross: 1250, remark: null, approvalInstanceId: null, lines: [], approvalHistory: [] };
type Saved = typeof base & { status: string; version: number };

async function capture(page: Page, name: string): Promise<void> {
  const path = '../../tests/qa/SD/screenshots';
  await mkdir(path, { recursive: true });
  await page.waitForTimeout(300);
  await page.screenshot({ path: `${path}/${name}.png`, fullPage: true, animations: 'disabled' });
}
/** Keeps one saved document; `reply` answers a mutation and may change it (null = deleted). */
async function serve(page: Page, resource: 'quotations' | 'orders', start: Saved,
  reply: (method: string, path: string, saved: Saved) => { status?: number; json?: unknown; saved: Saved | null }) {
  const state = { saved: start as Saved | null, calls: [] as string[] };
  await page.route(`**/api/v1/sal/${resource}**`, route => {
    const request = route.request(), url = new URL(request.url());
    if (request.method() !== 'GET') {
      state.calls.push(`${request.method()} ${url.pathname}${url.search} ${request.postData() ?? ''}`.trim());
      const answer = reply(request.method(), url.pathname, state.saved!);
      state.saved = answer.saved;
      return answer.status === 204 ? route.fulfill({ status: 204 }) : route.fulfill({ status: answer.status ?? 200, json: answer.json ?? answer.saved });
    }
    if (url.pathname.endsWith('/41')) return route.fulfill({ json: state.saved });
    const items = state.saved ? [state.saved] : [];
    return route.fulfill({ json: { items, totalCount: items.length, page: 1, pageSize: 20 } });
  });
  return state;
}
const openQuotation = async (page: Page) => { await page.goto('/sal/quotations'); await page.getByTestId('sd-quote-row-41').getByRole('button').click(); };
const openOrder = async (page: Page) => { await page.goto('/sal/orders'); await page.getByTestId('sd-order-open-41').click(); };

test('SD-DOC-ACT-E2E-001 quotation is submitted, then voided, each after confirmation with the saved version', async ({ page }) => {
  const state = await serve(page, 'quotations', { ...base, status: 'Draft', version: 2 },
    (_, path, saved) => ({ saved: { ...saved, status: path.endsWith('/submit') ? 'Approved' : 'Voided', version: saved.version + 1 } }));
  await openQuotation(page);
  await capture(page, '2.1-actions-draft-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, '2.1-actions-draft-dark-zh-Hant');
  await chooseTheme(page, 'light');
  await chooseLanguage(page, 'en'); await capture(page, '2.1-actions-draft-light-en');
  await chooseLanguage(page, 'zh-Hans'); await capture(page, '2.1-actions-draft-light-zh-Hans');
  await chooseLanguage(page, 'zh-Hant');
  await page.getByTestId('sd-quotation-submit').click();
  await page.getByTestId('erp-message-cancel').click();
  expect(state.calls).toEqual([]);
  await page.getByTestId('sd-quotation-submit').click();
  await capture(page, '2.1-actions-submit-confirm-light-zh-Hant');
  await page.getByTestId('erp-message-ok').click();
  await expect(page.getByTestId('sd-quote-action-notice')).toContainText('無需審批，已核准（版本 3）');
  await expect(page.getByTestId('sd-quote-row-41')).toContainText('已核准');
  await expect(page.getByTestId('sd-quotation-submit')).toHaveCount(0);
  await page.getByTestId('sd-quotation-void').click();
  await capture(page, '2.1-actions-void-confirm-light-zh-Hant');
  await page.getByTestId('erp-message-ok').click();
  await expect(page.getByTestId('sd-quote-action-notice')).toContainText('已作廢（版本 4）');
  await expect(page.getByTestId('sd-quote-row-41')).toContainText('已作廢');
  await expect(page.getByTestId('sd-quotation-void')).toHaveCount(0);
  await capture(page, '2.1-actions-voided-light-zh-Hant');
  expect(state.calls).toEqual(['POST /api/v1/sal/quotations/41/submit {"version":2}', 'POST /api/v1/sal/quotations/41/void {"version":3}']);
  expect(state.saved).toMatchObject({ status: 'Voided', version: 4 });
});

test('SD-DOC-ACT-E2E-002 quotation draft is deleted and leaves the list', async ({ page }) => {
  const state = await serve(page, 'quotations', { ...base, status: 'Draft', version: 2 }, () => ({ status: 204, saved: null }));
  await openQuotation(page);
  await page.getByTestId('sd-quotation-delete').click();
  await page.getByTestId('erp-message-ok').click();
  await expect(page.getByTestId('sd-quote-action-notice')).toContainText('DOC-0041 已刪除');
  await expect(page.getByTestId('sd-quote-row-41')).toHaveCount(0);
  await expect(page.getByTestId('sd-quote-detail')).toHaveCount(0);
  expect(state.calls).toEqual(['DELETE /api/v1/sal/quotations/41?version=2']);
});

test('SD-DOC-ACT-E2E-003 order cancellation is refused for a delivery, then succeeds and is shown as cancelled', async ({ page, pageErrors }) => {
  pageErrors.allow(/Failed to load resource: the server responded with a status of 422/);
  let blocked = true;
  const state = await serve(page, 'orders', { ...base, status: 'Approved', version: 5 }, (_, __, saved) => blocked
    ? { status: 422, json: { errorCode: 'SAL.ORDER.HAS_DELIVERY' }, saved }
    : { saved: { ...saved, status: 'Cancelled', version: 6 } });
  await openOrder(page);
  await capture(page, '2.4-actions-approved-light-zh-Hant');
  await page.getByTestId('sd-order-cancel').click();
  await page.getByTestId('erp-message-ok').click();
  await expect(page.getByTestId('sd-document-action-error')).toContainText('不能取消');
  await expect(page.getByTestId('sd-document-action-unchanged')).toContainText('訂單仍為已核准');
  await expect(page.getByTestId('sd-order-row-41')).toContainText('已核准');
  await capture(page, '2.4-actions-refused-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, '2.4-actions-refused-dark-zh-Hant');
  await chooseTheme(page, 'light');
  blocked = false;
  await page.getByTestId('sd-order-cancel').click();
  await expect(page.getByRole('button', { name: '保留訂單' })).toBeVisible();
  await capture(page, '2.4-actions-cancel-confirm-light-zh-Hant');
  await page.getByTestId('erp-message-ok').click();
  await expect(page.getByTestId('sd-order-submit-notice')).toContainText('已取消（版本 6）');
  await expect(page.getByTestId('sd-order-row-status-41')).toHaveText('已取消');
  await expect(page.getByTestId('sd-order-cancel')).toHaveCount(0);
  expect(state.saved).toMatchObject({ status: 'Cancelled', version: 6 });
});

test('SD-DOC-ACT-E2E-004 order draft deletion: a newer version pauses the buttons, reload, then the draft leaves the list', async ({ page, pageErrors }) => {
  pageErrors.allow(/Failed to load resource: the server responded with a status of 409/);
  const state = await serve(page, 'orders', { ...base, status: 'Draft', version: 2 }, (_, __, saved) => saved.version === 2
    ? { status: 409, json: { errorCode: 'COMMON.CONCURRENCY.CONFLICT' }, saved: { ...saved, version: 3 } } : { status: 204, saved: null });
  await openOrder(page);
  await page.getByTestId('sd-order-delete').click();
  await page.getByTestId('erp-message-ok').click();
  await expect(page.getByTestId('sd-document-action-stale')).toContainText('其他人已修改');
  await expect(page.getByTestId('sd-order-delete')).toBeDisabled();
  await expect(page.getByTestId('sd-document-action-refresh')).toBeFocused();
  await capture(page, '2.4-actions-conflict-light-zh-Hant');
  await page.getByTestId('sd-document-action-refresh').click();
  await page.getByTestId('sd-order-delete').click();
  await page.getByTestId('erp-message-ok').click();
  await expect(page.getByTestId('sd-order-submit-notice')).toContainText('DOC-0041 已刪除');
  await expect(page.getByTestId('sd-order-row-41')).toHaveCount(0);
  expect(state.calls).toEqual(['DELETE /api/v1/sal/orders/41?version=2', 'DELETE /api/v1/sal/orders/41?version=3']);
});
