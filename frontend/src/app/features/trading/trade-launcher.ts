import { inject, Injectable } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { Observable } from 'rxjs';
import { TradeResultDto } from '../../core/api/api-types';
import { EtfPickerData, EtfPickerDialog } from './etf-picker-dialog';
import { TradeDialog, TradeDialogData } from './trade-dialog';

export type BrowseData = Omit<EtfPickerData, 'buy'> & Pick<TradeDialogData, 'execute'>;

/** Opens the trading dialogs; both emit the result after a successful trade, or undefined when cancelled. */
@Injectable({ providedIn: 'root' })
export class TradeLauncher {
  private readonly dialog = inject(MatDialog);

  /** The order form for one ETF. */
  open(data: TradeDialogData): Observable<TradeResultDto | undefined> {
    return this.dialog
      .open<TradeDialog, TradeDialogData, TradeResultDto>(TradeDialog, {
        data,
        autoFocus: 'first-tabbable',
        restoreFocus: true,
        maxWidth: '95vw',
      })
      .afterClosed();
  }

  /** The ETF browser, which leads to the order form. */
  browse({ execute, ...data }: BrowseData): Observable<TradeResultDto | undefined> {
    return this.dialog
      .open<EtfPickerDialog, EtfPickerData, TradeResultDto>(EtfPickerDialog, {
        data: { ...data, buy: (etf) => this.open({ side: 'Buy', etf, portfolio: data.portfolio, execute }) },
        autoFocus: 'first-tabbable',
        restoreFocus: true,
        width: '1120px',
        maxWidth: '96vw',
        height: '92vh',
        maxHeight: '860px',
      })
      .afterClosed();
  }
}
