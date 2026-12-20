import { FormArray, FormControl, FormGroup } from '@angular/forms';
import { parseIsoDate } from '../../shared/dates';
import { PRESET_SCENARIOS, scenarioForm, ScenarioForm, splitServerErrors, StrategyForm, toRequest } from './strategy-form';

describe('strategy form', () => {
  it('requires weights to add up to 100%', () => {
    const scenario = scenarioForm({
      name: 'X',
      allocation: [
        { symbol: 'TEST1', weight: 60 },
        { symbol: 'TEST2', weight: 30 },
      ],
    });

    expect(scenario.controls.allocation.getError('weightSum')).toEqual({ total: 90 });

    scenario.controls.allocation.at(1).controls.weight.setValue(40);
    expect(scenario.controls.allocation.valid).toBe(true);
  });

  it('accepts thirds within the tolerance', () => {
    const scenario = scenarioForm({
      name: 'X',
      allocation: [
        { symbol: 'TEST1', weight: 33.33 },
        { symbol: 'TEST2', weight: 33.33 },
        { symbol: 'TEST3', weight: 33.33 },
      ],
    });

    expect(scenario.controls.allocation.valid).toBe(true);
  });

  it('flags a duplicated ETF', () => {
    const scenario = scenarioForm({
      name: 'X',
      allocation: [
        { symbol: 'TEST1', weight: 50 },
        { symbol: 'TEST1', weight: 50 },
      ],
    });

    expect(scenario.controls.allocation.getError('duplicate')).toEqual({ symbol: 'TEST1' });
  });

  it('needs an initial amount or a monthly contribution', () => {
    const scenario = scenarioForm({ name: 'X', initialAmount: 0, monthlyContribution: 0 });
    expect(scenario.hasError('noMoney')).toBe(true);

    scenario.controls.monthlyContribution.setValue(50);
    expect(scenario.hasError('noMoney')).toBe(false);
  });

  it('builds the request with ISO dates and weights as fractions', () => {
    const form: StrategyForm = new FormGroup({
      startDate: new FormControl<Date | null>(parseIsoDate('2008-01-07')),
      endDate: new FormControl<Date | null>(parseIsoDate('2018-01-01')),
      scenarios: new FormArray<ScenarioForm>(PRESET_SCENARIOS.map((s) => scenarioForm(s))),
    });

    const request = toRequest(form);

    expect(request.startDate).toBe('2008-01-07');
    expect(request.endDate).toBe('2018-01-01');
    expect(request.scenarios.map((s) => s.name)).toEqual(['Lump sum 60/40', 'Monthly 60/40']);
    expect(request.scenarios[0].allocation).toEqual([
      { symbol: 'SPY', weight: 0.6 },
      { symbol: 'AGG', weight: 0.4 },
    ]);
    expect(request.scenarios[1]).toMatchObject({ initialAmount: 0, monthlyContribution: 100, rebalance: 'Yearly' });
  });

  it('splits server errors by scenario', () => {
    const errors = splitServerErrors({
      'Scenarios[1].Allocation': ['Unknown ETF: NOPE.'],
      'scenarios[1].InitialAmount': ['Enter an initial amount or a monthly contribution.'],
      EndDate: ['End date must be after the start date.'],
    });

    expect(errors.general).toEqual(['End date must be after the start date.']);
    expect(errors.scenarios[1]).toEqual(['Unknown ETF: NOPE.', 'Enter an initial amount or a monthly contribution.']);
  });
});
