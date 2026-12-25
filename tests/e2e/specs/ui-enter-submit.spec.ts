import type { Page, Route } from '@playwright/test';
import { chooseTheme, expect, test } from '../support/fixtures';

// WU-UI-ENTERSUBMIT-T：MD／SYS 對話框單行欄位按 Enter 與頁尾保存走相同驗證及保存，多行欄位 Enter 只換行。
// API 以 page.route 模擬（ADR-013）；每個案例同時斷言畫面與實際送出的請求。
const out = '../../tests/qa/SYS/screenshots';

interface Write { method: string; path: string; body: unknown }
type Reply = (route: Route) => Promise<void>;

interface DialogCase {
  name: string;
  path: string;
  /** 開啟對話框的按鈕。 */
  open: string;
  form: string;
  /** 清空必填欄位後，按 Enter 應取得焦點的第一個錯誤欄位。 */
  required: string;
  /** 依序填寫的文字欄位；最後一個是按 Enter 的欄位。 */
  fields: [testId: string, value: string][];
  selects?: [testId: string, label: string | RegExp][];
  write: { method: 'POST' | 'PUT'; path: string; body: Record<string, unknown> };
}

const paged = (items: unknown[]) => ({ items, page: 1, pageSize: 20, totalCount: items.length });
const FLOW = { id: 7, documentType: 'MD.CUSTOMER', name: '客戶審批', allowSelfApproval: false, isActive: true, version: 3,
  steps: [{ stepNo: 1, name: '主管', approverType: 'Role', roleId: 5, roleName: '經理', userId: null, username: null, minAmount: null }] };
const DELEGATION = { id: 9, delegatorUserId: 1, delegatorUsername: 'mary', delegateUserId: 2, delegateUsername: 'john',
  startDate: '2026-12-01', endDate: '2026-12-31', remark: null, isActive: true, version: 4 };

/** 只有單據類別以外的 GET；未列出的列表一律為空。 */
const GETS: Record<string, unknown> = {
  '/api/v1/md/accounts': [],
  '/api/v1/md/item-categories': [],
  '/api/v1/md/uom-conversions': [],
  '/api/v1/md/uoms': paged([{ id: 1, code: 'PCS', name: '件', decimalPlaces: 0, isActive: true, version: 1 },
    { id: 2, code: 'BOX', name: '箱', decimalPlaces: 0, isActive: true, version: 1 }]),
  '/api/v1/md/currencies': paged([{ id: 1, code: 'TWD', name: '新臺幣', symbol: 'NT$', decimalPlaces: 0, isBase: true, isActive: true, version: 1 }]),
  '/api/v1/md/items': paged([{ id: 1, code: 'BOLT', name: '螺絲', specification: null, baseUomId: 1, baseUomCode: 'PCS', brandId: null, categoryId: null,
    trackingMode: 'None', isActive: true, version: 1 }]),
  '/api/v1/md/items/1/attributes': [{ attributeId: 1, attributeCode: 'COLOR', attributeName: '顏色', value: '紅', isAttributeActive: true }],
  '/api/v1/md/item-attributes': paged([{ id: 1, code: 'COLOR', name: '顏色', sortOrder: 1, itemCount: 1, isActive: true, version: 1 }]),
  '/api/v1/sys/permissions': [{ code: 'SYS.USER.VIEW', module: 'SYS' }],
  '/api/v1/sys/roles': paged([{ id: 5, code: 'MANAGER', name: '經理', description: null, dataScope: 'Self', isFullAccess: false, isActive: true, version: 1, permissions: [] }]),
  '/api/v1/sys/users': paged([{ id: 1, username: 'mary', isActive: true }, { id: 2, username: 'john', isActive: true }]),
  '/api/v1/sys/approval-flows': paged([FLOW]),
  '/api/v1/sys/approval-delegations': paged([DELEGATION]),
};

async function mockApi(page: Page, reply: Reply): Promise<Write[]> {
  const writes: Write[] = [];
  await page.route(/\/api\/v1\/(md|sys)\//, async (route) => {
    const request = route.request();
    const path = new URL(request.url()).pathname;
    if (/\/sys\/(auth|notifications)\//.test(path)) return route.fallback();
    if (request.method() === 'GET') return route.fulfill({ json: GETS[path] ?? paged([]) });
    writes.push({ method: request.method(), path, body: request.postDataJSON() });
    return reply(route);
  });
  return writes;
}

const created: Reply = (route) => route.request().url().endsWith('/attributes')
  ? route.fulfill({ json: [{ attributeId: 1, attributeCode: 'COLOR', attributeName: '顏色', value: '藍', isAttributeActive: true }] })
  : route.fulfill({ status: route.request().method() === 'POST' ? 201 : 200, json: { id: 99, version: 1 } });

