import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { VersionDetail, SessionSummary } from '../../../core/api/models';
import { ProgramService } from '../../../core/api/program.service';
import { WorkoutService } from '../../../core/api/workout.service';

@Component({
  selector: 'app-athlete-dashboard',
  imports: [RouterLink],
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DashboardComponent {
  private readonly programs = inject(ProgramService);
  private readonly workouts = inject(WorkoutService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly version = signal<VersionDetail | null | undefined>(undefined);
  protected readonly sessions = signal<SessionSummary[]>([]);
  protected readonly error = signal<string | null>(null);

  constructor() {
    this.programs
      .currentVersion()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (version) => this.version.set(version),
        error: () => this.error.set('Could not load your program.'),
      });

    this.workouts
      .sessions()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (sessions) =>
          this.sessions.set(
            [...sessions].sort((a, b) => b.sessionDate.localeCompare(a.sessionDate)),
          ),
        error: () => this.error.set('Could not load your workouts.'),
      });
  }
}
