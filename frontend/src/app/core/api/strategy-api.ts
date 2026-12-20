import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { BacktestRequestDto, BacktestResultDto } from './api-types';

/** Strategy simulator: /strategies. */
@Injectable({ providedIn: 'root' })
export class StrategyApi {
  private readonly http = inject(HttpClient);
  private readonly base = `${environment.apiUrl}/strategies`;

  backtest(request: BacktestRequestDto): Observable<BacktestResultDto> {
    return this.http.post<BacktestResultDto>(`${this.base}/backtest`, request);
  }
}
