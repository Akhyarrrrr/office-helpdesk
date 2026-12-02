import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { InsightsSummary } from './api.models';

@Injectable({ providedIn: 'root' })
export class InsightsApi {
  private readonly http = inject(HttpClient);

  summary() {
    return this.http.get<InsightsSummary>('/api/insights');
  }
}
