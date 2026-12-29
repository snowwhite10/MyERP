import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import { of } from 'rxjs';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { PermissionService } from '../../core/auth/permission.service';
import { APP_ICONS } from '../../core/icons';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';
import { CashBookPage } from './cash-book.page';

const API = '/api/v1/bi/reports/cash-book';
const account = { id: 7, code: 'BANK01', name: 'Operating Account', fundType: 'Bank', isActive: true };
const line = (id: number, module: string, type: string, source: number, documentNo: string | null) =>
  `{"journalLineId":${id},"journalId":${60 + id},"businessDate":"2026-11-0${id}","postedAt":"2026-12-24T01:25:48",`
  + `"sourceModule":"${module}","sourceType":"${type}","sourceId":${source},"accountCode":"1102","debit":10,"credit":0,`
  + `"runningBalance":${10 * id},"documentNo":${documentNo === null ? 'null' : `"${documentNo}"`}}`;
const page = (lines: string[]) =>
  `{"companyId":1,"fundAccountId":7,"fundAccountCode":"BANK01","fundAccountName":"Operating Account","fundAccountActive":true,`
  + `"baseCurrency":"MYR","from":"2026-11-01","through":"2026-12-31","openingEffectiveDate":"2026-11-01","opening":0,`
  + `"debits":40,"credits":0,"closing":40,"pageNumber":1,"pageSize":50,"totalRows":${lines.length},"lines":[${lines.join(',')}],`
  + `"nextToken":null,"expiresAt":"2026-12-28T09:30:14+08:00"}`;

describe('BI-CB-UI cash & bank report page', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS),
      { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: ErpDialogService, useValue: { select: () => of([account]) } },
      { provide: PermissionService, useValue: { has: () => true, hasAny: () => true } }] });
  });
  afterEach(() => TestBed.inject(HttpTestingController).verify());

  it('BI-CB-UI-020 the source column shows the document number with its type, or the translated type without one', () => {
    const fixture = TestBed.createComponent(CashBookPage);
    fixture.detectChanges();
    const view = fixture.componentInstance;
    view.pickAccount(); view.from = '2026-11-01'; view.through = '2026-12-31'; view.load();
    TestBed.inject(HttpTestingController).expectOne(r => r.url === API).flush(page([
      line(1, 'FI', 'CashOpening', 1, null), line(2, 'FI', 'OtherPayment', 1, 'OP2026110001'),
      line(3, 'FI', 'SalesCollection', 6, 'CR2026120006'), line(4, 'GL', 'Manual', 9, null)]));
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const source = (id: number) => element.querySelector(`[data-testid="bi-cb-source-${id}"]`);
    expect(source(1)?.textContent?.trim()).toBe('Fund account opening');
    expect(source(2)?.querySelector('[translate="no"]')?.textContent).toBe('OP2026110001');
    expect(source(2)?.querySelector('.source-type')?.textContent).toBe('Other payment');
    expect(source(3)?.textContent).toContain('CR2026120006');
    expect(source(3)?.textContent).toContain('Sales collection');
    expect(source(4)?.textContent?.trim()).toBe('GL Manual #9');
    expect(element.textContent).not.toContain('FI OtherPayment #1');
  });
});