const codeName = (name: string, path: string, prefix: string, extra: Record<string, unknown> = {}, more: Partial<DialogCase> = {}): DialogCase => ({
  name, path: `/md/${path}`, open: `${prefix}-create`, form: `${prefix}-form`, required: `${prefix}-code`,
  fields: [[`${prefix}-code`, 'NEW1'], [`${prefix}-name`, '新資料']],
  write: { method: 'POST', path: `/api/v1/md/${path}`, body: { code: 'NEW1', name: '新資料', ...extra } }, ...more,
});
const organization = (name: string, path: string): DialogCase => ({
  name, path: `/sys/${path}`, open: 'sys-organization-create', form: 'sys-organization-form', required: 'sys-code',
  fields: [['sys-code', 'NEW1'], ['sys-name', '新組織']],
  write: { method: 'POST', path: `/api/v1/sys/${path}`, body: { code: 'NEW1', name: '新組織' } },
});

const DIALOGS: DialogCase[] = [
  { name: '會計科目', path: '/md/accounts', open: 'md-account-create', form: 'md-account-form', required: 'md-account-code',
    fields: [['md-account-code', '1001'], ['md-account-name', '現金']], selects: [['md-account-type', /資產/]],
    write: { method: 'POST', path: '/api/v1/md/accounts', body: { code: '1001', name: '現金', accountType: 'Asset' } } },
  codeName('客戶分類', 'customer-categories', 'md-category'),
  codeName('幣別', 'currencies', 'md-currency', { code: 'EUR', name: '歐元', symbol: 'E', decimalPlaces: 2 },
    { fields: [['md-currency-code', 'EUR'], ['md-currency-name', '歐元'], ['md-currency-symbol', 'E'], ['md-currency-decimals', '2']] }),
  codeName('資金帳戶', 'fund-accounts', 'md-fund', { currencyId: 1 }, { selects: [['md-fund-currency', /TWD/]] }),
  codeName('收支類別', 'income-expense-categories', 'md-fund'),
  codeName('物料分類', 'item-categories', 'md-item-category'),
  codeName('物料', 'items', 'md-item', { baseUomId: 1, specification: 'M8' },
    { fields: [['md-item-code', 'NEW1'], ['md-item-name', '新資料'], ['md-item-specification', 'M8']], selects: [['md-item-uom', /PCS/]] }),
  { name: '物料屬性值', path: '/md/items', open: 'md-item-attributes-BOLT', form: 'md-item-attribute-form', required: 'md-item-attribute-input-0',
    fields: [['md-item-attribute-input-0', '藍']],
    write: { method: 'PUT', path: '/api/v1/md/items/1/attributes', body: { attributes: [{ attributeId: 1, value: '藍' }] } } },
  codeName('客戶', 'customers', 'md-customer'),
  codeName('供應商', 'suppliers', 'md-supplier'),
  codeName('付款條件', 'payment-terms', 'md-payment-term', { dueType: 'NetDays', days: 30 },
    { fields: [['md-payment-term-code', 'NEW1'], ['md-payment-term-name', '新資料'], ['md-payment-term-days', '30']] }),
  codeName('工序', 'processes', 'md-process', { sortOrder: 3 },
    { fields: [['md-process-code', 'NEW1'], ['md-process-name', '新資料'], ['md-process-rate', '12.5'], ['md-process-sort', '3']] }),
  codeName('稅碼', 'tax-codes', 'md-tax-code', { taxType: 'Both' }),
  codeName('計量單位', 'uoms', 'md-uom'),
  { name: '單位換算', path: '/md/uoms', open: 'md-uom-conversion-create', form: 'md-uom-conversion-form', required: 'md-uom-conversion-from',
    fields: [['md-uom-conversion-factor', '12']], selects: [['md-uom-conversion-from', /BOX/], ['md-uom-conversion-to', /PCS/]],
    write: { method: 'POST', path: '/api/v1/md/uom-conversions', body: { fromUomId: 2, toUomId: 1 } } },
  codeName('倉庫', 'warehouses', 'md-warehouse', { phone: '02-1234' },
    { fields: [['md-warehouse-code', 'NEW1'], ['md-warehouse-name', '新資料'], ['md-warehouse-phone', '02-1234']] }),
  organization('分店', 'branches'),
  organization('部門', 'departments'),
  { name: '審批流程', path: '/sys/approval-flows', open: 'sys-approval-flow-edit-MD.CUSTOMER', form: 'sys-approval-flow-form', required: 'sys-approval-flow-name',
    fields: [['sys-approval-flow-name', '新流程'], ['sys-approval-flow-step-name-1', '經理審批']],
    write: { method: 'PUT', path: '/api/v1/sys/approval-flows/7', body: { name: '新流程', version: 3 } } },
  { name: '審批代理', path: '/sys/approval-delegations', open: 'sys-approval-delegation-edit-9', form: 'sys-approval-delegation-form', required: 'sys-approval-delegation-end',
    fields: [['sys-approval-delegation-end', '2026-12-30']],
    write: { method: 'PUT', path: '/api/v1/sys/approval-delegations/9', body: { endDate: '2026-12-30', version: 4 } } },
  { name: 'IP 白名單', path: '/sys/ip-whitelist', open: 'ip-create', form: 'ip-form', required: 'ip-range',
    fields: [['ip-range', '10.0.0.0/24']],
    write: { method: 'POST', path: '/api/v1/sys/ip-whitelist', body: { scope: 'System', ipRange: '10.0.0.0/24' } } },
  { name: '編號規則', path: '/sys/number-rules', open: 'sys-number-rule-create', form: 'sys-number-rule-form', required: 'sys-number-rule-type',
    fields: [['sys-number-rule-type', 'SAL.TEST'], ['sys-number-rule-name', '測試'], ['sys-number-rule-prefix', 'TS'], ['sys-number-rule-length', '5']],
    write: { method: 'POST', path: '/api/v1/sys/number-rules', body: { documentType: 'SAL.TEST', name: '測試', prefix: 'TS', sequenceLength: 5 } } },
  { name: '角色', path: '/sys/roles', open: 'sys-role-create', form: 'sys-role-form', required: 'sys-role-code',
    fields: [['sys-role-code', 'CLERK'], ['sys-role-name', '文員']],
    write: { method: 'POST', path: '/api/v1/sys/roles', body: { code: 'CLERK', name: '文員' } } },
  { name: '用戶', path: '/sys/users', open: 'sys-user-create', form: 'sys-user-form', required: 'sys-user-username',
    fields: [['sys-user-username', 'tester1'], ['sys-user-password', 'Str0ng!Passw0rd'], ['sys-user-confirm', 'Str0ng!Passw0rd']],
    write: { method: 'POST', path: '/api/v1/sys/users', body: { username: 'tester1', password: 'Str0ng!Passw0rd' } } },
];

