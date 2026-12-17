import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { VersionDetail, SessionSummary } from '../../../core/api/models';
import { ReadCacheService } from '../../../core/offline/read-cache.service';
import { AuthService } from '../../../core/auth/auth.service';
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
  private readonly cache = inject(ReadCacheService);
  private readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly offlineCopy = signal(false);
  protected readonly firstName = computed(() => this.auth.me()?.displayName.split(' ')[0] ?? '');
  protected readonly completed = computed(
    () => this.sessions().filter((s) => s.status === 'Completed').length,
  );
  protected readonly dayCount = computed(
    () => this.version()?.weeks.reduce((total, week) => total + week.days.length, 0) ?? 0,
  );
  protected readonly version = signal<VersionDetail | null | undefined>(undefined);
  protected readonly sessions = signal<SessionSummary[]>([]);
  protected readonly error = signal<string | null>(null);

  constructor() {
    this.cache
      .read('program', this.programs.currentVersion())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ({ value, fromCache }) => {
          this.version.set(value);
          if (fromCache) this.offlineCopy.set(true);
        },
        error: () => this.error.set('Could not load your program.'),
      });

    this.cache
      .read('sessions', this.workouts.sessions())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ({ value, fromCache }) => {
          this.sessions.set([...value].sort((a, b) => b.sessionDate.localeCompare(a.sessionDate)));
          if (fromCache) this.offlineCopy.set(true);
        },
        error: () => this.error.set('Could not load your workouts.'),
      });
  }
}
