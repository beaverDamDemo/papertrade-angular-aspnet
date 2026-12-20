import { ChangeDetectionStrategy, Component } from '@angular/core';

/** Placeholder until the feature is built (see AGENT_SPEC.md milestones). */
@Component({
  selector: 'app-strategies-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1>Strategy simulator</h1>
    <p>Backtests arrive in M7.</p>
  `,
})
export class StrategiesPage {}
