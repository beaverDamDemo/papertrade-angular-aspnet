import { PricePointDto } from '../core/api/api-types';
import { HISTORY_SYMBOLS } from '../features/choose/mixes';
import { addDays } from '../shared/dates';

/** Made-up history: 60 flat weeks, a fall to `low` over one week, then back up over one week and flat again. */
function crash(low: number): PricePointDto[] {
  return Array.from({ length: 120 }, (_, i) => ({ date: addDays('2010-01-04', i * 7), close: i === 60 ? 100 * low : 100 }));
}
const LOWS: Record<string, number> = { VTI: 0.5, EFA: 0.5, VWO: 0.5, AGG: 0.9, SHY: 0.99, GLD: 0.8 };
export const crashPrices = Object.fromEntries(HISTORY_SYMBOLS.map((s) => [s, crash(LOWS[s])]));
