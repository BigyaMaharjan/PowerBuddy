import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { api } from './endpoints';
import { PerformedSet, PerformedSetWrite, SessionDetail, SessionSummary } from './models';

@Injectable({ providedIn: 'root' })
export class WorkoutService {
  private readonly http = inject(HttpClient);

  sessions(): Observable<SessionSummary[]> {
    return this.http.get<SessionSummary[]>(api.sessions);
  }

  session(id: string): Observable<SessionDetail> {
    return this.http.get<SessionDetail>(api.session(id));
  }

  // Starting the same day again returns the existing session (200), so this is safe to repeat.
  startSession(trainingDayId: string, sessionDate: string): Observable<SessionDetail> {
    return this.http.post<SessionDetail>(api.sessions, { trainingDayId, sessionDate, id: null });
  }

  // Upsert by clientRecordId: the first save creates the set, later saves (including queued retries) update it.
  saveSet(write: PerformedSetWrite): Observable<PerformedSet> {
    return this.http.post<PerformedSet>(api.performedSets, write);
  }

  complete(sessionId: string): Observable<SessionDetail> {
    return this.http.post<SessionDetail>(api.completeSession(sessionId), null);
  }
}
