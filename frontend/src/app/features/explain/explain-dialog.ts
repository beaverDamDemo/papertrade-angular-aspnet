import { CurrencyPipe, DatePipe, PercentPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule } from '@angular/material/dialog';
import { EtfSummaryDto, PortfolioDto, PricePointDto } from '../../core/api/api-types';
import { AiText } from '../../shared/ai-text/ai-text';
import { explainMessages, portfolioFacts } from './portfolio-facts';

export interface ExplainData {
  portfolio: PortfolioDto;
  etfs: EtfSummaryDto[];
  /** Full weekly history per held symbol. */
  prices: Record<string, PricePointDto[]>;
}

/** Key figures calculated by the app, and an explanation of them written by a language model on the user's PC. */
@Component({
  selector: 'app-explain-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, DatePipe, PercentPipe, MatButtonModule, MatDialogModule, AiText],
  templateUrl: './explain-dialog.html',
  styleUrl: './explain-dialog.scss',
})
export class ExplainDialog {
  private readonly data = inject<ExplainData>(MAT_DIALOG_DATA);

  protected readonly facts = portfolioFacts(this.data.portfolio, this.data.etfs, this.data.prices);
  protected readonly messages = explainMessages(this.data.portfolio, this.facts, this.data.prices);
}
