import { HttpErrorResponse, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { purchasePaymentIssues } from './purchase-payment-draft';
import { PurchasePaymentService } from './purchase-payment.service';

const API = '/api/v1/ap/purchase-payments';
const draft = (over: object = {}) => ({ supplierId: 3, bankAccountId: 9, bankReference: 'WD-1', businessDate: '2026-12-10',
  amount: '12.3400', remark: null, ...over });

describe('FI-PP-UI purchase payment service contract', () => {
  let service: PurchasePaymentService;
  let http: HttpTestingController;
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(PurchasePaymentService);
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());

  it('FI-PP-UI-001 sends trimmed filters with unappliedOnly and keeps 19,4 amount and unapplied as exact text', () => {
    let row: { amount: string; unappliedAmount: string | null } | undefined;
    service.list({ page: 2, pageSize: 20, keyword: ' PP ', status: 'Posted', from: '2026-12-01', to: '2026-12-31',
      sort: '-businessDate', unappliedOnly: true }).subscribe(result => row = result.items[0]);
    const req = http.expectOne(r => r.url === API);
    expect(req.request.params.get('keyword')).toBe('PP');
    expect(req.request.params.get('status')).toBe('Posted');
    expect(req.request.params.get('unappliedOnly')).toBe('true');
    expect(req.request.params.get('sort')).toBe('-businessDate');
    req.flush('{"items":[{"id":1,"amount":999999999999999.9999,"unappliedAmount":0.0001}],"totalCount":1,"page":2,"pageSize":20}');
    expect(row?.amount).toBe('999999999999999.9999');
    expect(row?.unappliedAmount).toBe('0.0001');
    service.list({ page: 1, pageSize: 20, unappliedOnly: false }).subscribe();
    const plain = http.expectOne(r => r.url === API);
    expect(plain.request.params.has('unappliedOnly')).toBe(false);
    expect(plain.request.params.has('keyword')).toBe(false);
    plain.flush({ items: [], totalCount: 0, page: 1, pageSize: 20 });
  });

  it('FI-PP-UI-002 creates, replaces, submits, withdraws and deletes with the held version and decimal text', () => {
    service.create(draft()).subscribe();
    const create = http.expectOne(API);
    expect(create.request.method).toBe('POST');
    expect((create.request.body as { amount: string }).amount).toBe('12.3400');
    create.flush({ id: 7 });
    service.detail(7).subscribe(result => expect(result.amount).toBe('999999999999999.9999'));
    http.expectOne(`${API}/7`).flush('{"id":7,"amount":999999999999999.9999}');
    service.update(7, 2, draft()).subscribe();
    const update = http.expectOne(`${API}/7`);
    expect(update.request.method).toBe('PUT');
    expect(update.request.body).toEqual({ ...draft(), version: 2 });
    update.flush({ id: 7 });
    service.submit(7, 3).subscribe();
    const submit = http.expectOne(`${API}/7/submit`);
    expect(submit.request.body).toEqual({ version: 3 }); submit.flush({ status: 'Pending' });
    service.withdraw(7, 4).subscribe();
    expect(http.expectOne(`${API}/7/withdraw`).request.body).toEqual({ version: 4 });
    service.remove(7, 5).subscribe();
    const remove = http.expectOne(r => r.url === `${API}/7` && r.method === 'DELETE');
    expect(remove.request.params.get('version')).toBe('5'); remove.flush(null);
  });

  it('FI-PP-UI-003 maps draft, MD, posting and GL codes to named messages; unknown codes use the shared fallback', () => {
    const key = (errorCode: string, status = 422) => service.errorKey(new HttpErrorResponse({ status, error: { errorCode } }));
    expect(key('FI.PURCHASE_PAYMENT.BANK_REFERENCE_DUPLICATE', 409)).toBe('fi.purchasePayment.error.reference');
    expect(key('FI.PURCHASE_PAYMENT_POSTING.BANK_REFERENCE_DUPLICATE')).toBe('fi.purchasePayment.error.reference');
    expect(key('COMMON.CONCURRENCY.CONFLICT', 409)).toBe('fi.purchasePayment.error.version');
    expect(key('FI.PURCHASE_PAYMENT.NOT_FOUND', 404)).toBe('fi.purchasePayment.error.missing');
    expect(key('FI.PURCHASE_PAYMENT.INVALID_STATUS')).toBe('fi.purchasePayment.error.status');
    expect(key('MD.SUPPLIER.NOT_APPROVED')).toBe('fi.purchasePayment.error.supplier');
    expect(key('FI.PURCHASE_PAYMENT.FUND_ACCOUNT_CURRENCY_MISMATCH')).toBe('fi.purchasePayment.error.fund');
    expect(key('FI.PURCHASE_PAYMENT.BASE_CURRENCY_MISSING')).toBe('fi.purchasePayment.error.currency');
    expect(key('SYS.NUMBER_RULE.NOT_CONFIGURED')).toBe('fi.purchasePayment.error.numberRule');
    expect(key('FI.PURCHASE_PAYMENT_POSTING.MAPPING_MISSING')).toBe('fi.purchasePayment.error.mapping');
    expect(key('FI.PURCHASE_PAYMENT_POSTING.ACCOUNT_INVALID')).toBe('fi.purchasePayment.error.account');
    expect(key('FI.PURCHASE_PAYMENT_POSTING.LOCK_TIMEOUT')).toBe('fi.purchasePayment.error.posting');
    expect(key('FI.GL_POSTING.PERIOD_CLOSED')).toBe('errors.FI.GL_POSTING.PERIOD_CLOSED');
    expect(key('UNKNOWN', 500)).not.toContain('fi.purchasePayment');
  });

  it('FI-PP-UI-004 preflight mirrors server bounds for supplier, fund, reference, date, amount and remark', () => {
    expect(purchasePaymentIssues(draft())).toEqual({});
    expect(purchasePaymentIssues(draft({ amount: '999999999999999.9999', bankReference: 'R'.repeat(50), remark: 'x'.repeat(500) }))).toEqual({});
    expect(purchasePaymentIssues(draft({ supplierId: 0, bankAccountId: 0 }))).toEqual({ supplierId: 'supplierRequired', bankAccountId: 'fundRequired' });
    for (const amount of ['', '0', '0.0000', '-1', '1.23456', '1000000000000000', '1e3', ' '])
      expect(purchasePaymentIssues(draft({ amount })).amount).toBe('amountInvalid');
    expect(purchasePaymentIssues(draft({ amount: '0.0001' })).amount).toBeUndefined();
    expect(purchasePaymentIssues(draft({ bankReference: 'R'.repeat(51) })).bankReference).toBe('referenceInvalid');
    expect(purchasePaymentIssues(draft({ bankReference: '  ' })).bankReference).toBe('referenceInvalid');
    expect(purchasePaymentIssues(draft({ bankReference: 'A\tB' })).bankReference).toBe('referenceInvalid');
    expect(purchasePaymentIssues(draft({ businessDate: '2026-02-30' })).businessDate).toBe('dateInvalid');
    expect(purchasePaymentIssues(draft({ businessDate: '2028-02-29' })).businessDate).toBeUndefined();
    expect(purchasePaymentIssues(draft({ remark: 'x'.repeat(501) })).remark).toBe('remarkInvalid');
  });
});
