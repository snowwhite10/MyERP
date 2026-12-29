import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslateService } from '@ngx-translate/core';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import { of } from 'rxjs';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { PermissionService } from '../../core/auth/permission.service';
import { APP_ICONS } from '../../core/icons';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';
import { SupplierStatementPage } from './supplier-statement.page';

const API = '/api/v1/bi/reports/supplier-statement';
const supplier = { id: 9, code: 'S009', name: 'Kestrel Metals', categoryId: null, isActive: true, version: 1 };
const line = (seq: number, kind: string, amount: string, balance: string) =>
  `{"lineId":${seq},"businessDate":"2026-03-0${seq}","postingTime":"2026-03-0${seq}T10:00:00","postingSequence":${seq},`
  + `"movementKind":"${kind}","sourceModule":"${kind === 'Charge' ? 'PUR' : 'FI'}","sourceId":${200 + seq},"journalId":${600 + seq},`
  + `"signedAmount":${amount},"runningBalance":${balance}}`;
const page = (opts: { manifestId?: number; page?: number; total?: number; lines?: string[] } = {}) =>
  `{"manifestId":${opts.manifestId ?? 77},"from":"2026-03-01","through":"2026-03-31","baseCurrency":"TWD",`
  + `"capturedAt":"2026-12-10T20:20:00+08:00","expiresAt":"2026-12-10T20:30:00+08:00","opening":500.0001,`
  + `"charges":1200.25,"allocations":700,"closing":1000.2501,"totalLines":${opts.total ?? 2},`
  + `"page":${opts.page ?? 1},"pageSize":50,"lines":[${(opts.lines ?? [line(1, 'Charge', '1200.25', '1700.2501'),
    line(2, 'Allocation', '-700', '1000.2501')]).join(',')}]}`;

