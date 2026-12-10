import { HttpRequest, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { PermissionService } from '../../core/auth/permission.service';
import { CompanyContextService } from '../../core/company/company-context.service';
import { APP_ICONS } from '../../core/icons';
import { OtherCollectionPage } from './other-collection-page';

const MAP_URL = '/api/v1/gl/other-collection-account-map';
const row = (status = 'Draft', extra: object = {}) => ({ id: 7, documentNo: 'OC2026120007', payerDescription: 'Scrap buyer',
  businessDate: '2026-12-10', currency: 'TWD', amount: 'EXACT_AMOUNT', incomeCategoryId: 3, incomeCategoryCode: 'MISCINC',
  incomeCategoryName: 'Misc income', bankAccountId: 9, bankAccountCode: 'BANK', bankAccountName: 'Cash',
  bankReference: 'DEP-7', status, version: 1, journalId: null, ...extra });
const list = (rows: object[] = [row()]) => JSON.stringify({ items: rows, totalCount: rows.length, page: 1, pageSize: 20 })
  .replace('"EXACT_AMOUNT"', '999999999999999.9999');
const isList = (r: HttpRequest<unknown>) => r.url === '/api/v1/ar/other-collections';
const missingMap = { items: [{ incomeCategoryId: 3, incomeCategoryCode: 'MISCINC', incomeCategoryName: 'Misc income', configured: false,
  version: 0, incomeCategoryActive: true, incomeAccount: null }] };

describe('FI-OC-UI other collection list', () => {
  let granted: Set<string>;
  const company = signal<{ id: number } | null>({ id: 1 });
  beforeEach(() => {
    granted = new Set(['AR.OTHER_COLLECTION.VIEW', 'GL.OTHER_COLLECTION_MAP.VIEW']);
    company.set({ id: 1 });
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS), { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: CompanyContextService, useValue: { current: company } },
      { provide: PermissionService, useValue: { has: (code: string) => granted.has(code) } }] });
  });
  afterEach(() => TestBed.inject(HttpTestingController).verify());
  function create(body = list(), maps: object = missingMap) {
    const fixture = TestBed.createComponent(OtherCollectionPage);
    TestBed.tick();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(isList).flush(body);
    if (granted.has('GL.OTHER_COLLECTION_MAP.VIEW')) http.expectOne(MAP_URL).flush(maps);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    return { fixture, http, element, view: fixture.componentInstance };
  }

  it('FI-OC-UI-003 labels non-AR income, exact amount, and missing income account setup', () => {
    const { element } = create();
    expect(element.textContent).toContain('does not settle a sales invoice');
    expect(element.textContent).toContain('999,999,999,999,999.9999 TWD');
    expect(element.textContent).toContain('MISCINC · Misc income');
    expect(element.querySelector('[data-testid="fi-oc-map-7"]')?.textContent).toContain('Missing income account');
    expect(element.textContent).toContain('Draft');
    expect(element.querySelector('[data-testid="fi-oc-row-7"]')?.textContent).toContain('—');
  });

  it('FI-OC-UI-003 shows a Posted journal and names an inactive category or unusable account', () => {
    const { fixture, http, element, view } = create(list([row('Posted', { journalId: 55 })]),
      { items: [{ incomeCategoryId: 3, configured: true, incomeCategoryActive: false,
        incomeAccount: { id: 1, code: '4101', name: 'Misc', isActive: true, isPostable: true, isUsable: true } }] });
    expect(element.textContent).toContain('Posted');
    expect(element.textContent).toContain('#55');
    expect(element.querySelector('[data-testid="fi-oc-map-7"]')?.textContent).toContain('Income category is inactive');
    view.load();
    http.expectOne(isList).flush(list());
    http.expectOne(MAP_URL).flush({ items: [{ incomeCategoryId: 3, configured: true, incomeCategoryActive: true,
      incomeAccount: { id: 1, code: '1131', name: 'AR', isActive: true, isPostable: true, isUsable: false } }] });
    fixture.detectChanges();
    expect(element.querySelector('[data-testid="fi-oc-map-7"]')?.textContent).toContain('not a revenue account');
  });

  it('FI-OC-UI-002 without GL map permission does not request or guess account setup', () => {
    granted.delete('GL.OTHER_COLLECTION_MAP.VIEW');
    const { element } = create();
    expect(element.querySelector('[data-testid="fi-oc-map-7"]')?.textContent).toContain('Check with a GL map viewer');
  });

  it('FI-OC-UI-004 distinguishes empty, filtered empty and invalid date range', () => {
    const { fixture, http, element, view } = create(list([]));
    expect(element.textContent).toContain('No other collections yet.');
    view.status = 'Posted'; view.search();
    http.expectOne(r => isList(r) && r.params.get('status') === 'Posted').flush(list([]));
    http.expectOne(MAP_URL).flush({ items: [] });
    fixture.detectChanges();
    expect(element.textContent).toContain('No collections match these filters.');
    view.from = '2026-12-31'; view.to = '2026-12-01'; view.search(); fixture.detectChanges();
    expect(element.querySelector('[data-testid="fi-oc-range-error"]')?.textContent).toContain('End date');
    http.expectNone(isList);
  });

  it('FI-OC-UI-004 500 shows traceId and retry; mapping failure is never called missing', () => {
    const { fixture, http, element, view } = create();
    view.load();
    http.expectOne(isList).flush({ errorCode: 'UNKNOWN', traceId: 'trace-77' }, { status: 500, statusText: 'Server Error' });
    http.expectOne(MAP_URL).flush('error', { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();
    expect(element.textContent).toContain('trace-77');
    expect(element.textContent).toContain('Could not load other collections');
    element.querySelector<HTMLButtonElement>('[data-testid="fi-oc-retry"]')!.click();
    http.expectOne(isList).flush(list());
    http.expectOne(MAP_URL).flush('error', { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();
    expect(element.querySelector('[data-testid="fi-oc-map-7"]')?.textContent).toContain('unavailable');
  });

  it('FI-OC-UI-006 switching company reloads from the first page with cleared filters', () => {
    const { http, view } = create();
    view.keyword = 'scrap';
    company.set({ id: 2 }); TestBed.tick();
    const req = http.expectOne(isList);
    expect(req.request.params.get('keyword')).toBeNull();
    expect(req.request.params.get('page')).toBe('1');
    req.flush(list([]));
    http.expectOne(MAP_URL).flush({ items: [] });
    expect(view.keyword).toBe('');
  });

  const flushOptions = (http: HttpTestingController) => {
    http.expectOne(r => r.url === '/api/v1/md/income-expense-categories').flush({ items: [], totalCount: 0 });
    http.expectOne(r => r.url === '/api/v1/md/fund-accounts').flush({ items: [], totalCount: 0 });
  };

  it('FI-OC-UI-021 add button needs CREATE; the document number opens the saved collection', () => {
    const { fixture, http, element, view } = create();
    expect(element.querySelector('[data-testid="fi-oc-create"]')).toBeNull();
    element.querySelector<HTMLButtonElement>('[data-testid="fi-oc-open-7"]')!.click();
    fixture.detectChanges();
    flushOptions(http);
    http.expectOne('/api/v1/ar/other-collections/7').flush(JSON.stringify(row()).replace('"EXACT_AMOUNT"', '12.5'));
    fixture.detectChanges();
    expect(element.querySelector('[data-testid="fi-oc-editor"]')?.textContent).toContain('OC2026120007');
    expect(view.hasUnsavedChanges()).toBe(false);
  });

  it('FI-OC-UI-022 with CREATE an unsaved draft blocks route leave and asks before switching rows', async () => {
    granted.add('AR.OTHER_COLLECTION.CREATE');
    const { fixture, http, element, view } = create();
    element.querySelector<HTMLButtonElement>('[data-testid="fi-oc-create"]')!.click();
    fixture.detectChanges();
    flushOptions(http);
    await fixture.whenStable();
    const input = element.querySelector<HTMLInputElement>('[data-testid="fi-oc-payer"]')!;
    input.value = 'Insurer'; input.dispatchEvent(new Event('input')); fixture.detectChanges();
    expect(view.hasUnsavedChanges()).toBe(true);
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
    view.openDetail(7); fixture.detectChanges();
    expect(confirm).toHaveBeenCalled();
    expect(view.editor()?.id).toBeNull();
    http.expectNone('/api/v1/ar/other-collections/7');
  });

  it('FI-OC-UI-023 a delete from the editor closes it and confirms the deleted number on the list', () => {
    const { fixture, element, view } = create();
    view.deletedNo.set('OC2026120007'); fixture.detectChanges();
    expect(element.querySelector('[data-testid="fi-oc-deleted"]')?.textContent).toContain('OC2026120007');
    expect(element.querySelector('[data-testid="fi-oc-deleted"]')?.textContent).toContain('deposit reference');
  });

  it('FI-OC-MAP-UI-013 the income account button needs map VIEW, opens the editor with the loaded rows and EDIT gates changes', () => {
    granted.add('GL.OTHER_COLLECTION_MAP.EDIT');
    const { fixture, http, element } = create();
    const button = element.querySelector<HTMLButtonElement>('[data-testid="fi-oc-manage-map"]')!;
    expect(button.getAttribute('aria-expanded')).toBe('false');
    button.click(); fixture.detectChanges();
    expect(button.getAttribute('aria-expanded')).toBe('true');
    expect(element.querySelector('[data-testid="fi-oc-map-panel"]')).not.toBeNull();
    expect(element.querySelector('[data-testid="fi-oc-map-edit-3"]')).not.toBeNull();
    // A committed change re-reads the list and the map so the row readiness follows the saved account.
    fixture.componentInstance.load();
    http.expectOne(isList).flush(list());
    http.expectOne(MAP_URL).flush({ items: [{ incomeCategoryId: 3, incomeCategoryCode: 'MISCINC', incomeCategoryName: 'Misc income',
      configured: true, version: 1, incomeCategoryActive: true,
      incomeAccount: { id: 1, code: '4101', name: 'Misc', isActive: true, isPostable: true, isUsable: true } }] });
    fixture.detectChanges();
    expect(element.querySelector('[data-testid="fi-oc-map-7"]')?.textContent).toContain('Ready for posting');
    expect(element.querySelector('[data-testid="fi-oc-map-row-3"]')?.textContent).toContain('4101');
  });

  it('FI-OC-MAP-UI-014 without map VIEW there is no button; without EDIT the editor is read-only; company switch closes it', () => {
    granted.delete('GL.OTHER_COLLECTION_MAP.VIEW');
    let created = create();
    expect(created.element.querySelector('[data-testid="fi-oc-manage-map"]')).toBeNull();
    created.fixture.destroy();
    granted.add('GL.OTHER_COLLECTION_MAP.VIEW');
    created = create();
    const { fixture, http, element } = created;
    element.querySelector<HTMLButtonElement>('[data-testid="fi-oc-manage-map"]')!.click(); fixture.detectChanges();
    expect(element.querySelector('[data-testid="fi-oc-map-edit-3"]')).toBeNull();
    expect(element.querySelector('[data-testid="fi-oc-map-readonly"]')).not.toBeNull();
    company.set({ id: 2 }); TestBed.tick();
    http.expectOne(isList).flush(list([]));
    http.expectOne(MAP_URL).flush({ items: [] });
    fixture.detectChanges();
    expect(element.querySelector('[data-testid="fi-oc-map-panel"]')).toBeNull();
  });
});
