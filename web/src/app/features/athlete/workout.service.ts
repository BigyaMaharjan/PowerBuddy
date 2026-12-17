import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { api } from '../../core/api/endpoints';
import { PerformedSet, SessionDetail, SessionSummary } from '../../core/api/models';

export interface SetWrite {
  clientRecordId: string;
  performedExerciseId: string;
  setNumber: number;
  actualReps: number | null;
  actualWeightKg: number | null;
  actualEffort: number | null;
  effortScale: string | null;
  completed: boolean;
  notes: string | null;
  recordedAt: string | null;
}

export type SetUpdate = Omit<SetWrite, 'clientRecordId' | 'performedExerciseId' | 'setNumber'>;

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

  // The client-generated clientRecordId makes a retry update the same row instead of adding one.
  saveSet(write: SetWrite): Observable<PerformedSet> {
    return this.http.post<PerformedSet>(api.performedSets, write);
  }

  updateSet(id: string, update: SetUpdate): Observable<PerformedSet> {
    return this.http.put<PerformedSet>(api.performedSet(id), update);
  }

  complete(sessionId: string): Observable<SessionDetail> {
    return this.http.post<SessionDetail>(api.completeSession(sessionId), null);
  }
}