describe('BI-SSTMT-UI supplier statement page (WU-FI-009b3)', () => {
  const select = vi.fn(() => of([supplier]));
  let granted: Set<string>;
  beforeEach(() => {
    select.mockClear();
    granted = new Set(['BI.SUPPLIER_STATEMENT.VIEW', 'AP.STATEMENT.VIEW', 'BI.SUPPLIER_STATEMENT.EXPORT']);
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS),
      { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: ErpDialogService, useValue: { select } },
      { provide: PermissionService, useValue: { has: (code: string) => granted.has(code),
        hasAny: (codes: string[]) => codes.some(code => granted.has(code)) } }] });
  });
  afterEach(() => { TestBed.inject(HttpTestingController).verify(); vi.restoreAllMocks(); });

  function open(language: 'en' | 'zh-Hant' | 'zh-Hans' = 'en') {
    if (language !== 'en') TestBed.inject(TranslateService).use(language);
    const fixture = TestBed.createComponent(SupplierStatementPage);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    const element = fixture.nativeElement as HTMLElement;
    const text = (id: string) => element.querySelector(`[data-testid="${id}"]`)?.textContent?.trim() ?? null;
    const view = fixture.componentInstance;
    const choose = () => { view.pickPartner(); view.from = '2026-03-01'; view.through = '2026-03-31'; };
    const render = () => { fixture.detectChanges(); };
    return { view, http, element, text, choose, render };
  }
  const first = (http: HttpTestingController): TestRequest => http.expectOne(r => r.url === API);

  it('BI-SSTMT-UI-001 captures with supplierId, shows payables, payments applied and no credits row', () => {
    const { view, http, text, choose, render, element } = open();
    expect(element.querySelector('[data-testid="bi-supplier-statement"]')).not.toBeNull();
    expect(text('bi-stmt-partner')).toBe('No supplier selected');
    choose(); view.load();
    const request = first(http);
    expect(request.request.params.get('supplierId')).toBe('9');
    expect(request.request.params.has('customerId')).toBe(false);
    expect(request.request.params.has('manifestId')).toBe(false);
    request.flush(page());
    render();
    expect(element.querySelector('h1')?.textContent).toBe('Supplier statement');
    expect(text('bi-stmt-summary-partner')).toBe('S009 · Kestrel Metals');
    expect(text('bi-stmt-opening')).toBe('500.0001 TWD');
    expect(text('bi-stmt-charges')).toBe('1,200.25 TWD');
    // FI sends the positive magnitude 700; the summary shows its effect so opening + payables - 700 = closing.
    expect(text('bi-stmt-allocations')).toBe('-700 TWD');
    expect(element.querySelector('[data-testid="bi-stmt-allocations"]')?.classList).toContain('negative');
    expect(text('bi-stmt-closing')).toBe('1,000.2501 TWD');
    expect(element.querySelector('[data-testid="bi-stmt-credits"]')).toBeNull();
    const summary = text('bi-stmt-summary')!;
    expect(summary).toContain('Payables');
    expect(summary).toContain('Payments applied');
    expect(text('bi-stmt-line-1')).toContain('Payable');
    // Without a document number from the owning module, the source is the translated document type, not a module code.
    expect(text('bi-stmt-source-1')).toBe('Purchase invoice');
    expect(text('bi-stmt-source-2')).toBe('Payment write-off');
    expect(text('bi-stmt-line-2')).toContain('Payment applied');
    expect(select).toHaveBeenCalledWith(expect.objectContaining({ titleKey: 'layout.statement.supplier.choose' }));
  });

  it('BI-SSTMT-UI-002 later pages and export reuse the viewed manifest with supplierId', async () => {
    vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:x');
    vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => undefined);
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => undefined);
    const { view, http, choose } = open();
    choose(); view.load();
    first(http).flush(page({ total: 120 }));
    view.goTo(2);
    const next = first(http);
    expect(next.request.params.get('manifestId')).toBe('77');
    expect(next.request.params.get('supplierId')).toBe('9');
    next.flush(page({ total: 120, page: 2 }));
    view.exportCsv();
    const request = http.expectOne(r => r.url === `${API}/export`);
    expect(request.request.params.get('manifestId')).toBe('77');
    expect(request.request.params.get('supplierId')).toBe('9');
    request.flush(new Blob(['RowType\nOpening\nLine\nClosing\n']),
      { headers: { 'X-Export-Row-Count': '1', 'X-Statement-Manifest-Id': '77' } });
    await vi.waitFor(() => expect(view.notice()).toEqual({ count: 1 }));
    expect(click).toHaveBeenCalledTimes(1);
  });

  it('BI-SSTMT-UI-003 requires a supplier first; 404 names the supplier, not the customer', () => {
    const { view, http, text, render, choose } = open();
    view.load(); render();
    expect(text('bi-stmt-input-error')).toBe('Choose a supplier first.');
    http.expectNone(API);
    choose(); view.load();
    first(http).flush({ errorCode: 'FI.STATEMENT.SUPPLIER_NOT_FOUND' }, { status: 404, statusText: 'x' });
    render();
    expect(text('bi-stmt-error')).toContain('This supplier was not found');
    expect(view.statement()).toBeNull();
  });

  it('BI-SSTMT-UI-004 uses supplier grants: client export grant does not enable export', () => {
    granted = new Set(['BI.SUPPLIER_STATEMENT.VIEW', 'AP.STATEMENT.VIEW', 'BI.CLIENT_STATEMENT.EXPORT']);
    const { text, element } = open();
    expect((element.querySelector('[data-testid="bi-stmt-export"]') as HTMLButtonElement).disabled).toBe(true);
    expect(text('bi-stmt-export-reason')).toBe('Export needs the supplier statement export permission.');
  });

  it('BI-SSTMT-UI-005 an unknown movement kind is shown as sent and the current page is not refetched', () => {
    const { view, http, text, render, choose } = open();
    choose(); view.load();
    first(http).flush(page({ total: 1, lines: [line(1, 'Credit', '-5', '495.0001')] }));
    render();
    expect(text('bi-stmt-line-1')).toContain('Credit');
    view.goTo(1);
    expect(view.statement()?.page).toBe(1);
    http.expectNone(API);
  });

  it.each([['zh-Hant', '供應商對帳單', '付款核銷', '請選擇供應商'], ['zh-Hans', '供应商对账单', '付款核销', '请选择供应商']] as const)(
    'BI-SSTMT-UI-006 renders supplier wording in %s', (language, title, kind, prompt) => {
      const { view, http, text, render, choose, element } = open(language);
      render();
      expect(element.querySelector('[data-testid="bi-stmt-table"]')?.textContent).toContain(prompt);
      choose(); view.load();
      first(http).flush(page());
      render();
      expect(element.querySelector('h1')?.textContent).toBe(title);
      expect(text('bi-stmt-line-2')).toContain(kind);
    });
});
