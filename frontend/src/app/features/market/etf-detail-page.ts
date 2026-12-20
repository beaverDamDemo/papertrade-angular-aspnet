import { ChangeDetectionStrategy, Component } from '@angular/core';

/** Placeholder until the feature is built (see AGENT_SPEC.md milestones). */
@Component({
  selector: 'app-etf-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1>ETF details</h1>
    <p>Price chart and trading arrive in M5.</p>
  `,
})
export class EtfDetailPage {}
