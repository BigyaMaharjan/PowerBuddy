import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { api } from '../../core/api/endpoints';
import {
  Athlete,
  DriveStatus,
  ImportOutcome,
  ImportPreview,
  SessionSummary,
  SyncRun,
} from '../../core/api/models';

export interface NewAthlete {
  email: string;
  displayName: string;
  password: string;
}

@Injectable({ providedIn: 'root' })
export class CoachService {
  private readonly http = inject(HttpClient);

  athletes(): Observable<Athlete[]> {
    return this.http.get<Athlete[]>(api.athletes);
  }

  createAthlete(athlete: NewAthlete): Observable<Athlete> {
    return this.http.post<Athlete>(api.athletes, athlete);
  }

  // Step 1 of an import: shows what would change, activates nothing.
  previewWorkbook(file: File): Observable<ImportPreview> {
    const body = new FormData();
    body.append('file', file, file.name);
    return this.http.post<ImportPreview>(api.importPreview, body);
  }

  // Step 2: activates exactly the workbook that was previewed, once.
  confirmImport(athleteId: string, previewToken: string): Observable<ImportOutcome> {
    const params = new HttpParams().set('athleteId', athleteId).set('previewToken', previewToken);
    return this.http.post<ImportOutcome>(api.importConfirm, null, { params });
  }

  sessions(): Observable<SessionSummary[]> {
    return this.http.get<SessionSummary[]>(api.coachSessions);
  }

  driveStatus(athleteId: string): Observable<DriveStatus> {
    return this.http.get<DriveStatus>(api.driveStatus, { params: { athleteId } });
  }

  driveSyncRuns(athleteId: string): Observable<SyncRun[]> {
    return this.http.get<SyncRun[]>(api.driveSyncRuns, { params: { athleteId } });
  }

  // The workbook is named by its Google file id; the API checks the file is readable with the coach's connection.
  selectDriveFile(athleteId: string, googleFileId: string): Observable<unknown> {
    return this.http.post(api.driveFile, { athleteId, googleFileId });
  }

  syncDrive(athleteId: string): Observable<ImportOutcome> {
    return this.http.post<ImportOutcome>(api.driveSync, null, { params: { athleteId } });
  }
}
