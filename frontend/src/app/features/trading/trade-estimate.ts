import { TradeSide } from '../../core/api/api-types';

export type TradeMode = 'shares' | 'amount';

export interface TradeEstimate {
  quantity: number;
  fee: number;
  /** Cash spent (buy) or received (sell). */
  total: number;
  cashAfter: number;
  /** Why the order would be rejected, if it would be. */
  problem: string | null;
}

const roundDown6 = (x: number) => Math.floor(x * 1e6 + 1e-9) / 1e6;
const cents = (x: number) => Math.round(x * 100) / 100;

/**
 * Display-only preview of an order, following the API's rules (AGENT_SPEC.md section 9) closely enough to
 * show the user what to expect. The API does the real calculation and has the final word.
 */
export function estimateTrade(input: {
  side: TradeSide;
  mode: TradeMode;
  value: number | null;
  price: number;
  fee: number;
  cash: number;
  held: number;
}): TradeEstimate | null {
  const { side, mode, value, price, fee, cash, held } = input;
  if (value === null || !(value > 0) || !(price > 0)) return null;

  let quantity: number;
  if (mode === 'shares') {
    quantity = roundDown6(value);
  } else if (side === 'Buy') {
    quantity = roundDown6(Math.max(0, value - fee) / price);
  } else {
    quantity = roundDown6((value + fee) / price);
    if (quantity > held && held > 0 && (quantity - held) * price <= 0.01) quantity = held;
  }

  const gross = cents(quantity * price);
  const total = side === 'Buy' ? cents(gross + fee) : cents(gross - fee);
  const cashAfter = side === 'Buy' ? cents(cash - total) : cents(cash + total);

  let problem: string | null = null;
  if (mode === 'amount' && value < fee + 1) problem = `Amount must be at least $${(fee + 1).toFixed(2)}.`;
  else if (quantity <= 0) problem = 'Too small to buy any shares.';
  else if (side === 'Buy' && total > cash) problem = 'Insufficient cash.';
  else if (side === 'Sell' && held <= 0) problem = 'You do not hold any shares of this ETF.';
  else if (side === 'Sell' && quantity > held) problem = 'Insufficient shares.';
  else if (side === 'Sell' && gross <= fee) problem = 'Sale too small to cover the fee.';

  return { quantity, fee, total, cashAfter, problem };
}
