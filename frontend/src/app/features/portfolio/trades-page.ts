import { ChangeDetectionStrategy, Component } from '@angular/core';

/** Placeholder until the feature is built (see AGENT_SPEC.md milestones). */
@Component({
  selector: 'app-trades-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1>Trade history</h1>
    <p>The trades table arrives in M5.</p>
  `,
})
export class TradesPage {}
