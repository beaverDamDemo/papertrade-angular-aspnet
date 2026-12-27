import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { EtfDetailDto, EtfSummaryDto, PricePointDto } from './api-types';

/** Earlier than any stored price: asks for the full history instead of the default 5 years. */
export const ALL_PRICES_FROM = '2000-01-01';

/** Public market data: /etfs. */
@Injectable({ providedIn: 'root' })
export class MarketApi {
  private readonly http = inject(HttpClient);
  private readonly base = `${environment.apiUrl}/etfs`;

  getEtfs(): Observable<EtfSummaryDto[]> {
    return this.http.get<EtfSummaryDto[]>(this.base);
  }

  getEtf(symbol: string): Observable<EtfDetailDto> {
    return this.http.get<EtfDetailDto>(`${this.base}/${encodeURIComponent(symbol)}`);
  }

  /** Daily closes of the last year; empty when the API has none yet. */
  getDailyPrices(symbol: string): Observable<PricePointDto[]> {
    return this.http.get<PricePointDto[]>(`${this.base}/${encodeURIComponent(symbol)}/daily-prices`);
  }

  /** Weekly closes; without `from` the API returns the last 5 years. Dates are yyyy-MM-dd. */
  getPrices(symbol: string, from?: string, to?: string): Observable<PricePointDto[]> {
    let params = new HttpParams();
    if (from) params = params.set('from', from);
    if (to) params = params.set('to', to);
    return this.http.get<PricePointDto[]>(`${this.base}/${encodeURIComponent(symbol)}/prices`, { params });
  }
}
