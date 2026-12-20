import { provideCharts, withDefaultRegisterables } from 'ng2-charts';

/**
 * Chart.js registration, provided by the chart wrapper components rather than app.config so Chart.js loads
 * with the pages that draw charts instead of in the initial bundle.
 */
export const chartProviders = provideCharts(withDefaultRegisterables());

let supported: boolean | undefined;

/** False where canvas has no 2D context (jsdom in unit tests); charts then show a text fallback. */
export function canvasSupported(): boolean {
  if (supported === undefined) {
    supported = typeof document !== 'undefined' && !!document.createElement('canvas').getContext('2d');
  }
  return supported;
}

/** Series colours, readable on the light Material surface. */
export const CHART_COLORS = ['#1565c0', '#2e7d32', '#ef6c00', '#6a1b9a', '#00838f', '#ad1457', '#5d4037', '#455a64'];

const usd = new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD', maximumFractionDigits: 0 });
const usdCents = new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' });

export const formatUsd = (value: number, cents = false) => (cents ? usdCents : usd).format(value);
