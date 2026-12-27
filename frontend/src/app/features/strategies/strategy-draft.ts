import { Injectable } from '@angular/core';
import { ScenarioValues } from './strategy-form';

export interface Draft {
  /** yyyy-MM-dd */
  startDate: string;
  endDate: string;
  scenarios: ScenarioValues[];
}

/** Hands scenarios from another page to the strategy simulator, which runs them once when it opens. */
@Injectable({ providedIn: 'root' })
export class StrategyDraft {
  private draft: Draft | null = null;

  set(draft: Draft): void {
    this.draft = draft;
  }

  take(): Draft | null {
    const draft = this.draft;
    this.draft = null;
    return draft;
  }
}
