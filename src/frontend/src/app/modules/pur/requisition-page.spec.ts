import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import enPur from '../../../../public/i18n/en/pur.json';
import hansPur from '../../../../public/i18n/zh-Hans/pur.json';
import hantPur from '../../../../public/i18n/zh-Hant/pur.json';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { PermissionService } from '../../core/auth/permission.service';
import { CompanyContextService } from '../../core/company/company-context.service';
import { APP_ICONS } from '../../core/icons';
import { RequisitionPage } from './requisition-page';
import { requesterLabel } from './requisition.service';

describe('RequisitionPage', () => {
  it('allows actions only in matching saved states', () => {
    expect(RequisitionPage.canSubmit('Draft')).toBe(true);
    expect(RequisitionPage.canSubmit('Rejected')).toBe(false);
    expect(RequisitionPage.canEdit('Rejected')).toBe(true);
    expect(RequisitionPage.canDelete('PendingApproval')).toBe(false);
  });

  it('rejects invalid list filters before sending them', () => {
    expect(RequisitionPage.validFilters('2026-10-21', '2026-10-20', null)).toBe(false);
    expect(RequisitionPage.validFilters('', '', 0)).toBe(false);
    expect(RequisitionPage.validFilters('2026-10-20', '2026-10-20', 7)).toBe(true);
  });

  it('labels a requester by SYS account name and falls back to #id when SYS no longer has the user', () => {
    expect(requesterLabel({ requesterId: 7, requesterName: 'alice' })).toBe('alice');
    expect(requesterLabel({ requesterId: 99, requesterName: null })).toBe('#99');
    expect(requesterLabel({ requesterId: 5 })).toBe('#5');
  });

  it('has the requester filter texts in all three languages', () => {
    for (const pur of [enPur, hantPur, hansPur]) {
      expect(pur.requisition.requester).toBeTruthy();
      expect(pur.requisition.allRequesters).toBeTruthy();
      expect(pur.requisition.requesterId).toBeTruthy();
      expect(pur.requisition.itemId).toBeTruthy();
    }
    // The detail column shows code · name, so its heading is "Item"; the CSV keeps the saved item ID under "Item ID".
    expect(enPur.requisition.item).toBe('Item');
    expect(enPur.requisition.itemId).toBe('Item ID');
    expect(enPur.requisition.requester).toBe('Requester');
  });
});

describe('PUR-REQ-UI 介面 3.8 requester names', () => {
  const API = '/api/v1/pur/requisitions';
  const row = (id: number, requesterId: number, requesterName: string | null) => ({ id, documentNo: `PR-${id}`,
    businessDate: '2026-10-20', requesterId, requesterName, status: 'Draft', lineCount: 1, version: 1, branchId: null, departmentId: null });
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS), { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: CompanyContextService, useValue: { current: signal({ id: 1 }) } },
      { provide: PermissionService, useValue: { has: () => false, hasAny: () => false } }] });
  });
  afterEach(() => TestBed.inject(HttpTestingController).verify());

  it('shows requester names in the list, filter and detail, and filters by the chosen requester', async () => {
    const fixture = TestBed.createComponent(RequisitionPage);
    TestBed.tick();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(`${API}/requester-options`).flush([{ id: 8, name: 'Adam' }, { id: 7, name: 'zoe' }, { id: 99, name: null }]);
    http.expectOne(r => r.url === API).flush({ items: [row(1, 7, 'zoe'), row(2, 99, null)], totalCount: 2, page: 1, pageSize: 20 });
    fixture.detectChanges(); await fixture.whenStable(); fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const text = (id: string) => element.querySelector(`[data-testid="${id}"]`)?.textContent?.trim();
    expect(text('pur-requisition-requester-1')).toBe('zoe');
    expect(text('pur-requisition-requester-2')).toBe('#99');
    expect(element.querySelector('th:nth-child(3)')?.textContent?.trim()).toBe('Requester');
    const select = element.querySelector<HTMLSelectElement>('[data-testid="pur-requisition-requester"]')!;
    expect([...select.options].map(x => x.textContent?.trim())).toEqual(['All requesters', 'Adam', 'zoe', '#99']);

    const page = fixture.componentInstance;
    page.requesterId = 8; page.search();
    const filtered = http.expectOne(r => r.url === API);
    expect(filtered.request.params.get('requesterId')).toBe('8');
    filtered.flush({ items: [row(3, 8, 'Adam')], totalCount: 1, page: 1, pageSize: 20 });
    fixture.detectChanges();
    page.view(row(3, 8, 'Adam') as never);
    http.expectOne(`${API}/3`).flush({ ...row(3, 8, 'Adam'), remark: null, createdAt: '2026-10-20T08:00:00', approvalHistory: [],
      lines: [{ id: 31, lineNo: 1, itemId: 11, itemCode: 'M-11', itemName: 'Bolt', requiredDate: '2026-11-01', quantity: 2, orderedQuantity: 0, remark: null },
        { id: 32, lineNo: 2, itemId: 12, itemCode: null, itemName: null, requiredDate: '2026-11-01', quantity: 1, orderedQuantity: 0, remark: null }] });
    fixture.detectChanges();
    expect(text('pur-requisition-detail-requester')).toBe('Adam');
    // Detail lines show the item code · name (a deleted item keeps #ID) under an "Item" heading, not the raw item ID.
    expect([...element.querySelectorAll('[data-testid="pur-requisition-detail"] th')].map(x => x.textContent?.trim())).toContain('Item');
    expect(text('pur-requisition-line-item-1')).toBe('M-11 · Bolt');
    expect(text('pur-requisition-line-item-2')).toBe('#12');
  });

  it('keeps the list usable when the requester options cannot load', async () => {
    const fixture = TestBed.createComponent(RequisitionPage);
    TestBed.tick();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(`${API}/requester-options`).flush({ traceId: 'x' }, { status: 500, statusText: 'x' });
    http.expectOne(r => r.url === API).flush({ items: [row(1, 7, 'zoe')], totalCount: 1, page: 1, pageSize: 20 });
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const select = element.querySelector<HTMLSelectElement>('[data-testid="pur-requisition-requester"]')!;
    expect([...select.options].map(x => x.textContent?.trim())).toEqual(['All requesters']);
    expect(element.querySelector('[data-testid="pur-requisition-error"]')).toBeNull();
    expect(element.querySelector('[data-testid="pur-requisition-requester-1"]')?.textContent?.trim()).toBe('zoe');
  });
});
