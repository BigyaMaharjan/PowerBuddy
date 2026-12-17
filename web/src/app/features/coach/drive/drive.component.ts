import { HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  inject,
  input,
  signal,
} from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { DatePipe } from '@angular/common';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { forkJoin, Observable } from 'rxjs';
import { DriveStatus, ImportOutcome, SyncRun } from '../../../core/api/models';
import { api } from '../../../core/api/endpoints';
import { CoachService } from '../coach.service';

// One athlete's workbook on Google Drive: connection state, which file, a manual sync, and the sync history.
@Component({
  selector: 'app-athlete-drive',
  imports: [ReactiveFormsModule, RouterLink, DatePipe],
  templateUrl: './drive.component.html',
  styleUrl: './drive.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DriveComponent {
  readonly athleteId = input.required<string>();

  private readonly coach = inject(CoachService);
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly connectUrl = api.driveConnect;
  protected readonly status = signal<DriveStatus | null>(null);
  protected readonly runs = signal<SyncRun[]>([]);
  protected readonly outcome = signal<ImportOutcome | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly busy = signal(false);

  protected readonly form = this.fb.group({
    googleFileId: ['', [Validators.required, Validators.maxLength(255)]],
  });

  constructor() {
    toObservable(this.athleteId)
      .pipe(takeUntilDestroyed())
      .subscribe(() => {
        this.outcome.set(null);
        this.reload();
      });
  }

  protected select(): void {
    if (this.form.invalid || this.busy()) return;
    const googleFileId = this.form.getRawValue().googleFileId.trim();
    this.run(
      this.coach.selectDriveFile(this.athleteId(), googleFileId),
      'Could not use that file.',
      () => {
        this.form.reset();
        this.reload();
      },
    );
  }

  protected sync(): void {
    if (this.busy() || !this.status()?.selectedFileName) return;
    this.run(this.coach.syncDrive(this.athleteId()), 'The sync did not run.', (result) => {
      this.outcome.set(result);
      this.reload();
    });
  }

  private reload(): void {
    forkJoin({
      status: this.coach.driveStatus(this.athleteId()),
      runs: this.coach.driveSyncRuns(this.athleteId()),
    })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ({ status, runs }) => {
          this.status.set(status);
          this.runs.set(runs);
        },
        error: () => this.error.set('Could not load the Drive connection.'),
      });
  }

  private run<T>(request: Observable<T>, fallback: string, onOk: (value: T) => void): void {
    this.busy.set(true);
    this.error.set(null);
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (value) => {
        this.busy.set(false);
        onOk(value);
      },
      error: (err: unknown) => {
        this.busy.set(false);
        // The API's conflict and not-found messages are safe to show.
        this.error.set(
          err instanceof HttpErrorResponse && typeof err.error?.detail === 'string'
            ? err.error.detail
            : fallback,
        );
      },
    });
  }
}
