import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { APP_ICONS } from '../../core/icons';
import { OtherCollectionMapEditor } from './other-collection-map-editor';
import { OtherCollectionMapRow } from './other-collection.service';

const URL = '/api/v1/gl/other-collection-account-map/3';
const account = (extra: object = {}) => ({ id: 10, code: '4101', name: 'Misc income', isActive: true, isPostable: true, isUsable: true, ...extra });
const unconfigured: OtherCollectionMapRow = { incomeCategoryId: 3, incomeCategoryCode: 'MISCINC', incomeCategoryName: 'Misc income',
  incomeCategoryActive: true, configured: false, version: 0, incomeAccount: null };
const configured: OtherCollectionMapRow = { incomeCategoryId: 4, incomeCategoryCode: 'RENT', incomeCategoryName: 'Rent income',
  incomeCategoryActive: true, configured: true, version: 2, incomeAccount: account() };
const inactive: OtherCollectionMapRow = { incomeCategoryId: 5, incomeCategoryCode: 'OLD', incomeCategoryName: 'Old income',
  incomeCategoryActive: false, configured: true, version: 1, incomeAccount: account() };
const unusable: OtherCollectionMapRow = { incomeCategoryId: 6, incomeCategoryCode: 'SCRAP', incomeCategoryName: 'Scrap sales',
  incomeCategoryActive: true, configured: true, version: 1, incomeAccount: account({ id: 11, code: '1131', name: 'AR', isUsable: false }) };

