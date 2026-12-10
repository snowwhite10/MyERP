import { mkdir } from 'node:fs/promises';
import { chooseLanguage, chooseTheme, expect, test } from '../support/fixtures';
import { expectErrorBorder, expectErrorFocus } from '../support/contrast';

const PATH = '/ar/other-collections';
const DIRECTORY = '../../tests/qa/FI/screenshots';

test('FI-OC-UI-103 creates, edits, submits, withdraws and deletes a non-AR collection', async ({ page, pageErrors }) => {
  let saved: Record<string, unknown> | null = null;
  let version = 0;
  let writes = 0;
  let rejectSubmit = true;
  pageErrors.allow(/^console: Failed to load resource: the server responded with a status of 422/);
  const detail = () => ({ id: 7, documentNo: 'OC2026120007', payerDescription: saved?.['payerDescription'],
    incomeCategoryId: 3, incomeCategoryCode: 'MISCINC', incomeCategoryName: 'Misc income', bankAccountId: 9,
    bankAccountCode: 'BANK', bankAccountName: 'Cash', bankReference: saved?.['bankReference'],
    businessDate: saved?.['businessDate'], currency: 'TWD', amount: saved?.['amount'], remark: saved?.['remark'],
    status: saved?.['status'], version, journalId: null, createdAt: '2026-12-10T00:00:00+08:00', createdBy: 1,
    updatedAt: null, updatedBy: null });
  await page.route('**/api/v1/md/income-expense-categories**', route => route.fulfill({ json: { items: [
    { id: 3, code: 'MISCINC', name: 'Misc income', direction: 'Income', isActive: true, version: 1 }], totalCount: 1 } }));
  await page.route('**/api/v1/md/fund-accounts**', route => route.fulfill({ json: { items: [
    { id: 9, code: 'BANK', name: 'Cash', isActive: true, version: 1 }], totalCount: 1 } }));
  await page.route('**/api/v1/gl/other-collection-account-map**', route => {
    return route.fulfill({ json: { items: [{ incomeCategoryId: 3, incomeCategoryCode: 'MISCINC', incomeCategoryName: 'Misc income',
      incomeCategoryActive: true, configured: true, version: 1, incomeAccount: { id: 10, code: '4101', name: 'Misc revenue', isUsable: true } }] } });
  });
  await page.route('**/api/v1/ar/other-collections**', async route => {
    const request = route.request(); const url = new URL(request.url()); const method = request.method();
    if (method === 'GET' && url.pathname.endsWith('/other-collections')) return route.fulfill({ json: {
      items: saved ? [detail()] : [], totalCount: saved ? 1 : 0, page: 1, pageSize: 20 } });
    if (method === 'GET' && url.pathname.endsWith('/7')) return route.fulfill({ json: detail() });
    if (method === 'POST' && url.pathname.endsWith('/other-collections')) {
      const body = request.postDataJSON(); saved = { ...body, status: 'Draft' }; version = 1; writes++;
      return route.fulfill({ status: 201, json: detail() });
    }
    if (method === 'PUT' && url.pathname.endsWith('/7')) {
      const body = request.postDataJSON(); expect(body.version).toBe(version);
      saved = { ...body, status: 'Draft' }; version++; writes++; return route.fulfill({ json: detail() });
    }
    if (method === 'POST' && url.pathname.endsWith('/submit')) {
      if (rejectSubmit) { rejectSubmit = false; return route.fulfill({ status: 422,
        json: { errorCode: 'FI.OTHER_COLLECTION_POSTING.MAPPING_MISSING' } }); }
      expect(request.postDataJSON().version).toBe(version); saved!['status'] = 'Pending'; version++; writes++;
      return route.fulfill({ json: { id: 7, status: 'Pending', version, posting: null } });
    }
    if (method === 'POST' && url.pathname.endsWith('/withdraw')) {
      expect(request.postDataJSON().version).toBe(version); saved!['status'] = 'Draft'; version++; writes++;
      return route.fulfill({ json: { id: 7, status: 'Draft', version, posting: null } });
    }
    if (method === 'DELETE' && url.pathname.endsWith('/7')) {
      expect(url.searchParams.get('version')).toBe(String(version)); saved = null; writes++;
      return route.fulfill({ status: 204, body: '' });
    }
    return route.abort();
  });
  await page.goto(PATH);
  await page.getByTestId('fi-oc-create').click();
  await mkdir(DIRECTORY, { recursive: true });
  await page.screenshot({ path: `${DIRECTORY}/6.5-create-light-zh-Hant.png`, fullPage: true });
  await chooseTheme(page, 'dark');
  await page.screenshot({ path: `${DIRECTORY}/6.5-create-dark-zh-Hant.png`, fullPage: true });
  await chooseTheme(page, 'light');
  await page.getByTestId('fi-oc-save').click();
  await expect(page.getByTestId('fi-oc-editor')).toContainText('請選擇收入類別');
  await expect(page.locator('label', { has: page.getByTestId('fi-oc-amount') }).getByRole('alert')).toContainText('本位幣金額');
  await expect(page.locator('.choice', { has: page.getByTestId('fi-oc-fund') }).getByRole('alert')).toContainText('請選擇資金帳戶');
  expect(writes).toBe(0);
  // WU-P0-INVALID-FOCUS: the focused first error keeps a red border and a red ring; native selects and dates are red too.
  await expectErrorFocus(page.getByTestId('fi-oc-payer'));
  for (const id of ['fi-oc-category', 'fi-oc-fund', 'fi-oc-date', 'fi-oc-amount']) await expectErrorBorder(page.getByTestId(id));
  await page.screenshot({ path: `${DIRECTORY}/6.5-validation-light-zh-Hant.png`, fullPage: true });
  await chooseTheme(page, 'dark');
  await page.getByTestId('fi-oc-payer').focus(); // the theme button took focus
  await expectErrorFocus(page.getByTestId('fi-oc-payer'));
  await expectErrorBorder(page.getByTestId('fi-oc-category'));
  await page.screenshot({ path: `${DIRECTORY}/6.5-validation-dark-zh-Hant.png`, fullPage: true });
  await chooseTheme(page, 'light');
  await page.getByTestId('fi-oc-payer').fill('Insurance refund');
  await page.getByTestId('fi-oc-category').selectOption({ label: 'MISCINC · Misc income' });
  await page.getByTestId('fi-oc-fund').selectOption({ label: 'BANK · Cash' });
  await page.getByTestId('fi-oc-reference').fill('DP-7');
  await page.getByTestId('fi-oc-date').fill('2026-12-10');
  await page.getByTestId('fi-oc-amount').fill('12.3400');
  await page.getByTestId('fi-oc-save').click();
  await expect(page.getByTestId('fi-oc-row-7')).toContainText('12.34 TWD');
  await expect(page.getByTestId('fi-oc-editor')).toContainText('Insurance refund');
  expect(saved?.['status']).toBe('Draft');
  await page.screenshot({ path: `${DIRECTORY}/6.5-saved-light-zh-Hant.png`, fullPage: true });
  await chooseTheme(page, 'dark');
  await page.screenshot({ path: `${DIRECTORY}/6.5-saved-dark-zh-Hant.png`, fullPage: true });
  await chooseLanguage(page, 'zh-Hans');
  await page.screenshot({ path: `${DIRECTORY}/6.5-saved-dark-zh-Hans.png`, fullPage: true });
  await chooseLanguage(page, 'en');
  await page.screenshot({ path: `${DIRECTORY}/6.5-saved-dark-en.png`, fullPage: true });
  await chooseTheme(page, 'light');
  await page.screenshot({ path: `${DIRECTORY}/6.5-saved-light-en.png`, fullPage: true });
  await chooseLanguage(page, 'zh-Hans');
  await page.screenshot({ path: `${DIRECTORY}/6.5-saved-light-zh-Hans.png`, fullPage: true });
  await chooseTheme(page, 'dark');
  await chooseLanguage(page, 'zh-Hant');
  await page.getByTestId('fi-oc-edit').click();
  await page.screenshot({ path: `${DIRECTORY}/6.6-edit-dark-zh-Hant.png`, fullPage: true });
  await chooseTheme(page, 'light');
  await page.screenshot({ path: `${DIRECTORY}/6.6-edit-light-zh-Hant.png`, fullPage: true });
  await chooseTheme(page, 'dark');
  await page.getByTestId('fi-oc-payer').fill('Insurance refund revised');
  await page.getByTestId('fi-oc-save').click();
  await expect(page.getByTestId('fi-oc-row-7')).toContainText('Insurance refund revised');
  expect(saved?.['payerDescription']).toBe('Insurance refund revised');
  await page.getByTestId('fi-oc-submit').click();
  await expect(page.getByTestId('fi-oc-write-error')).toContainText('缺少收入科目對照');
  expect(saved?.['status']).toBe('Draft');
  await page.screenshot({ path: `${DIRECTORY}/6.5-submit-rejected-dark-zh-Hant.png`, fullPage: true });
  await chooseTheme(page, 'light');
  await page.screenshot({ path: `${DIRECTORY}/6.5-submit-rejected-light-zh-Hant.png`, fullPage: true });
  await chooseTheme(page, 'dark');
  await page.getByTestId('fi-oc-submit').click();
  await expect(page.getByTestId('fi-oc-editor')).toContainText('待審批');
  await expect(page.getByTestId('fi-oc-edit')).toHaveCount(0);
  await page.getByTestId('fi-oc-withdraw').click();
  await expect(page.getByTestId('fi-oc-editor')).toContainText('草稿');
  page.once('dialog', dialog => dialog.accept());
  await page.getByTestId('fi-oc-delete').click();
  await expect(page.getByTestId('fi-oc-row-7')).toHaveCount(0);
  expect(saved).toBeNull();
});

