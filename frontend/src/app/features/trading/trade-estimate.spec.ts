import { estimateTrade } from './trade-estimate';

const base = { price: 100, fee: 1, cash: 1000, held: 5 };

describe('estimateTrade', () => {
  it('buys by shares: cost plus fee', () => {
    expect(estimateTrade({ ...base, side: 'Buy', mode: 'shares', value: 2 })).toEqual({
      quantity: 2,
      fee: 1,
      total: 201,
      cashAfter: 799,
      problem: null,
    });
  });

  it('buys by amount: fee comes out of the amount, shares rounded down to 6 decimals', () => {
    const e = estimateTrade({ ...base, price: 7, side: 'Buy', mode: 'amount', value: 1000 })!;
    expect(e.quantity).toBe(142.714285);
    expect(e.total).toBe(1000);
  });

  it('sells by amount, capping a one-cent overshoot at the holding', () => {
    const e = estimateTrade({ ...base, price: 120, held: 3.333333, side: 'Sell', mode: 'amount', value: 399.01 })!;
    expect(e.quantity).toBe(3.333333);
    expect(e.problem).toBeNull();
  });

  it('flags the same problems the API rejects', () => {
    expect(estimateTrade({ ...base, side: 'Buy', mode: 'shares', value: 20 })!.problem).toBe('Insufficient cash.');
    expect(estimateTrade({ ...base, side: 'Sell', mode: 'shares', value: 6 })!.problem).toBe('Insufficient shares.');
    expect(estimateTrade({ ...base, held: 0, side: 'Sell', mode: 'shares', value: 1 })!.problem).toBe(
      'You do not hold any shares of this ETF.',
    );
    expect(estimateTrade({ ...base, price: 0.5, side: 'Sell', mode: 'shares', value: 1 })!.problem).toBe(
      'Sale too small to cover the fee.',
    );
    expect(estimateTrade({ ...base, side: 'Buy', mode: 'amount', value: 1.5 })!.problem).toBe(
      'Amount must be at least $2.00.',
    );
  });

  it('returns nothing until a positive value is entered', () => {
    expect(estimateTrade({ ...base, side: 'Buy', mode: 'shares', value: null })).toBeNull();
    expect(estimateTrade({ ...base, side: 'Buy', mode: 'shares', value: 0 })).toBeNull();
  });
});
