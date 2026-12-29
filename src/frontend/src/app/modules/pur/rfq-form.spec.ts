import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { PermissionService } from '../../core/auth/permission.service';
import { CompanyContextService } from '../../core/company/company-context.service';
import { APP_ICONS } from '../../core/icons';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';
import { RfqForm, rfqDraftFromDetail } from './rfq-form';
import { RfqDetail } from './rfq.service';

describe('RFQ editor saved draft', () => {
  it('restores saved lines, supplier IDs and six-place decimal quantity for a revision', () => {
    const saved = { id: 7, documentNo: 'RFQ-7', businessDate: '2028-02-29',
      replyDeadline: '2028-03-01', ownerId: 1, status: 'Draft', version: 2,
      remark: null, sentAt: null, createdAt: '',
      lines: [{ id: 8, lineNo: 1, itemId: 9, requisitionLineId: null,
        requiredDate: '2028-03-01', quantity: 1.000001, remark: null }],
      invitations: [{ id: 10, supplierId: 11, supplierCodeSnapshot: null,
        supplierNameSnapshot: null, sentAt: null }] } satisfies RfqDetail;
    expect(rfqDraftFromDetail(saved)).toEqual({ businessDate: '2028-02-29',
      replyDeadline: '2028-03-01', remark: '', supplierIds: [11], lines: [
        { itemId: 9, requisitionLineId: null, requiredDate: '2028-03-01', quantity: '1.000001', remark: '' }] });
  });
});

describe('PUR-RFQ-099 介面 3.12 line pickers', () => {
  beforeEach(() => TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]),
    ...provideTestTranslations('en'), provideNzIcons(APP_ICONS), { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
    { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({}) } } },
    { provide: ErpDialogService, useValue: { select: vi.fn(() => of(null)) } },
    { provide: CompanyContextService, useValue: { current: signal({ id: 1 }) } },
    { provide: PermissionService, useValue: { has: () => true, hasAny: () => true } }] }));

  it('PUR-RFQ-099 an empty line shows "Choose item…" and the requisition source prompt as wrapping pickers; Add line is not stretched', () => {
    const fixture = TestBed.createComponent(RfqForm);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const item = element.querySelector<HTMLButtonElement>('[data-testid="pur-rfq-item-0"]')!;
    const source = element.querySelector<HTMLButtonElement>('[data-testid="pur-rfq-source-0"]')!;
    expect(item.textContent?.trim()).toBe('Choose item…');
    expect([...item.classList]).toEqual(expect.arrayContaining(['picker', 'empty']));
    expect(source.textContent?.trim()).toBe('Choose approved requisition');
    expect(source.classList).toContain('picker');
    expect(element.querySelector('[data-testid="pur-rfq-add"]')!.classList).toContain('add');
  });
});
