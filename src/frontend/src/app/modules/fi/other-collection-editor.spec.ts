import { ANIMATION_MODULE_TYPE, signal } from '@angular/core';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideHttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { APP_ICONS } from '../../core/icons';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import { CompanyContextService } from '../../core/company/company-context.service';
import { PermissionService } from '../../core/auth/permission.service';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { OtherCollectionEditor } from './other-collection-editor';

describe('FI-OC-UI-011 editor actions', () => {
  beforeEach(() => TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(),
    ...provideTestTranslations('en'), provideNzIcons(APP_ICONS), { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
    { provide: CompanyContextService, useValue: { current: signal({ id: 1 }) } },
    { provide: PermissionService, useValue: { has: () => true } }] }));
  afterEach(() => TestBed.inject(HttpTestingController).verify());

  it('FI-OC-UI-011 blocks empty draft before a write and shows field reasons', () => {
    const fixture = TestBed.createComponent(OtherCollectionEditor);
    fixture.componentRef.setInput('collectionId', null);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(r => r.url === '/api/v1/md/income-expense-categories').flush({ items: [], totalCount: 0 });
    http.expectOne(r => r.url === '/api/v1/md/fund-accounts').flush({ items: [], totalCount: 0 });
    fixture.nativeElement.querySelector('[data-testid="fi-oc-save"]').click();
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Choose an income category');
    http.expectNone(r => r.method === 'POST' && r.url === '/api/v1/ar/other-collections');
  });

  it('FI-OC-UI-012 duplicate reference keeps input, then a saved response is read back', () => {
    const fixture = TestBed.createComponent(OtherCollectionEditor);
    fixture.componentRef.setInput('collectionId', null); fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(r => r.url === '/api/v1/md/income-expense-categories').flush({ items: [], totalCount: 0 });
    http.expectOne(r => r.url === '/api/v1/md/fund-accounts').flush({ items: [], totalCount: 0 });
    fixture.componentInstance.draft = { payerDescription: 'Insurer', incomeCategoryId: 3, bankAccountId: 9,
      bankReference: 'DP-1', businessDate: '2026-11-27', amount: '12.3400', remark: '' };
    fixture.componentInstance.save();
    http.expectOne(r => r.method === 'POST' && r.url === '/api/v1/ar/other-collections')
      .flush({ errorCode: 'FI.OTHER_COLLECTION.BANK_REFERENCE_DUPLICATE' }, { status: 409, statusText: 'Conflict' });
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('already used');
    expect(fixture.componentInstance.draft.bankReference).toBe('DP-1');
    expect(fixture.nativeElement.querySelector('[data-testid="fi-oc-reference-error"]')?.textContent).toContain('already used');
    expect(fixture.nativeElement.querySelector('[data-testid="fi-oc-reference"]').getAttribute('aria-invalid')).toBe('true');
    expect(fixture.nativeElement.querySelector('[data-testid="fi-oc-write-error"]'),
      'the duplicate reason is shown once, beside the field, not repeated in the header').toBeNull();
    fixture.componentInstance.draft.bankReference = 'DP-2';
    fixture.componentInstance.save();
    http.expectOne(r => r.method === 'POST' && r.url === '/api/v1/ar/other-collections').flush({ id: 7 });
    http.expectOne('/api/v1/ar/other-collections/7').flush('{"id":7,"documentNo":"OC7","payerDescription":"Insurer",' +
      '"incomeCategoryId":3,"bankAccountId":9,"bankReference":"DP-2","businessDate":"2026-11-27",' +
      '"currency":"TWD","amount":12.3400,"remark":null,"status":"Draft","version":1,"journalId":null}');
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Collection saved');
    expect(fixture.componentInstance.detail()?.amount).toBe('12.3400');
  });

  const savedJson = (status: string, version: number, journalId: number | null) =>
    `{"id":7,"documentNo":"OC7","payerDescription":"Insurer","incomeCategoryId":3,"bankAccountId":9,"bankReference":"DP-2",` +
    `"businessDate":"2026-11-27","currency":"TWD","amount":12.34,"remark":null,"status":"${status}","version":${version},"journalId":${journalId}}`;
  const openSaved = () => {
    const fixture = TestBed.createComponent(OtherCollectionEditor);
    fixture.componentRef.setInput('collectionId', 7); fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(r => r.url === '/api/v1/md/income-expense-categories').flush({ items: [], totalCount: 0 });
    http.expectOne(r => r.url === '/api/v1/md/fund-accounts').flush({ items: [], totalCount: 0 });
    http.expectOne('/api/v1/ar/other-collections/7').flush(savedJson('Draft', 1, null));
    fixture.detectChanges();
    return { fixture, http };
  };

  it('FI-OC-UI-013 zero-step submit that posts says approved and posted, not waiting', () => {
    const { fixture, http } = openSaved();
    fixture.nativeElement.querySelector('[data-testid="fi-oc-submit"]').click();
    http.expectOne('/api/v1/ar/other-collections/7/submit')
      .flush({ id: 7, documentNo: 'OC7', status: 'Posted', version: 3, approval: null, posting: { journalId: 55 } });
    http.expectOne('/api/v1/ar/other-collections/7').flush(savedJson('Posted', 3, 55));
    fixture.detectChanges();
    const notice = fixture.nativeElement.querySelector('[data-testid="fi-oc-notice"]').textContent as string;
    expect(notice).toContain('OC7');
    expect(notice).toContain('approved and posted');
    expect(notice).not.toContain('waiting');
  });

  it('FI-OC-UI-014 submit that waits for approval says nothing is posted yet', () => {
    const { fixture, http } = openSaved();
    fixture.nativeElement.querySelector('[data-testid="fi-oc-submit"]').click();
    http.expectOne('/api/v1/ar/other-collections/7/submit')
      .flush({ id: 7, documentNo: 'OC7', status: 'Pending', version: 2, approval: {}, posting: null });
    http.expectOne('/api/v1/ar/other-collections/7').flush(savedJson('Pending', 2, null));
    fixture.detectChanges();
    const notice = fixture.nativeElement.querySelector('[data-testid="fi-oc-notice"]').textContent as string;
    expect(notice).toContain('OC7');
    expect(notice).toContain('waiting for approval');
    expect(notice).toContain('Nothing has been posted');
  });

  it('FI-OC-UI-015 delete reports the deleted document number to the list', () => {
    const { fixture, http } = openSaved();
    const deleted: string[] = [];
    fixture.componentInstance.deleted.subscribe(no => deleted.push(no));
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    fixture.nativeElement.querySelector('[data-testid="fi-oc-delete"]').click();
    http.expectOne(r => r.method === 'DELETE' && r.url === '/api/v1/ar/other-collections/7').flush(null, { status: 204, statusText: 'No Content' });
    expect(deleted).toEqual(['OC7']);
  });

  it('FI-OC-UI-016 reload button after a conflict keeps its natural width', () => {
    const { fixture, http } = openSaved();
    fixture.nativeElement.querySelector('[data-testid="fi-oc-submit"]').click();
    http.expectOne('/api/v1/ar/other-collections/7/submit')
      .flush({ errorCode: 'FI.OTHER_COLLECTION.VERSION_CONFLICT' }, { status: 409, statusText: 'Conflict' });
    fixture.detectChanges();
    const reload = fixture.nativeElement.querySelector('[data-testid="fi-oc-reload"]') as HTMLElement;
    expect(reload.parentElement?.classList.contains('recover')).toBe(true);
  });

  it('FI-OC-UI-017 category choices ask MD for income categories only', () => {
    const fixture = TestBed.createComponent(OtherCollectionEditor);
    fixture.componentRef.setInput('collectionId', null); fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    const categories = http.expectOne(r => r.url === '/api/v1/md/income-expense-categories');
    expect(categories.request.params.get('direction')).toBe('Income');
    categories.flush({ items: [], totalCount: 0 });
    http.expectOne(r => r.url === '/api/v1/md/fund-accounts').flush({ items: [], totalCount: 0 });
  });

  it('FI-OC-UI-018 posted collection is read-only and shows its journal', () => {
    const fixture = TestBed.createComponent(OtherCollectionEditor);
    fixture.componentRef.setInput('collectionId', 7); fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(r => r.url === '/api/v1/md/income-expense-categories').flush({ items: [], totalCount: 0 });
    http.expectOne(r => r.url === '/api/v1/md/fund-accounts').flush({ items: [], totalCount: 0 });
    http.expectOne('/api/v1/ar/other-collections/7').flush(savedJson('Posted', 3, 55));
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.textContent).toContain('#55');
    expect(root.textContent).toContain('cannot be edited');
    for (const id of ['edit', 'submit', 'delete', 'withdraw']) expect(root.querySelector(`[data-testid="fi-oc-${id}"]`)).toBeNull();
  });

  it('FI-OC-UI-019 a 400 marks the named fields next to their inputs and keeps the typed values', () => {
    const fixture = TestBed.createComponent(OtherCollectionEditor);
    fixture.componentRef.setInput('collectionId', null); fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(r => r.url === '/api/v1/md/income-expense-categories').flush({ items: [], totalCount: 0 });
    http.expectOne(r => r.url === '/api/v1/md/fund-accounts').flush({ items: [], totalCount: 0 });
    fixture.componentInstance.draft = { payerDescription: 'Insurer', incomeCategoryId: 3, bankAccountId: 9,
      bankReference: 'DP-1', businessDate: '2026-12-10', amount: '5', remark: '' };
    fixture.componentInstance.save();
    http.expectOne(r => r.method === 'POST' && r.url === '/api/v1/ar/other-collections')
      .flush({ errors: { amount: ['too large'] } }, { status: 400, statusText: 'Bad Request' });
    fixture.detectChanges();
    expect(fixture.componentInstance.issues()).toEqual({ amount: 'amountInvalid' });
    expect(fixture.nativeElement.querySelector('[data-testid="fi-oc-amount"]').getAttribute('aria-invalid')).toBe('true');
    expect(fixture.componentInstance.draft.amount).toBe('5');
  });

  it('FI-OC-UI-020 a 422 missing income mapping on submit names the cause and never claims success', () => {
    const { fixture, http } = openSaved();
    fixture.nativeElement.querySelector('[data-testid="fi-oc-submit"]').click();
    http.expectOne('/api/v1/ar/other-collections/7/submit')
      .flush({ errorCode: 'FI.OTHER_COLLECTION_POSTING.MAPPING_MISSING' }, { status: 422, statusText: 'Unprocessable' });
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.textContent).toContain('income account mapping is missing');
    expect(root.querySelector('[data-testid="fi-oc-notice"]')).toBeNull();
    expect(root.querySelector('[data-testid="fi-oc-reload"]')).toBeNull();
    expect(fixture.componentInstance.detail()?.status).toBe('Draft');
  });
});
