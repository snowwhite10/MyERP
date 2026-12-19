import { HttpRequest, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { PermissionService } from '../../core/auth/permission.service';
import { CompanyContextService } from '../../core/company/company-context.service';
import { APP_ICONS } from '../../core/icons';
import { LocationStrategy } from '@angular/common';
import { ActivatedRoute, convertToParamMap, Router } from '@angular/router';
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
    expect(element.querySelector('[data-testid="fi-oc-scroll-hint"]')?.textContent).toContain('Scroll the table sideways');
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
    expect(element.querySelector('[data-testid="fi-oc-scroll-hint"]')).toBeNull();
    view.status = 'Posted'; view.search();
    http.expectOne(r => isList(r) && r.params.get('status') === 'Posted').flush(list([]));
    http.expectOne(MAP_URL).flush({ items: [] });
    fixture.detectChanges();
    expect(element.textContent).toContain('No other collections match these filters.');
    expect(element.querySelector('[data-testid="fi-oc-scroll-hint"]')).toBeNull();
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
    expect(element.querySelector('[data-testid="fi-oc-scroll-hint"]')).toBeNull();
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

describe('FI-OC-UI other collection list URL state (WU-FI-007c5)', () => {
  let query: Record<string, string>;
  let granted: Set<string>;
  const navigate = vi.fn((_commands: unknown[], _extras: { queryParams: Record<string, unknown> }) => Promise.resolve(true));
  const company = signal<{ id: number } | null>({ id: 1 });
  beforeEach(() => {
    query = {}; navigate.mockClear(); company.set({ id: 1 });
    granted = new Set(['AR.OTHER_COLLECTION.VIEW']);
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS), { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: ActivatedRoute, useFactory: () => ({ snapshot: { queryParamMap: convertToParamMap(query) } }) },
      { provide: Router, useValue: { navigate, createUrlTree: (_: unknown[], options: { queryParams: Record<string, unknown> }) => options.queryParams,
        serializeUrl: (params: Record<string, unknown>) => '/ar/other-collections?' + new URLSearchParams(Object.entries(params)
          .filter(([, value]) => value !== null).map(([key, value]) => [key, String(value)])).toString() } },
      { provide: LocationStrategy, useValue: { prepareExternalUrl: (url: string) => url } },
      { provide: CompanyContextService, useValue: { current: company } },
      { provide: PermissionService, useValue: { has: (code: string) => granted.has(code) } }] });
  });
  afterEach(() => TestBed.inject(HttpTestingController).verify());
  const lastQuery = () => navigate.mock.calls.at(-1)![1].queryParams;
  const params = (r: HttpRequest<unknown>) => ['keyword', 'status', 'from', 'to', 'page', 'pageSize', 'sort'].map(key => r.params.get(key));
  function start() {
    const fixture = TestBed.createComponent(OtherCollectionPage);
    TestBed.tick();
    const http = TestBed.inject(HttpTestingController);
    return { fixture, http, view: fixture.componentInstance, first: http.expectOne(isList) };
  }
  function flushEditor(http: HttpTestingController): void {
    http.expectOne(r => r.url === '/api/v1/md/income-expense-categories').flush({ items: [], totalCount: 0 });
    http.expectOne(r => r.url === '/api/v1/md/fund-accounts').flush({ items: [], totalCount: 0 });
    http.expectOne('/api/v1/ar/other-collections/7').flush(JSON.parse(JSON.stringify(row()).replace('"EXACT_AMOUNT"', '"12.5"')));
  }

  it('FI-OC-UI-030 restores keyword, status, dates, page, size and sort from a shared link into the first request', async () => {
    query = { keyword: ' DEP-7 ', status: 'Posted', from: '2026-12-01', to: '2026-12-31', page: '3', pageSize: '50', sort: 'amount' };
    const { fixture, first, view } = start();
    expect(params(first.request)).toEqual(['DEP-7', 'Posted', '2026-12-01', '2026-12-31', '3', '50', 'amount']);
    first.flush(list([row()]).replace('"totalCount":1', '"totalCount":120'));
    fixture.detectChanges(); await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    expect(element.querySelector<HTMLInputElement>('[data-testid="fi-oc-keyword"]')!.value).toBe('DEP-7');
    expect(element.querySelector<HTMLSelectElement>('[data-testid="fi-oc-status-filter"]')!.value).toBe('Posted');
    expect(element.querySelector('th[nzcolumnkey="amount"]')?.className).toContain('ant-table-column-sort');
    expect(element.querySelector('th[nzcolumnkey="businessDate"]')?.className).not.toContain('ant-table-column-sort');
    expect([view.keyword, view.status, view.from, view.to, view.page(), view.pageSize(), view.sort()])
      .toEqual(['DEP-7', 'Posted', '2026-12-01', '2026-12-31', 3, 50, 'amount']);
    expect(view.filtered()).toBe(true);
  });

  it('FI-OC-UI-031 invalid URL values fall back to defaults without an error or a bad request', () => {
    query = { keyword: 'x'.repeat(51), status: 'Deleted', from: '2026-02-30', to: 'bad', page: '-2', pageSize: '33', sort: 'payer' };
    const { fixture, first, view } = start();
    expect(params(first.request)).toEqual([null, null, null, null, '1', '20', '-businessDate']);
    first.flush(list());
    fixture.detectChanges();
    expect(view.error()).toBeNull();
    expect(view.rangeInvalid()).toBe(false);
    expect(view.filtered()).toBe(false);
    expect((fixture.nativeElement as HTMLElement).querySelector('[data-testid="fi-oc-range-error"]')).toBeNull();
  });

  it('FI-OC-UI-031 a reversed date range in the URL is dropped instead of blocking the list', () => {
    query = { from: '2026-12-31', to: '2026-12-01', status: 'Draft' };
    const { first, view } = start();
    expect(params(first.request).slice(0, 4)).toEqual([null, 'Draft', null, null]);
    first.flush(list());
    expect(view.rangeInvalid()).toBe(false);
  });

  it('FI-OC-UI-032 search writes the submitted filters to the URL, omits defaults and resets to page 1', () => {
    query = { page: '2' };
    const { first, http, view } = start();
    first.flush(list());
    view.keyword = '  Scrap '; view.status = 'Draft'; view.from = '2026-12-01'; view.search();
    const request = http.expectOne(isList);
    expect(params(request.request)).toEqual(['Scrap', 'Draft', '2026-12-01', null, '1', '20', '-businessDate']);
    request.flush(list());
    expect(lastQuery()).toEqual({ keyword: 'Scrap', status: 'Draft', from: '2026-12-01', to: null, page: null, pageSize: null, sort: null,
      collection: null, map: null });
    expect(navigate.mock.calls.at(-1)![1]).toMatchObject({ replaceUrl: true });
  });

  it('FI-OC-UI-032 paging and sort use the submitted filters, not unsent typing, and are written to the URL', () => {
    query = { status: 'Posted' };
    const { first, http, view } = start();
    first.flush(list());
    view.keyword = 'typed but not searched';
    view.onQuery({ pageIndex: 2, pageSize: 100, sort: [{ key: 'amount', value: 'descend' }], filter: [] });
    const request = http.expectOne(isList);
    expect(params(request.request)).toEqual([null, 'Posted', null, null, '2', '100', '-amount']);
    request.flush(list());
    expect(lastQuery()).toMatchObject({ keyword: null, status: 'Posted', page: 2, pageSize: 100, sort: '-amount' });
  });

  it('FI-OC-UI-033 an invalid range typed by the user keeps the URL and the last list unchanged', () => {
    const { first, http, view } = start();
    first.flush(list());
    navigate.mockClear();
    view.from = '2026-12-31'; view.to = '2026-12-01'; view.search();
    http.expectNone(isList);
    expect(navigate).not.toHaveBeenCalled();
    expect(view.rangeInvalid()).toBe(true);
  });

  it('FI-OC-UI-033 a deep link past the last page re-reads page 1 and corrects the URL', () => {
    query = { page: '9' };
    const { first, http, view } = start();
    first.flush(JSON.stringify({ items: [], totalCount: 3, page: 9, pageSize: 20 }));
    const retry = http.expectOne(isList);
    expect(retry.request.params.get('page')).toBe('1');
    retry.flush(list());
    expect(view.page()).toBe(1);
    expect(lastQuery()['page']).toBeNull();
  });

  it('FI-OC-UI-034 a company switch drops the restored query, reads page 1 and clears the URL', () => {
    query = { keyword: 'DEP', page: '2', sort: 'documentNo' };
    const { first, http, view } = start();
    first.flush(list());
    company.set({ id: 2 }); TestBed.tick();
    const request = http.expectOne(isList);
    expect(params(request.request)).toEqual([null, null, null, null, '1', '20', 'documentNo']);
    request.flush(list());
    expect(view.keyword).toBe('');
    expect(lastQuery()).toEqual({ keyword: null, status: null, from: null, to: null, page: null, pageSize: null, sort: 'documentNo',
      collection: null, map: null });
  });

  it('FI-OC-UI-035 restores a valid collection ID and keeps it while normalising list filters', () => {
    query = { collection: '7', status: 'Posted', page: '2' };
    const { first, view } = start();
    flushEditor(TestBed.inject(HttpTestingController));
    expect(view.editor()?.id).toBe(7);
    expect(first.request.params.get('status')).toBe('Posted');
    first.flush(list());
    expect(lastQuery()).toMatchObject({ collection: 7, status: 'Posted', page: 2 });
  });

  it('FI-OC-UI-036 document number is a real link; modified clicks preserve browser navigation', () => {
    query = { status: 'Posted' };
    const { fixture, first, view } = start();
    first.flush(list()); fixture.detectChanges();
    const link = (fixture.nativeElement as HTMLElement).querySelector<HTMLAnchorElement>('[data-testid="fi-oc-open-7"]')!;
    expect(link.tagName).toBe('A');
    expect(link.getAttribute('href')).toBe('/ar/other-collections?status=Posted&collection=7');
    const modified = new MouseEvent('click', { button: 0, ctrlKey: true, cancelable: true });
    view.onOpenClick(modified, 7);
    expect(modified.defaultPrevented).toBe(false);
    expect(view.editor()).toBeNull();
    const plain = new MouseEvent('click', { button: 0, cancelable: true });
    view.onOpenClick(plain, 7);
    fixture.detectChanges();
    flushEditor(TestBed.inject(HttpTestingController));
    expect(plain.defaultPrevented).toBe(true);
    expect(view.editor()?.id).toBe(7);
    expect(lastQuery()).toMatchObject({ status: 'Posted', collection: 7 });
  });

  it('FI-OC-UI-037 invalid IDs are dropped; closing, creating and company switching clear the collection ID', () => {
    granted.add('AR.OTHER_COLLECTION.CREATE');
    query = { collection: '7.5', status: 'Posted' };
    const { first, http, view } = start();
    first.flush(list());
    expect(view.editor()).toBeNull();
    view.openDetail(7);
    expect(lastQuery()).toMatchObject({ status: 'Posted', collection: 7 });
    view.closeDetail();
    expect(lastQuery()).toMatchObject({ status: 'Posted', collection: null });
    view.openCreate();
    expect(view.editor()?.id).toBeNull();
    expect(lastQuery()).toMatchObject({ collection: null });
    view.openDetail(7);
    company.set({ id: 2 }); TestBed.tick();
    http.expectOne(isList).flush(list());
    expect(view.editor()).toBeNull();
    expect(lastQuery()).toMatchObject({ status: null, collection: null });
  });

  it('FI-OC-UI-037 a dirty editor refused by the user keeps the old collection ID in the URL', () => {
    const { first, view } = start();
    first.flush(list());
    view.openDetail(7);
    const editor = { dirty: () => true, confirmDiscard: () => false };
    (view as unknown as { editorComponent: unknown }).editorComponent = editor;
    navigate.mockClear();
    view.openDetail(8);
    expect(view.editor()?.id).toBe(7);
    expect(navigate).not.toHaveBeenCalled();
  });

  it.each(['0', '-1', '9007199254740992', 'abc'])('FI-OC-UI-037 rejects invalid collection ID %s', value => {
    query = { collection: value };
    const { first, view } = start();
    first.flush(list());
    expect(view.editor()).toBeNull();
    expect(lastQuery()['collection']).toBeNull();
  });

  it('FI-OC-UI-038 the income account panel state is restored only with map VIEW and written when toggled', () => {
    query = { map: '1' };
    granted.add('GL.OTHER_COLLECTION_MAP.VIEW');
    let created = start();
    created.first.flush(list());
    created.http.expectOne(MAP_URL).flush(missingMap);
    created.fixture.detectChanges();
    expect(created.view.showMapEditor()).toBe(true);
    expect((created.fixture.nativeElement as HTMLElement).querySelector('[data-testid="fi-oc-map-panel"]')).not.toBeNull();
    expect(lastQuery()['map']).toBe(1);
    created.view.toggleMapEditor();
    expect(lastQuery()['map']).toBeNull();
    created.view.toggleMapEditor();
    expect(lastQuery()['map']).toBe(1);
    created.fixture.destroy();
    granted.delete('GL.OTHER_COLLECTION_MAP.VIEW');
    navigate.mockClear();
    created = start();
    created.first.flush(list());
    expect(created.view.showMapEditor()).toBe(false);
    expect(lastQuery()['map']).toBeNull();
  });

  it.each(['0', 'true', ''])('FI-OC-UI-038 ignores map=%s', value => {
    query = { map: value };
    granted.add('GL.OTHER_COLLECTION_MAP.VIEW');
    const { first, http, view } = start();
    first.flush(list());
    http.expectOne(MAP_URL).flush(missingMap);
    expect(view.showMapEditor()).toBe(false);
  });
});
