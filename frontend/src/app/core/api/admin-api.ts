import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AdminUserDto, PriceRefreshResultDto, PriceStatusDto } from './api-types';

/** Admin-only endpoints: /users and /admin/prices. */
@Injectable({ providedIn: 'root' })
export class AdminApi {
  private readonly http = inject(HttpClient);
  private readonly base = environment.apiUrl;

  users(): Observable<AdminUserDto[]> {
    return this.http.get<AdminUserDto[]>(`${this.base}/users`);
  }

  deleteUser(id: number): Observable<void> {
    return this.http.delete<void>(`${this.base}/users/${id}`);
  }

  priceStatus(): Observable<PriceStatusDto[]> {
    return this.http.get<PriceStatusDto[]>(`${this.base}/admin/prices/status`);
  }

  /** Downloads new days and weeks from Yahoo; the API allows this once per 10 minutes. */
  refreshPrices(): Observable<PriceRefreshResultDto> {
    return this.http.post<PriceRefreshResultDto>(`${this.base}/admin/prices/refresh`, null);
  }
}
