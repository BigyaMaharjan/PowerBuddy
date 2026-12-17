import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map, of, switchMap } from 'rxjs';
import { api } from '../../core/api/endpoints';
import { DayDetail, Program, VersionDetail } from '../../core/api/models';

@Injectable({ providedIn: 'root' })
export class ProgramService {
  private readonly http = inject(HttpClient);

  // The athlete's current program version, or null when no workbook is active yet.
  currentVersion(): Observable<VersionDetail | null> {
    return this.http.get<Program[]>(api.activePrograms).pipe(
      map((programs) => programs.find((p) => p.activeVersionId !== null)?.activeVersionId ?? null),
      switchMap((versionId) =>
        versionId ? this.http.get<VersionDetail>(api.programVersion(versionId)) : of(null),
      ),
    );
  }

  day(dayId: string): Observable<DayDetail> {
    return this.http.get<DayDetail>(api.trainingDay(dayId));
  }
}
