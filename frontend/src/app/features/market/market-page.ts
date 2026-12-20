import { ChangeDetectionStrategy, Component } from '@angular/core';

/** Placeholder until the feature is built (see AGENT_SPEC.md milestones). */
@Component({
  selector: 'app-market-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1>Market</h1>
    <p>The ETF list arrives in M5.</p>
  `,
})
export class MarketPage {}
