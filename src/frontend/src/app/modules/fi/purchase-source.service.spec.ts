import { HttpErrorResponse, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { PurchaseSourceService } from './purchase-source.service';

describe('FI-PSRC-UI purchase source trace API', () => {
  let api: PurchaseSourceService;
  let http: HttpTestingController;
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    api = TestBed.inject(PurchaseSourceService);
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());

  it('FI-PSRC-UI-001/002 sends every supported filter and keeps exact decimal text, including a null open amount', () => {
    let gross = ''; let open: string | null = 'x';
    api.list({ page: 2, pageSize: 10, supplierId: 37, sourceId: 81, from: '2026-01-01', to: '2026-12-31',
      openOnly: true, sort: '-id' }).subscribe(r => { gross = r.items[0].grossAmount; open = r.items[0].openBaseAmount; });
    const request = http.expectOne(r => r.url === '/api/v1/ap/purchase-sources');
    expect(request.request.params.keys().sort()).toEqual(['from', 'openOnly', 'page', 'pageSize', 'sort', 'sourceId', 'supplierId', 'to']);
    expect(request.request.params.get('openOnly')).toBe('true');
    request.flush('{"items":[{"id":9,"grossAmount":999999999999999.9999,"openBaseAmount":null}],"totalCount":1,"page":2,"pageSize":10}');
    expect(gross).toBe('999999999999999.9999');
    expect(open).toBeNull();
  });

  it('FI-PSRC-UI-002 omits blank filters and the unchecked open-only flag', () => {
    api.list({ page: 1, pageSize: 20, from: '', to: '', openOnly: false }).subscribe();
    const request = http.expectOne(r => r.url === '/api/v1/ap/purchase-sources');
    expect(request.request.params.keys().sort()).toEqual(['page', 'pageSize']);
    request.flush('{"items":[],"totalCount":0,"page":1,"pageSize":20}');
  });

  it('FI-PSRC-UI-003 resolves the permanent PUR invoice key and keeps payable decimals', () => {
    let open = '';
    api.byInvoice(28).subscribe(detail => open = detail.payable.openAmount);
    http.expectOne('/api/v1/ap/purchase-sources/by-key/PurchaseInvoice/28')
      .flush('{"source":{"id":8},"payable":{"id":4,"openAmount":8.4000,"originalAmount":8.4000}}');
    expect(open).toBe('8.4000');
  });

  it('FI-PSRC-UI-007 maps missing, inconsistent, validation, permission, timeout and network errors', () => {
    const err = (status: number, code?: string) => new HttpErrorResponse({ status, error: code ? { errorCode: code } : null });
    expect(api.errorKey(err(404, 'FI.PURCHASE_SOURCE.NOT_FOUND'))).toBe('fi.purchaseSource.notFound');
    expect(api.errorKey(err(500, 'FI.PURCHASE_SOURCE.INCONSISTENT_STATE'))).toBe('errors.FI.PURCHASE_SOURCE.INCONSISTENT_STATE');
    expect(api.errorKey(err(500))).toBe('errors.http.unknown');
    expect(api.errorKey(err(400))).toBe('errors.COMMON.REQUEST.VALIDATION_FAILED');
    expect(api.errorKey(err(403))).toBe('errors.COMMON.PERMISSION.DENIED');
    expect(api.errorKey(err(0))).toBe('errors.http.network');
    expect(api.errorKey({ name: 'TimeoutError' })).toBe('fi.purchaseSource.timeout');
  });
});
