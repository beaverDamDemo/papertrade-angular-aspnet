import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { DividendDto, PortfolioDto, TradePage, TradeRequestDto, TradeResultDto, ValuePointDto } from './api-types';

/** The signed-in user's live portfolio: /portfolio. */
@Injectable({ providedIn: 'root' })
export class PortfolioApi {
  private readonly http = inject(HttpClient);
  private readonly base = `${environment.apiUrl}/portfolio`;

  get(): Observable<PortfolioDto> {
    return this.http.get<PortfolioDto>(this.base);
  }

  trade(request: TradeRequestDto): Observable<TradeResultDto> {
    return this.http.post<TradeResultDto>(`${this.base}/trades`, request);
  }

  trades(page = 1, pageSize = 20, symbol?: string): Observable<TradePage> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);
    if (symbol) params = params.set('symbol', symbol);
    return this.http.get<TradePage>(`${this.base}/trades`, { params });
  }

  history(): Observable<ValuePointDto[]> {
    return this.http.get<ValuePointDto[]>(`${this.base}/history`);
  }

  /** Dividends received, newest first. */
  dividends(): Observable<DividendDto[]> {
    return this.http.get<DividendDto[]>(`${this.base}/dividends`);
  }

  reset(): Observable<PortfolioDto> {
    return this.http.post<PortfolioDto>(`${this.base}/reset`, null);
  }
}