async function openDialog(page: Page, dialog: DialogCase): Promise<void> {
  await page.goto(dialog.path);
  await page.getByTestId(dialog.open).click();
  await expect(page.getByTestId(dialog.form)).toBeVisible();
  // nz-modal 開啟動畫結束時會把焦點移到關閉鈕；等它完成才輸入，避免按鍵落在關閉鈕
  await expect(page.locator('.ant-modal-close')).toBeFocused();
}

async function fillDialog(page: Page, dialog: DialogCase): Promise<void> {
  for (const [id, label] of dialog.selects ?? []) {
    const value = await page.getByTestId(id).locator('option').filter({ hasText: label }).first().getAttribute('value');
    await page.getByTestId(id).selectOption(value!);
  }
  for (const [id, value] of dialog.fields) await page.getByTestId(id).fill(value);
}

const saveButton = (page: Page) => page.locator('.ant-modal-footer .ant-btn-primary');
const enterField = (page: Page, dialog: DialogCase) => page.getByTestId(dialog.fields.at(-1)![0]);

for (const dialog of DIALOGS) {
  test(`UI-ENTER-E01 ${dialog.name}：必填未填按 Enter 聚焦第一個錯誤欄位，不寫入`, async ({ page }) => {
    const writes = await mockApi(page, created);
    await openDialog(page, dialog);
    // 編輯既有資料的對話框先清空必填欄位
    if (dialog.write.method === 'PUT') await page.getByTestId(dialog.required).fill('');
    await enterField(page, dialog).press('Enter');
    await expect(page.getByTestId(dialog.required)).toBeFocused();
    await expect(page.getByTestId(dialog.required)).toHaveAttribute('aria-invalid', 'true');
    await expect(page.getByTestId(dialog.form).getByRole('alert').first()).toBeVisible();
    await expect(page.getByTestId(dialog.form)).toBeVisible();
    expect(writes).toEqual([]);
  });

  test(`UI-ENTER-E02 ${dialog.name}：保存中再按 Enter 只送一次，內容與頁尾保存相同`, async ({ page }) => {
    let release!: () => void;
    const held = new Promise<void>((resolve) => { release = resolve; });
    const writes = await mockApi(page, async (route) => { await held; await created(route); });
    await openDialog(page, dialog);
    await fillDialog(page, dialog);
    await enterField(page, dialog).press('Enter');
    await expect.poll(() => writes.length).toBe(1);
    await enterField(page, dialog).press('Enter');
    await enterField(page, dialog).press('Enter');
    await expect(saveButton(page)).toHaveClass(/ant-btn-loading/);
    release();
    await expect(page.getByTestId(dialog.form)).toBeHidden();
    expect(writes).toHaveLength(1);
    expect(writes[0]).toMatchObject(dialog.write);

    await openDialog(page, dialog);
    await fillDialog(page, dialog);
    await saveButton(page).click();
    await expect(page.getByTestId(dialog.form)).toBeHidden();
    expect(writes).toHaveLength(2);
    expect(writes[1]).toEqual(writes[0]);
  });

  test(`UI-ENTER-E03 ${dialog.name}：按住 Enter 直到保存完成、對話框關閉，仍只寫入一次`, async ({ page }) => {
    const writes = await mockApi(page, created);
    await openDialog(page, dialog);
    await fillDialog(page, dialog);
    await enterField(page, dialog).focus();
    // 同一鍵重複 down 會產生 repeat 事件，與按住不放相同
    for (let i = 0; i < 25; i++) await page.keyboard.down('Enter');
    await page.keyboard.up('Enter');
    await expect.poll(() => writes.length).toBeGreaterThan(0);
    await page.waitForTimeout(300);
    expect(writes).toHaveLength(1);
  });
}

