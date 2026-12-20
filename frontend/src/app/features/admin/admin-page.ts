import { ChangeDetectionStrategy, Component } from '@angular/core';

/** Placeholder until the feature is built (see AGENT_SPEC.md milestones). */
@Component({
  selector: 'app-admin-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1>Admin</h1>
    <p>User and price administration arrive in M8.</p>
  `,
})
export class AdminPage {}
