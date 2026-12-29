import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import { of } from 'rxjs';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { APP_ICONS } from '../../core/icons';
import { PermissionService } from '../../core/auth/permission.service';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';
import { ACCOUNT_API } from './account.service';
import { FUND_SETUP_KIND, FundSetupPage } from './fund-setup-page';

const account = (id: number, code: string, accountType: string) =>
  ({ id, code, name: code, parentId: null, accountType, balanceDirection: 'Debit', isActive: true, isPostable: true, version: 1 });
const bank = { id: 3, code: 'BANK01', name: 'Main bank', fundType: 'Bank', currencyId: 1, bankName: 'Bank',
  bankAccountNo: '123', ledgerAccountId: 11, isActive: true, version: 2 };
const fee = { id: 4, code: 'BANKFEE', name: 'Bank Charges', direction: 'Expense', ledgerAccountId: 12, isActive: true, version: 1 };

describe('MD-FUND-UI fund account and income/expense category page', () => {
  function open(kind: 'fund' | 'category') {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS),
      { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: FUND_SETUP_KIND, useValue: kind },
      { provide: ErpDialogService, useValue: { confirm: () => of(true) } },
      { provide: PermissionService, useValue: { has: (code: string) => code === 'MD.ACCOUNT.VIEW' || code.endsWith('.VIEW') || code.endsWith('.EDIT'),
        hasAny: () => true } }] });
    const fixture = TestBed.createComponent(FundSetupPage);
    TestBed.tick();
    const http = TestBed.inject(HttpTestingController);
    const api = kind === 'fund' ? '/api/v1/md/fund-accounts' : '/api/v1/md/income-expense-categories';
    http.expectOne(r => r.url === api).flush({ items: [kind === 'fund' ? bank : fee], totalCount: 1 });
    http.expectOne(r => r.url === ACCOUNT_API).flush([account(11, '1102', 'Asset'), account(12, '6204', 'Expense')]);
    http.match(r => r.url.startsWith('/api/v1/md/currencies')).forEach(r => r.flush({ items: [], totalCount: 0 }));
    fixture.detectChanges();
    return { page: fixture.componentInstance, http };
  }
  afterEach(() => TestBed.inject(HttpTestingController).verify());

  it('keeps the saved ledger account of a fund account when the edit dialog opens', () => {
    const { page } = open('fund');
    page.openEdit(bank as never);
    expect(page.form.controls.ledgerAccountId.value).toBe(11);
  });

  it('keeps the saved ledger account of a category when the edit dialog opens', () => {
    const { page } = open('category');
    page.openEdit(fee as never);
    expect(page.form.controls.ledgerAccountId.value).toBe(12);
  });

  it('still clears the ledger account when the user changes the fund type', () => {
    const { page } = open('fund');
    page.openEdit(bank as never);
    page.form.controls.type.setValue('Cash');
    expect(page.form.controls.ledgerAccountId.value).toBeNull();
  });
});
