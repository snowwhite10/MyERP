import { currencyOptionReason, taxRateOptionReason } from './quotation-page';

describe('PUR-QUOTE-CTX-006 quotation option reasons', () => {
  it('explains an empty currency list only after the context has loaded', () => {
    expect(currencyOptionReason(false, 0)).toBeNull();
    expect(currencyOptionReason(true, 0)).toBe('pur.quotation.noCurrencies');
    expect(currencyOptionReason(true, 1)).toBeNull();
  });

  it('asks for a quote date before explaining missing input tax rates', () => {
    expect(taxRateOptionReason('', null, 0)).toBe('pur.quotation.taxNeedsDate');
    expect(taxRateOptionReason('2028-02-30', null, 0)).toBe('pur.quotation.taxNeedsDate');
    expect(taxRateOptionReason('', '', 1)).toBeNull();
  });

  it('says the quote date has no effective rate only for the completed lookup of that date', () => {
    expect(taxRateOptionReason('2028-02-29', '2028-02-29', 0)).toBe('pur.quotation.noTaxRates');
    // 請求進行中、失敗或回應屬於舊日期時不下結論，避免誤導用戶。
    expect(taxRateOptionReason('2028-02-29', null, 0)).toBeNull();
    expect(taxRateOptionReason('2028-03-01', '2028-02-29', 0)).toBeNull();
    expect(taxRateOptionReason('2028-02-29', '2028-02-29', 2)).toBeNull();
  });
});