test('FI-OC-UI-104 notices follow the saved result: duplicate reference, stale version, pending, posted, withdrawn, deleted', async ({ page, pageErrors }) => {
  // Seven states in two themes plus posted in three languages: about 20 full-page screenshots.
  test.setTimeout(60_000);
  const saved: Record<string, unknown> = { payerDescription: 'Scrap sale', bankReference: 'DP-8', businessDate: '2026-12-10',
    amount: '88.0000', remark: null, status: 'Draft' };
  let version = 1;
  let journalId: number | null = null;
  let deleted = false;
  const next: string[] = ['duplicate', 'stale', 'server', 'pending', 'withdraw', 'posted'];
  pageErrors.allowApi5xx(/\/api\/v1\/ar\/other-collections\/8\/submit/, 500);
  pageErrors.allow(/^console: Failed to load resource: the server responded with a status of (409|500)/);
  const detail = () => ({ id: 8, documentNo: 'OC2026120008', incomeCategoryId: 3, incomeCategoryCode: 'MISCINC',
    incomeCategoryName: 'Misc income', bankAccountId: 9, bankAccountCode: 'BANK', bankAccountName: 'Cash', currency: 'TWD',
    ...saved, version, journalId, createdAt: '2026-12-10T00:00:00+08:00', createdBy: 1, updatedAt: null, updatedBy: null });
  await page.route('**/api/v1/md/income-expense-categories**', route => route.fulfill({ json: { items: [
    { id: 3, code: 'MISCINC', name: 'Misc income', direction: 'Income', isActive: true, version: 1 }], totalCount: 1 } }));
  await page.route('**/api/v1/md/fund-accounts**', route => route.fulfill({ json: { items: [
    { id: 9, code: 'BANK', name: 'Cash', isActive: true, version: 1 }], totalCount: 1 } }));
  await page.route('**/api/v1/gl/other-collection-account-map**', route => route.fulfill({ json: { items: [{ incomeCategoryId: 3,
    incomeCategoryCode: 'MISCINC', incomeCategoryName: 'Misc income', incomeCategoryActive: true, configured: true, version: 1,
    incomeAccount: { id: 10, code: '4101', name: 'Misc revenue', isUsable: true } }] } }));
  await page.route('**/api/v1/ar/other-collections**', async route => {
    const request = route.request(); const url = new URL(request.url()); const method = request.method();
    if (method === 'GET' && url.pathname.endsWith('/other-collections')) return route.fulfill({ json: {
      items: deleted ? [] : [detail()], totalCount: deleted ? 0 : 1, page: 1, pageSize: 20 } });
    if (method === 'GET' && url.pathname.endsWith('/8')) return route.fulfill({ json: detail() });
    if (method === 'PUT' && url.pathname.endsWith('/8')) {
      const step = next.shift();
      if (step === 'duplicate') return route.fulfill({ status: 409, json: { status: 409,
        errorCode: 'FI.OTHER_COLLECTION.BANK_REFERENCE_DUPLICATE', traceId: 'oc-dup' } });
      if (step === 'stale') { version++; return route.fulfill({ status: 409, json: { status: 409,
        errorCode: 'FI.OTHER_COLLECTION.VERSION_CONFLICT', traceId: 'oc-stale' } }); }
      throw new Error(`unexpected PUT at ${step}`);
    }
    if (method === 'POST' && url.pathname.endsWith('/submit')) {
      const step = next.shift();
      if (step === 'server') return route.fulfill({ status: 500, json: { status: 500, traceId: 'oc-submit-500' } });
      expect(request.postDataJSON().version).toBe(version); version++;
      if (step === 'pending') { saved['status'] = 'Pending';
        return route.fulfill({ json: { id: 8, documentNo: 'OC2026120008', status: 'Pending', version, approval: {}, posting: null } }); }
      saved['status'] = 'Posted'; journalId = 501;
      return route.fulfill({ json: { id: 8, documentNo: 'OC2026120008', status: 'Posted', version, approval: null, posting: { journalId } } });
    }
    if (method === 'POST' && url.pathname.endsWith('/withdraw')) {
      expect(next.shift()).toBe('withdraw'); saved['status'] = 'Draft'; version++;
      return route.fulfill({ json: { id: 8, documentNo: 'OC2026120008', status: 'Draft', version, approval: null, posting: null } });
    }
    if (method === 'DELETE' && url.pathname.endsWith('/8')) { deleted = true; return route.fulfill({ status: 204, body: '' }); }
    return route.abort();
  });
  const shot = async (name: string) => {
    await page.screenshot({ path: `${DIRECTORY}/${name}-light-zh-Hant.png`, fullPage: true });
    await chooseTheme(page, 'dark');
    await page.screenshot({ path: `${DIRECTORY}/${name}-dark-zh-Hant.png`, fullPage: true });
    await chooseTheme(page, 'light');
  };
  await mkdir(DIRECTORY, { recursive: true });
  await page.goto(PATH);
  await page.getByTestId('fi-oc-open-8').click();
  await page.getByTestId('fi-oc-edit').click();
  await page.getByTestId('fi-oc-reference').fill('DP-USED');
  await page.getByTestId('fi-oc-save').click();
  await expect(page.getByTestId('fi-oc-write-error'), 'duplicate reason only beside the field').toHaveCount(0);
  await expect(page.getByTestId('fi-oc-reference')).toHaveValue('DP-USED');
  await expectErrorFocus(page.getByTestId('fi-oc-reference'));
  await expect(page.getByTestId('fi-oc-reference')).toBeFocused();
  await expect(page.getByTestId('fi-oc-reference')).toHaveAttribute('aria-invalid', 'true');
  await expect(page.locator('label', { has: page.getByTestId('fi-oc-reference') }).getByTestId('fi-oc-reference-error'),
    'the reason sits in the reference field, not in the neighbouring grid cell').toContainText('存入參考已被使用');
  await expect(page.getByTestId('fi-oc-reload')).toHaveCount(0);
  expect(saved['bankReference']).toBe('DP-8');
  await shot('6.6-duplicate-reference');
  await page.getByTestId('fi-oc-save').click();
  await expect(page.getByTestId('fi-oc-write-error')).toContainText('請重新載入後再試');
  const reload = page.getByTestId('fi-oc-reload');
  const box = (await reload.boundingBox())!; const editorBox = (await page.getByTestId('fi-oc-editor').boundingBox())!;
  expect(box.width).toBeLessThan(editorBox.width / 2);
  await shot('6.6-stale-version');
  page.once('dialog', dialog => dialog.accept());
  await reload.click();
  await expect(page.getByTestId('fi-oc-write-error')).toHaveCount(0);
  await page.getByTestId('fi-oc-submit').click();
  await expect(page.getByTestId('fi-oc-write-error')).toContainText('oc-submit-500');
  expect(saved['status']).toBe('Draft');
  await shot('6.6-submit-server-error');
  await page.getByTestId('fi-oc-submit').click();
  await expect(page.getByTestId('fi-oc-notice')).toContainText('OC2026120008 已送審，正在等待審批，尚未過帳');
  await expect(page.getByTestId('fi-oc-row-8')).toContainText('待審批');
  await shot('6.6-submitted-pending');
  await page.getByTestId('fi-oc-withdraw').click();
  await expect(page.getByTestId('fi-oc-notice')).toContainText('OC2026120008 已撤回，回到草稿');
  await expect(page.getByTestId('fi-oc-row-8')).toContainText('草稿');
  await shot('6.6-withdrawn');
  await page.getByTestId('fi-oc-submit').click();
  await expect(page.getByTestId('fi-oc-notice')).toContainText('OC2026120008 已核准並過帳');
  await expect(page.getByTestId('fi-oc-editor')).toContainText('#501');
  await expect(page.getByTestId('fi-oc-row-8')).toContainText('已過帳');
  await expect(page.getByTestId('fi-oc-submit')).toHaveCount(0);
  expect(saved['status']).toBe('Posted');
  await shot('6.6-submitted-posted');
  await chooseLanguage(page, 'en');
  await expect(page.getByTestId('fi-oc-notice')).toContainText('Collection OC2026120008 was approved and posted');
  await page.screenshot({ path: `${DIRECTORY}/6.6-submitted-posted-light-en.png`, fullPage: true });
  await chooseLanguage(page, 'zh-Hans');
  await expect(page.getByTestId('fi-oc-notice')).toContainText('已核准并过账');
  await page.screenshot({ path: `${DIRECTORY}/6.6-submitted-posted-light-zh-Hans.png`, fullPage: true });
  await chooseTheme(page, 'dark');
  await page.screenshot({ path: `${DIRECTORY}/6.6-submitted-posted-dark-zh-Hans.png`, fullPage: true });
  await chooseLanguage(page, 'en');
  await page.screenshot({ path: `${DIRECTORY}/6.6-submitted-posted-dark-en.png`, fullPage: true });
  await chooseTheme(page, 'light');
  await chooseLanguage(page, 'zh-Hant');
  saved['status'] = 'Draft'; journalId = null;
  await page.getByTestId('fi-oc-close').click();
  await page.getByTestId('fi-oc-search').click();
  await page.getByTestId('fi-oc-open-8').click();
  page.once('dialog', dialog => dialog.accept());
  await page.getByTestId('fi-oc-delete').click();
  await expect(page.getByTestId('fi-oc-deleted')).toContainText('草稿收款 OC2026120008 已刪除，存入參考已釋出');
  await expect(page.getByTestId('fi-oc-row-8')).toHaveCount(0);
  expect(deleted).toBe(true);
  await shot('6.6-deleted');
});
