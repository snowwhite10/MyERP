import { describe, expect, it } from 'vitest';
import { otherCollectionIssues } from './other-collection-draft';

const draft = { payerDescription: 'Insurer', incomeCategoryId: 3, bankAccountId: 9,
  bankReference: 'DP-1', businessDate: '2026-12-10', amount: '12.3400', remark: '' };

describe('FI-OC-UI-010 draft validation', () => {
  it('accepts exact 19,4 amount, a real leap day and 200/50/500 character limits', () => {
    expect(otherCollectionIssues({ ...draft, amount: '999999999999999.9999', businessDate: '2028-02-29',
      payerDescription: 'p'.repeat(200), bankReference: 'r'.repeat(50), remark: 'm'.repeat(500) })).toEqual({});
  });
  it('names every invalid field without parsing the amount as a JavaScript number', () => {
    expect(Object.keys(otherCollectionIssues({ ...draft, payerDescription: ' ', incomeCategoryId: 0, bankAccountId: 0,
      bankReference: '', businessDate: '2026-02-29', amount: '1.12345', remark: 'x'.repeat(501) })).sort())
      .toEqual(['amount', 'bankAccountId', 'bankReference', 'businessDate', 'incomeCategoryId', 'payerDescription', 'remark']);
  });
  it('rejects zero, negative, separators, extra integer digit, control characters and overlength text', () => {
    for (const amount of ['0', '0.0000', '-1', '1,000', '1000000000000000', '1.12345', '1e3', '']) {
      expect(otherCollectionIssues({ ...draft, amount }).amount).toBeTruthy();
    }
    expect(otherCollectionIssues({ ...draft, payerDescription: 'x'.repeat(201), bankReference: 'a\tb' }))
      .toMatchObject({ payerDescription: expect.any(String), bankReference: expect.any(String) });
  });
});
