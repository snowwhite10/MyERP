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
import { RequisitionForm, requisitionFieldErrors } from './requisition-form';

describe('requisition form validation', () => {
  it('reports each invalid header and line without sending a partial document', () => {
    const errors = requisitionFieldErrors({ businessDate: '2026-02-29', remark: 'x'.repeat(501), lines: [
      { itemId: null, requiredDate: '2026-02-30', quantity: '1.1234567', remark: '' },
    ] });
    expect(errors).toEqual(['businessDate', 'remark', 'lines.0.itemId',
      'lines.0.requiredDate', 'lines.0.quantity']);
  });

  it('accepts leap day, six decimal places and repeated items', () => {
    expect(requisitionFieldErrors({ businessDate: '2028-02-29', remark: '', lines: [
      { itemId: 4, requiredDate: '2028-03-01', quantity: '0.000001', remark: '' },
      { itemId: 4, requiredDate: '2028-03-02', quantity: '9999999999999.999999', remark: '' },
    ] })).toEqual([]);
  });
});

describe('PUR-REQ-UI 介面 3.9 item placeholder', () => {
  beforeEach(() => TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]),
    ...provideTestTranslations('en'), provideNzIcons(APP_ICONS), { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
    { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({}) } } },
    { provide: ErpDialogService, useValue: { select: vi.fn(() => of(null)) } },
    { provide: CompanyContextService, useValue: { current: signal({ id: 1 }) } },
    { provide: PermissionService, useValue: { has: () => true, hasAny: () => true } }] }));

  it('PUR-REQ-UI-001 an empty line item reads "Choose item…" instead of a bare dash, and the remark spans the free width', () => {
    const fixture = TestBed.createComponent(RequisitionForm);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const item = element.querySelector<HTMLButtonElement>('[data-testid="pur-form-item-0"]')!;
    expect(item.textContent?.trim()).toBe('Choose item…');
    expect(item.classList).toContain('picker');
    expect(item.classList).toContain('empty');
    expect(element.querySelector('.header-fields > div [data-testid="pur-form-remark"]')).not.toBeNull();
  });
});
