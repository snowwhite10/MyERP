import { HttpErrorResponse, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { OtherCollectionService } from './other-collection.service';

describe('FI-OC-UI list read contract', () => {
  let service: OtherCollectionService;
  let http: HttpTestingController;
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(OtherCollectionService);
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());

  it('FI-OC-UI-001 sends company-scoped page filters and keeps a 19,4 amount as exact text', () => {
    let amount = '';
    service.list({ page: 2, pageSize: 20, keyword: ' OC ', status: 'Draft', from: '2026-11-01',
      to: '2026-11-30', sort: '-businessDate' }).subscribe(result => amount = result.items[0].amount);
    const req = http.expectOne(r => r.url === '/api/v1/ar/other-collections');
    expect(req.request.params.get('page')).toBe('2');
    expect(req.request.params.get('keyword')).toBe('OC');
    expect(req.request.params.get('status')).toBe('Draft');
    expect(req.request.params.get('from')).toBe('2026-11-01');
    expect(req.request.params.get('to')).toBe('2026-11-30');
    expect(req.request.params.get('sort')).toBe('-businessDate');
    req.flush('{"items":[{"id":1,"amount":999999999999999.9999}],"totalCount":1,"page":2,"pageSize":20}');
    expect(amount).toBe('999999999999999.9999');
  });

  it('FI-OC-UI-002 reads category mappings independently of collection list permission', () => {
    let configured: boolean | undefined;
    service.maps().subscribe(result => configured = result.items[0].configured);
    http.expectOne('/api/v1/gl/other-collection-account-map').flush({ items: [{ incomeCategoryId: 7, configured: false,
      incomeAccount: null }] });
    expect(configured).toBe(false);
  });

  it('FI-OC-UI-008 writes keep decimal text, bind the held version and read detail without rounding', () => {
    const draft = { payerDescription: 'Insurer', incomeCategoryId: 3, bankAccountId: 9, bankReference: 'DP-1',
      businessDate: '2026-12-10', amount: '999999999999999.9999', remark: null };
    service.create(draft).subscribe();
    const created = http.expectOne(r => r.method === 'POST' && r.url === '/api/v1/ar/other-collections');
    expect(created.request.body.amount).toBe('999999999999999.9999');
    created.flush({ id: 7 });
    service.update(7, 2, draft).subscribe();
    const put = http.expectOne(r => r.method === 'PUT' && r.url === '/api/v1/ar/other-collections/7');
    expect(put.request.body).toMatchObject({ version: 2, amount: '999999999999999.9999' });
    put.flush({ id: 7 });
    service.submit(7, 2).subscribe();
    const submit = http.expectOne('/api/v1/ar/other-collections/7/submit');
    expect(submit.request.body).toEqual({ version: 2 }); submit.flush({ id: 7, status: 'Pending' });
    service.withdraw(7, 3).subscribe();
    const withdraw = http.expectOne('/api/v1/ar/other-collections/7/withdraw');
    expect(withdraw.request.body).toEqual({ version: 3 }); withdraw.flush({ id: 7, status: 'Draft' });
    service.remove(7, 4).subscribe();
    const removed = http.expectOne(r => r.method === 'DELETE' && r.url === '/api/v1/ar/other-collections/7');
    expect(removed.request.params.get('version')).toBe('4'); removed.flush(null);
    let amount = '';
    service.detail(7).subscribe(d => amount = d.amount);
    http.expectOne('/api/v1/ar/other-collections/7').flush('{"id":7,"amount":999999999999998.1234,"remark":null}');
    expect(amount).toBe('999999999999998.1234');
  });

  it('FI-OC-UI-009 maps other-collection error codes to collection wording', () => {
    const key = (errorCode: string) => service.errorKey(new HttpErrorResponse({ status: 422, error: { errorCode } }));
    expect(key('FI.OTHER_COLLECTION.BANK_REFERENCE_DUPLICATE')).toBe('fi.otherCollection.error.reference');
    expect(key('COMMON.CONCURRENCY.CONFLICT')).toBe('fi.otherCollection.error.version');
    expect(key('FI.OTHER_COLLECTION.NOT_FOUND')).toBe('fi.otherCollection.error.missing');
    expect(key('FI.OTHER_COLLECTION.INVALID_STATUS')).toBe('fi.otherCollection.error.status');
    expect(key('FI.OTHER_COLLECTION_POSTING.MAPPING_MISSING')).toBe('fi.otherCollection.error.mapping');
    expect(key('FI.OTHER_COLLECTION.INCOME_CATEGORY_NOT_INCOME')).toBe('fi.otherCollection.error.category');
    expect(key('FI.OTHER_COLLECTION.FUND_ACCOUNT_CURRENCY_MISMATCH')).toBe('fi.otherCollection.error.fund');
    expect(key('FI.OTHER_COLLECTION_POSTING.ACCOUNT_INVALID')).toBe('fi.otherCollection.error.account');
    expect(key('FI.OTHER_COLLECTION.BASE_CURRENCY_MISSING')).toBe('fi.otherCollection.error.currency');
    expect(key('SYS.NUMBER_RULE.NOT_CONFIGURED')).toBe('fi.otherCollection.error.numberRule');
    expect(key('FI.OTHER_COLLECTION_POSTING.LOCK_TIMEOUT')).toBe('fi.otherCollection.error.posting');
  });
});
