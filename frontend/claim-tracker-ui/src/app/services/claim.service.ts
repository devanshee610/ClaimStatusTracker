import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../environments/environment';
import { AdjusterClaim, UpdateStatusRequest } from '../models/claim.models';

// The only place the adjuster screen talks HTTP. Components call these two methods and never
// build URLs themselves, so an API change is fixed here once.
// providedIn: 'root' means Angular creates one shared instance for the whole app.
@Injectable({ providedIn: 'root' })
export class ClaimService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiBaseUrl}/claims`;

  // GET /api/claims/{claimNumber}
  getClaim(claimNumber: string): Observable<AdjusterClaim> {
    return this.http.get<AdjusterClaim>(`${this.baseUrl}/${encodeURIComponent(claimNumber)}`);
  }

  // POST /api/claims/{claimNumber}/status
  // There is no login, so the adjuster identifies themselves with the X-Adjuster-Id header.
  // The server records it in the audit history.
  changeStatus(
    claimNumber: string,
    request: UpdateStatusRequest,
    adjusterId: string,
  ): Observable<AdjusterClaim> {
    return this.http.post<AdjusterClaim>(
      `${this.baseUrl}/${encodeURIComponent(claimNumber)}/status`,
      request,
      { headers: { 'X-Adjuster-Id': adjusterId } },
    );
  }
}
