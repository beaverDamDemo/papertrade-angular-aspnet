import { ChangeDetectionStrategy, Component } from '@angular/core';

/** Placeholder until the feature is built (see AGENT_SPEC.md milestones). */
@Component({
  selector: 'app-portfolio-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1>Portfolio</h1>
    <p>Holdings, value history and allocation arrive in M5.</p>
  `,
})
export class PortfolioPage {}
