import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import {
  CreateSimulationDto,
  EtfSummaryDto,
  PricePointDto,
  SimulationDto,
  SimulationSummaryDto,
  TradePage,
  TradeRequestDto,
  TradeResultDto,
  ValuePointDto,
} from './api-types';

/** Time machine: /simulations. Everything the backend returns is cut off at the simulation's current date. */
@Injectable({ providedIn: 'root' })
export class SimulationApi {
  private readonly http = inject(HttpClient);
  private readonly base = `${environment.apiUrl}/simulations`;

  list(): Observable<SimulationSummaryDto[]> {
    return this.http.get<SimulationSummaryDto[]>(this.base);
  }

  create(request: CreateSimulationDto): Observable<SimulationDto> {
    return this.http.post<SimulationDto>(this.base, request);
  }

  get(id: number): Observable<SimulationDto> {
    return this.http.get<SimulationDto>(`${this.base}/${id}`);
  }

  delete(id: number): Observable<void> {
    return this.http.delete<void>(`${this.base}/${id}`);
  }

  advance(id: number, weeks: number): Observable<SimulationDto> {
    return this.http.post<SimulationDto>(`${this.base}/${id}/advance`, { weeks });
  }

  market(id: number): Observable<EtfSummaryDto[]> {
    return this.http.get<EtfSummaryDto[]>(`${this.base}/${id}/market`);
  }

  prices(id: number, symbol: string, from?: string): Observable<PricePointDto[]> {
    const params = from ? new HttpParams().set('from', from) : undefined;
    return this.http.get<PricePointDto[]>(`${this.base}/${id}/etfs/${encodeURIComponent(symbol)}/prices`, { params });
  }

  trade(id: number, request: TradeRequestDto): Observable<TradeResultDto> {
    return this.http.post<TradeResultDto>(`${this.base}/${id}/trades`, request);
  }

  trades(id: number, page = 1, pageSize = 20): Observable<TradePage> {
    const params = new HttpParams().set('page', page).set('pageSize', pageSize);
    return this.http.get<TradePage>(`${this.base}/${id}/trades`, { params });
  }

  history(id: number): Observable<ValuePointDto[]> {
    return this.http.get<ValuePointDto[]>(`${this.base}/${id}/history`);
  }
}