const TEXTAREAS = [
  { dialog: '審批代理', field: 'sys-approval-delegation-remark', key: 'remark' },
  { dialog: 'IP 白名單', field: 'ip-description', key: 'description' },
  { dialog: '角色', field: 'sys-role-description', key: 'description' },
];
for (const { dialog: name, field, key } of TEXTAREAS) {
  test(`UI-ENTER-E04 ${name}：多行欄位 Enter 只換行，保存後保留換行`, async ({ page }) => {
    const dialog = DIALOGS.find((d) => d.name === name)!;
    const writes = await mockApi(page, created);
    await openDialog(page, dialog);
    await fillDialog(page, dialog);
    const area = page.getByTestId(field);
    await area.fill('第一行');
    await area.press('End');
    await area.press('Enter');
    await area.pressSequentially('第二行');
    await expect(area).toHaveValue('第一行\n第二行');
    await expect(page.getByTestId(dialog.form)).toBeVisible();
    expect(writes).toEqual([]);

    await enterField(page, dialog).press('Enter');
    await expect(page.getByTestId(dialog.form)).toBeHidden();
    expect(writes).toHaveLength(1);
    expect(writes[0].body).toMatchObject({ [key]: '第一行\n第二行' });
  });
}

test('UI-ENTER-E05 角色資料範圍下拉：Enter 只開啟及選取，不送出表單', async ({ page }) => {
  const dialog = DIALOGS.find((d) => d.name === '角色')!;
  const writes = await mockApi(page, created);
  await openDialog(page, dialog);
  await fillDialog(page, dialog);
  await page.locator('#role-scope').press('Enter');
  await expect(page.locator('nz-option-item').first()).toBeVisible();
  await page.keyboard.press('ArrowDown');
  await page.keyboard.press('Enter');
  await expect(page.locator('nz-option-item')).toHaveCount(0);
  await expect(page.getByTestId(dialog.form)).toBeVisible();
  expect(writes).toEqual([]);
});

for (const theme of ['light', 'dark'] as const) {
  for (const { name, error, status, message } of [
    { name: '客戶分類', error: 'md-category-save-error', status: 409, message: /已使用該分類代碼/ },
    { name: '分店', error: 'sys-organization-save-error', status: 500, message: /失敗|錯誤|無法/ },
  ]) {
    test(`UI-ENTER-E06 ${name}：Enter 保存遇 ${status} 時顯示原因並保留輸入，再按 Enter 可重試（${theme}）`, async ({ page, pageErrors }) => {
      const dialog = DIALOGS.find((d) => d.name === name)!;
      pageErrors.allow(/Failed to load resource/);
      if (status === 500) pageErrors.allowApi5xx(new RegExp(`${dialog.write.path}$`), 500);
      let fail = true;
      const writes = await mockApi(page, (route) => fail
        ? route.fulfill({ status, json: { status, errorCode: status === 409 ? 'MD.CUSTOMER_CATEGORY.DUPLICATE_CODE' : 'COMMON.SERVER.ERROR', traceId: 'trace-enter' } })
        : created(route));
      await page.goto(dialog.path);
      if (theme === 'dark') await chooseTheme(page, 'dark');
      await page.getByTestId(dialog.open).click();
      await expect(page.locator('.ant-modal-close')).toBeFocused();
      await fillDialog(page, dialog);
      await enterField(page, dialog).press('Enter');
      await expect(page.getByTestId(error)).toContainText(message);
      for (const [id, value] of dialog.fields) await expect(page.getByTestId(id)).toHaveValue(value);
      await page.locator('.ant-modal-content').screenshot({ path: `${out}/enter-submit-${status}-${theme}-zh-Hant.png` });
      fail = false;
      await enterField(page, dialog).press('Enter');
      await expect(page.getByTestId(dialog.form)).toBeHidden();
      expect(writes).toHaveLength(2);
      expect(writes[1]).toEqual(writes[0]);
    });
  }
}
