import { annualizedReturn, biggestFall } from './price-stats';

const series = [
  { date: '2017-01-02', close: 100 },
  { date: '2018-01-01', close: 200 },
  { date: '2019-01-07', close: 80 },
  { date: '2019-12-30', close: 90 },
  { date: '2020-01-06', close: 172.8 },
];

describe('price stats', () => {
  it('returns the 1-year change from the last week on or before the start', () => {
    expect(annualizedReturn(series, 1)).toBeCloseTo(172.8 / 200 - 1, 10); // 2019-01-06 falls back to 2018-01-01
  });

  it('annualizes longer periods', () => {
    expect(annualizedReturn(series, 3)).toBeCloseTo(0.2, 10); // 1.728 = 1.2³
  });

  it('is null when the series is too short', () => {
    expect(annualizedReturn(series, 5)).toBeNull();
    expect(annualizedReturn([], 1)).toBeNull();
  });

  it('finds the biggest fall and its dates', () => {
    expect(biggestFall(series)).toEqual({ change: 80 / 200 - 1, from: '2018-01-01', to: '2019-01-07' });
    expect(biggestFall(series.slice(0, 2))).toBeNull();
    expect(biggestFall([])).toBeNull();
  });
});
