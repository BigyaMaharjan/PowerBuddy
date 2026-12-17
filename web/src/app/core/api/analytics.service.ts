import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { api } from './endpoints';
import { ExerciseTrend, WeeklyVolume } from './models';

// Athletes read their own numbers. A coach passes the athlete's id.
@Injectable({ providedIn: 'root' })
export class AnalyticsService {
  private readonly http = inject(HttpClient);

  weeklyVolume(athleteId?: string): Observable<WeeklyVolume[]> {
    return this.http.get<WeeklyVolume[]>(api.analyticsWeeklyVolume, {
      params: paramsFor(athleteId),
    });
  }

  trends(athleteId?: string): Observable<ExerciseTrend[]> {
    return this.http.get<ExerciseTrend[]>(api.analyticsTrends, { params: paramsFor(athleteId) });
  }
}

function paramsFor(athleteId?: string): Record<string, string> {
  return athleteId ? { athleteId } : {};
}
