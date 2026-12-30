import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { CompanyContextService } from '../../core/company/company-context.service';
import { ErpDialogService } from '../dialogs/dialog.service';
import { DocumentPrintService, PRINT_HEADER_API, PrintHeader } from './document-print.service';
import { PrintFooterSheet, PrintHeaderSheet } from './print-sheet';

@Component({ imports: [PrintHeaderSheet, PrintFooterSheet], template: '<erp-print-header /><erp-print-footer />' })
class Host {}

const image = { contentType: 'image/png', width: 20, height: 20, content: 'AAAA' };
const header: PrintHeader = { companyName: 'Acme Ltd', address: '8 Harbour Road', postalCode: '999077', phone: '123', fax: '456',
  purchaseOrderFooter: 'PO terms', salesDeliveryFooter: 'Goods received', logo: image, stamp: null };

describe('SYS-PRINT-006 document print header', () => {
  const company = signal<{ id: number } | null>({ id: 1 });
  const alert = vi.fn(() => of(undefined));
  let print: ReturnType<typeof vi.spyOn>;
  let decode: ReturnType<typeof vi.fn>;
  const original = Object.getOwnPropertyDescriptor(HTMLImageElement.prototype, 'decode');
  const settle = async () => { for (let i = 0; i < 4; i++) { TestBed.tick(); await new Promise(resolve => setTimeout(resolve)); } };

  beforeEach(() => {
    company.set({ id: 1 }); alert.mockClear();
    print = vi.spyOn(window, 'print').mockImplementation(() => undefined);
    decode = vi.fn(() => Promise.resolve());
    Object.defineProperty(HTMLImageElement.prototype, 'decode', { configurable: true, value: decode });
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), ...provideTestTranslations('en'),
      { provide: CompanyContextService, useValue: { current: company } }, { provide: ErpDialogService, useValue: { alert } }] });
  });
  afterEach(() => {
    print.mockRestore();
    if (original) Object.defineProperty(HTMLImageElement.prototype, 'decode', original);
    else delete (HTMLImageElement.prototype as Partial<HTMLImageElement>).decode;
    TestBed.inject(HttpTestingController).verify();
  });

  function create() {
    const fixture = TestBed.createComponent(Host); TestBed.tick();
    const element = fixture.nativeElement as HTMLElement;
    return { fixture, printer: TestBed.inject(DocumentPrintService), http: TestBed.inject(HttpTestingController),
      by: (id: string) => element.querySelector<HTMLElement>(`[data-testid="${id}"]`) };
  }

  it('shows the header, logo and matching footer before printing, and clears them afterwards', async () => {
    const { fixture, printer, http, by } = create(); const done = vi.fn();
    printer.print({ document: 'salesDelivery', done });
    http.expectOne(PRINT_HEADER_API).flush(header);
    await settle(); fixture.detectChanges();
    expect(by('print-header-name')!.textContent).toBe('Acme Ltd');
    expect(by('print-header-address')!.textContent).toBe('999077 8 Harbour Road');
    expect(by('print-header-contact')!.textContent).toContain('Tel 123');
    expect(by('print-header-logo')!.getAttribute('src')).toBe('data:image/png;base64,AAAA');
    expect(by('print-header-stamp')).toBeNull();
    expect(by('print-title')!.textContent).toBe('Delivery note');
    expect(by('print-footer')!.textContent).toBe('Goods received');
    expect(print).toHaveBeenCalledTimes(1);
    expect(done).toHaveBeenCalledTimes(1);
    window.dispatchEvent(new Event('afterprint')); TestBed.tick(); fixture.detectChanges();
    expect(by('print-header')).toBeNull();
  });

  it('prints without a footer for other documents and skips a damaged image', async () => {
    decode.mockRejectedValue(new Error('damaged'));
    const { fixture, printer, http, by } = create();
    printer.print({ document: 'transfer' });
    http.expectOne(PRINT_HEADER_API).flush(header);
    await settle(); fixture.detectChanges();
    expect(by('print-header-logo')).toBeNull();
    expect(by('print-title')!.textContent).toBe('Inventory transfer');
    expect(by('print-footer')).toBeNull();
    expect(print).toHaveBeenCalledTimes(1);
  });

  it('explains a failed header and does not print', async () => {
    const { printer, http } = create(); const done = vi.fn();
    printer.print({ done });
    http.expectOne(PRINT_HEADER_API).flush({}, { status: 500, statusText: 'x' });
    await settle();
    expect(print).not.toHaveBeenCalled();
    expect(alert).toHaveBeenCalledWith('error', { titleKey: 'common.print.failedTitle', contentKey: 'common.print.failedContent' });
    expect(done).toHaveBeenCalledTimes(1);
  });

  it('never prints after the document was closed or the company changed', async () => {
    const { printer, http } = create(); const done = vi.fn();
    printer.print({ isCurrent: () => false, done });
    http.expectOne(PRINT_HEADER_API).flush(header);
    await settle();
    printer.print({ done });
    company.set({ id: 2 }); TestBed.tick();
    http.expectOne(PRINT_HEADER_API).flush(header);
    await settle();
    expect(print).not.toHaveBeenCalled();
    expect(printer.sheet()).toBeNull();
    expect(alert).not.toHaveBeenCalled();
    expect(done).toHaveBeenCalledTimes(2);
  });
});
