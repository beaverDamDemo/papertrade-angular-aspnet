import {
  EtfDetailDto,
  EtfSummaryDto,
  PortfolioDto,
  PricePointDto,
  SimulationDto,
  SimulationSummaryDto,
  TradeDto,
  ValuePointDto,
} from '../core/api/api-types';

/** Small, clearly fake data for component tests (symbols TEST1/TEST2). */
export const etfSummaries: EtfSummaryDto[] = [
  { symbol: 'TEST1', name: 'Fake Equity Fund', assetClass: 'Equity', region: 'US', latestPrice: 110, latestDate: '2020-01-06', latestWeek: '2020-01-06', change1D: 0.0123, change1W: 0.1, change1Y: -0.05 },
  { symbol: 'TEST2', name: 'Fake Bond Fund', assetClass: 'Bond', region: 'US', latestPrice: 50, latestDate: '2020-01-06', latestWeek: '2020-01-06', change1D: null, change1W: -0.02, change1Y: null },
];

export const etfDetail: EtfDetailDto = {
  ...etfSummaries[0],
  firstPriceDate: '2010-01-04',
  return1Y: -0.05,
  return3Y: 0.07,
  return5Y: 0.08,
  return10Y: 0.09,
};

export const prices: PricePointDto[] = [
  { date: '2019-12-30', close: 100 },
  { date: '2020-01-06', close: 110 },
];

export const portfolio: PortfolioDto = {
  id: 1,
  kind: 'Live',
  name: 'My portfolio',
  cash: 8999,
  startingCash: 10000,
  holdingsValue: 1100,
  totalValue: 10099,
  totalReturn: 0.0099,
  unrealizedPnl: 99,
  realizedPnl: 0,
  dividends: 0,
  valuationDate: '2020-01-06',
  tradeFee: 1,
  holdings: [
    { symbol: 'TEST1', name: 'Fake Equity Fund', quantity: 10, averageCost: 100.1, price: 110, marketValue: 1100, unrealizedPnl: 99, unrealizedPnlPercent: 0.0989, weight: 0.1089 },
  ],
};

export const emptyPortfolio: PortfolioDto = {
  ...portfolio,
  cash: 10000,
  holdingsValue: 0,
  totalValue: 10000,
  totalReturn: 0,
  unrealizedPnl: 0,
  holdings: [],
};

export const trades: TradeDto[] = [
  { id: 1, symbol: 'TEST1', name: 'Fake Equity Fund', side: 'Buy', quantity: 10, price: 100, fee: 1, total: 1001, realizedPnl: null, priceDate: '2019-12-30', executedAt: '2020-01-02T10:00:00Z' },
];

export const history: ValuePointDto[] = [
  { date: '2019-12-30', value: 9999, cash: 8999, invested: 1001 },
  { date: '2020-01-06', value: 10099, cash: 8999, invested: 1001 },
];

export const simulation: SimulationDto = {
  id: 7,
  name: 'Fake crisis',
  startDate: '2019-12-30',
  currentDate: '2020-01-06',
  latestAvailableDate: '2020-12-28',
  isFinished: false,
  portfolio: { ...portfolio, id: 7, kind: 'TimeMachine', name: 'Fake crisis' },
};

export const simulationSummaries: SimulationSummaryDto[] = [
  { id: 7, name: 'Fake crisis', startDate: '2019-12-30', currentDate: '2020-01-06', totalValue: 10099, totalReturn: 0.0099, isFinished: false },
  { id: 8, name: 'Fake boom', startDate: '2010-01-04', currentDate: '2020-12-28', totalValue: 9000, totalReturn: -0.1, isFinished: true },
];
