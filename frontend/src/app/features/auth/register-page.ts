import { ChangeDetectionStrategy, Component } from '@angular/core';

/** Placeholder until the feature is built (see AGENT_SPEC.md milestones). */
@Component({
  selector: 'app-register-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1>Create account</h1>
    <p>The registration form arrives in M4.2.</p>
  `,
})
export class RegisterPage {}
