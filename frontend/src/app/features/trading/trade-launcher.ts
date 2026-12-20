import { inject, Injectable } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { Observable } from 'rxjs';
import { TradeResultDto } from '../../core/api/api-types';
import { TradeDialog, TradeDialogData } from './trade-dialog';

/** Opens the trade dialog; emits the result after a successful trade, or undefined when cancelled. */
@Injectable({ providedIn: 'root' })
export class TradeLauncher {
  private readonly dialog = inject(MatDialog);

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
}
