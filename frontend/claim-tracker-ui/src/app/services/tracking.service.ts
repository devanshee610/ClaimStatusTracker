import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../environments/environment';
import { CustomerTracking } from '../models/claim.models';

// The customer page's only HTTP call: GET /api/track/{claimNumber}.
// Kept separate from ClaimService because it is a different endpoint with a different,
// smaller response, and it never needs the adjuster header.
@Injectable({ providedIn: 'root' })
export class TrackingService {
  private readonly http = inject(HttpClient);

  getTracking(claimNumber: string): Observable<CustomerTracking> {
    return this.http.get<CustomerTracking>(
      `${environment.apiBaseUrl}/track/${encodeURIComponent(claimNumber)}`,
    );
  }
}
