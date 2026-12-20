import { ChangeDetectionStrategy, Component } from '@angular/core';

/** Placeholder until the feature is built (see AGENT_SPEC.md milestones). */
@Component({
  selector: 'app-simulations-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1>Time machine</h1>
    <p>Simulations arrive in M6.</p>
  `,
})
export class SimulationsPage {}