describe('FI-OC-MAP-UI other collection income account map editor (6.35)', () => {
  let fixture: ComponentFixture<OtherCollectionMapEditor>;
  let http: HttpTestingController;
  let refreshes: number;
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS), { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' }] });
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());
  function create(rows: OtherCollectionMapRow[] = [unconfigured], canEdit = true, extra: Record<string, unknown> = {}) {
    fixture = TestBed.createComponent(OtherCollectionMapEditor);
    fixture.componentRef.setInput('rows', rows);
    fixture.componentRef.setInput('canEdit', canEdit);
    for (const [key, value] of Object.entries(extra)) fixture.componentRef.setInput(key, value);
    refreshes = 0; fixture.componentInstance.changed.subscribe(() => refreshes++);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }
  const q = (element: HTMLElement, id: string) => element.querySelector(`[data-testid="${id}"]`) as HTMLElement | null;
  // NgModel registers with the form in a microtask, so wait before typing like a user would.
  async function edit(element: HTMLElement, id: number, code: string) {
    q(element, `fi-oc-map-edit-${id}`)!.click(); fixture.detectChanges(); await fixture.whenStable();
    const input = q(element, 'fi-oc-map-code') as HTMLInputElement;
    input.value = code; input.dispatchEvent(new Event('input')); fixture.detectChanges();
    return input;
  }
  function save(element: HTMLElement) { q(element, 'fi-oc-map-form')!.dispatchEvent(new Event('submit')); fixture.detectChanges(); }

  it('FI-OC-MAP-UI-001 lists every income category with its account and readiness, including inactive and unconfigured', async () => {
    const element = create([unconfigured, configured, inactive, unusable]);
    expect(q(element, 'fi-oc-map-row-3')!.textContent).toContain('MISCINC · Misc income');
    expect(q(element, 'fi-oc-map-row-3')!.textContent).toContain('Missing income account');
    expect(q(element, 'fi-oc-map-row-4')!.textContent).toContain('4101 · Misc income');
    expect(q(element, 'fi-oc-map-row-4')!.textContent).toContain('Ready for posting');
    expect(q(element, 'fi-oc-map-row-5')!.textContent).toContain('Income category is inactive');
    expect(q(element, 'fi-oc-map-row-6')!.textContent).toContain('not a revenue account');
    expect(q(element, 'fi-oc-map-edit-3')!.getAttribute('aria-label')).toContain('MISCINC');
  });

  it('FI-OC-MAP-UI-002 a viewer without EDIT sees the map read-only with the reason and cannot open the form', async () => {
    const element = create([configured], false);
    expect(q(element, 'fi-oc-map-edit-4')).toBeNull();
    expect(q(element, 'fi-oc-map-readonly')!.textContent).toContain('ask a user who can edit');
    fixture.componentInstance.begin(configured); fixture.detectChanges();
    expect(q(element, 'fi-oc-map-code')).toBeNull();
  });

  it('FI-OC-MAP-UI-003 creates a mapping with version 0 and the trimmed code; success names category and account', async () => {
    const element = create();
    await edit(element, 3, '  4101  ');
    save(element);
    const req = http.expectOne(URL);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual({ version: 0, incomeAccountCode: '4101' });
    req.flush({ changed: true, row: { ...unconfigured, configured: true, version: 1, incomeAccount: account() } });
    fixture.detectChanges();
    const notice = q(element, 'fi-oc-map-notice')!;
    expect(notice.textContent).toContain('MISCINC');
    expect(notice.textContent).toContain('4101');
    expect(notice.querySelector('.ant-alert-success')).not.toBeNull();
    expect(q(element, 'fi-oc-map-code')).toBeNull();
    expect(refreshes).toBe(1);
  });

  it('FI-OC-MAP-UI-004 changes an existing mapping with the held version; changed=false is a warning, not success', async () => {
    const element = create([configured]);
    await edit(element, 4, '4101'); save(element);
    const req = http.expectOne('/api/v1/gl/other-collection-account-map/4');
    expect(req.request.body).toEqual({ version: 2, incomeAccountCode: '4101' });
    req.flush({ changed: false, row: configured }); fixture.detectChanges();
    const notice = q(element, 'fi-oc-map-notice')!;
    expect(notice.textContent).toContain('No change');
    expect(notice.querySelector('.ant-alert-warning')).not.toBeNull();
    expect(notice.querySelector('.ant-alert-success')).toBeNull();
  });

  it('FI-OC-MAP-UI-005 blank or 31-character codes are refused next to the field without a request; 30 characters is sent', async () => {
    const element = create();
    await edit(element, 3, '   '); save(element);
    expect(q(element, 'fi-oc-map-code-error')!.textContent).toContain('1–30');
    expect((q(element, 'fi-oc-map-code') as HTMLInputElement).getAttribute('aria-invalid')).toBe('true');
    fixture.componentInstance.code = 'A'.repeat(31); save(element);
    expect(q(element, 'fi-oc-map-code-error')).not.toBeNull();
    http.expectNone(URL);
    fixture.componentInstance.code = 'A'.repeat(30); save(element);
    http.expectOne(URL).flush({ changed: true, row: configured });
  });

  it('FI-OC-MAP-UI-006 422 names the account reason under the field, keeps the input and clears when the code is edited', async () => {
    const element = create();
    await edit(element, 3, '1131'); save(element);
    http.expectOne(URL).flush({ errorCode: 'FI.OTHER_COLLECTION_MAP.ACCOUNT_INVALID', reason: 'FI.OTHER_COLLECTION_MAP.NOT_REVENUE_ACCOUNT',
      field: 'incomeAccountCode' }, { status: 422, statusText: 'Unprocessable Entity' });
    fixture.detectChanges();
    expect(q(element, 'fi-oc-map-code-error')!.textContent).toContain('not a revenue account');
    expect((q(element, 'fi-oc-map-code') as HTMLInputElement).value).toBe('1131');
    expect(q(element, 'fi-oc-map-notice')).toBeNull();
    expect(refreshes).toBe(0);
    await edit(element, 3, '9999');
    expect(q(element, 'fi-oc-map-code-error')).toBeNull();
    save(element);
    http.expectOne(URL).flush({ errorCode: 'FI.OTHER_COLLECTION_MAP.ACCOUNT_INVALID', reason: 'MD.ACCOUNT.NOT_FOUND' },
      { status: 422, statusText: 'Unprocessable Entity' });
    fixture.detectChanges();
    expect(q(element, 'fi-oc-map-code-error')!.textContent).toContain('No account with this code');
  });

  it('FI-OC-MAP-UI-007 inactive, has-children, unknown 422 reasons and a 400 on the code are field messages too', async () => {
    const element = create();
    const cases: [object, number, string][] = [
      [{ errorCode: 'FI.OTHER_COLLECTION_MAP.ACCOUNT_INVALID', reason: 'MD.ACCOUNT.INACTIVE' }, 422, 'inactive'],
      [{ errorCode: 'FI.OTHER_COLLECTION_MAP.ACCOUNT_INVALID', reason: 'MD.ACCOUNT.NOT_POSTABLE' }, 422, 'child accounts'],
      [{ errorCode: 'FI.OTHER_COLLECTION_MAP.ACCOUNT_INVALID', reason: 'SOMETHING.NEW' }, 422, 'cannot be used'],
      [{ errorCode: 'COMMON.REQUEST.VALIDATION_FAILED', errors: { incomeAccountCode: ['too long'] } }, 400, '1–30'],
    ];
    for (const [body, status, text] of cases) {
      await edit(element, 3, '4101'); save(element);
      http.expectOne(URL).flush(body, { status, statusText: 'Error' }); fixture.detectChanges();
      expect(q(element, 'fi-oc-map-code-error')!.textContent).toContain(text);
    }
  });

  it('FI-OC-MAP-UI-008 a stale version closes the form, explains the conflict and asks the page to re-read the map', async () => {
    const element = create([configured]);
    await edit(element, 4, '4102'); save(element);
    http.expectOne('/api/v1/gl/other-collection-account-map/4')
      .flush({ errorCode: 'FI.OTHER_COLLECTION_MAP.VERSION_CONFLICT' }, { status: 409, statusText: 'Conflict' });
    fixture.detectChanges();
    expect(q(element, 'fi-oc-map-code')).toBeNull();
    expect(q(element, 'fi-oc-map-error')!.textContent).toContain('Another user changed this account mapping');
    expect(refreshes).toBe(1);
  });

  it('FI-OC-MAP-UI-009 a deleted category (404) closes the form and re-reads; 500 keeps input with traceId; offline is explained', async () => {
    const element = create();
    await edit(element, 3, '4101'); save(element);
    http.expectOne(URL).flush({ errorCode: 'FI.OTHER_COLLECTION_MAP.CATEGORY_NOT_FOUND' }, { status: 404, statusText: 'Not Found' });
    fixture.detectChanges();
    expect(q(element, 'fi-oc-map-error')!.textContent).toContain('income category was deleted');
    expect(q(element, 'fi-oc-map-code')).toBeNull();
    expect(refreshes).toBe(1);
    await edit(element, 3, '4101'); save(element);
    http.expectOne(URL).flush({ traceId: 'trace-oc-map' }, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();
    expect(q(element, 'fi-oc-map-error')!.textContent).toContain('trace-oc-map');
    expect((q(element, 'fi-oc-map-code') as HTMLInputElement).value).toBe('4101');
    expect(q(element, 'fi-oc-map-save')!.hasAttribute('disabled')).toBe(false);
    save(element);
    http.expectOne(URL).error(new ProgressEvent('error'), { status: 0, statusText: 'Unknown Error' });
    fixture.detectChanges();
    expect(q(element, 'fi-oc-map-error')!.textContent?.trim().length).toBeGreaterThan(0);
    expect(refreshes).toBe(1);
  });

  it('FI-OC-MAP-UI-010 a second click while saving sends one request and the button says saving', async () => {
    const element = create();
    await edit(element, 3, '4101'); save(element);
    expect(q(element, 'fi-oc-map-save')!.textContent).toContain('Saving');
    fixture.componentInstance.save(); fixture.detectChanges();
    http.expectOne(URL).flush({ changed: true, row: configured });
  });

  it('FI-OC-MAP-UI-011 empty, loading and failed map reads have distinct text; failed offers a reload', async () => {
    let element = create([]);
    expect(element.textContent).toContain('No income categories');
    element = create([], true, { loading: true });
    expect(element.textContent).toContain('Loading income categories');
    expect(element.textContent).not.toContain('No income categories');
    element = create([], true, { failed: true, failedTraceId: 'trace-map-read' });
    expect(element.textContent).toContain('could not be loaded');
    expect(q(element, 'fi-oc-map-failed')!.textContent).toContain('trace-map-read');
    expect(element.textContent).not.toContain('No income categories');
    q(element, 'fi-oc-map-reload')!.click();
    expect(refreshes).toBe(1);
  });

  it('FI-OC-MAP-UI-012 cancel closes the form without a request and close emits dismissed', async () => {
    const element = create();
    let dismissed = 0; fixture.componentInstance.dismissed.subscribe(() => dismissed++);
    await edit(element, 3, '4101');
    q(element, 'fi-oc-map-cancel')!.click(); fixture.detectChanges();
    expect(q(element, 'fi-oc-map-code')).toBeNull();
    q(element, 'fi-oc-map-close')!.click();
    expect(dismissed).toBe(1);
    http.expectNone(URL);
  });
});
