import { describe, expect, it } from 'vitest';
import { roundDecimalText, ValuationPage } from './valuation-page';

describe('INV-VAL-007 valuation display formatting', () => {
  it('rounds decimal text half away from zero without floating point', () => {
    expect(roundDecimalText('3977.7434', 2)).toBe('3977.74');
    expect(roundDecimalText('142.062264', 4)).toBe('142.0623');
    expect(roundDecimalText('0.005', 2)).toBe('0.01');
    expect(roundDecimalText('-0.005', 2)).toBe('-0.01');
    expect(roundDecimalText('-0.004', 2)).toBe('0.00');
    expect(roundDecimalText('9.995', 2)).toBe('10.00');
    expect(roundDecimalText('2', 2)).toBe('2.00');
    expect(roundDecimalText('12345678901234.123456', 4)).toBe('12345678901234.1235');
    expect(roundDecimalText('abc', 2)).toBe('abc');
  });

  it('shows quantity trimmed, value at two places and unit cost at up to four places', () => {
    const page = Object.create(ValuationPage.prototype) as ValuationPage;
    expect(page.quantity('28.000000')).toBe('28');
    expect(page.money('3977.7434')).toBe((3977).toLocaleString() + '.74');
    expect(page.money('0')).toBe('0.00');
    expect(page.unitCost('142.062264')).toBe('142.0623');
    expect(page.unitCost('2.000000')).toBe('2');
  });
});
