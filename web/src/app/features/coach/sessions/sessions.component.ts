import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { SessionSummary } from '../../../core/api/models';
import { CoachService } from '../coach.service';

// Read-only review of every athlete's sessions, newest first.
@Component({
  selector: 'app-coach-sessions',
  templateUrl: './sessions.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SessionsComponent {
  private readonly coach = inject(CoachService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly sessions = signal<SessionSummary[] | null>(null);
  protected readonly error = signal<string | null>(null);

  constructor() {
    this.coach
      .sessions()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (list) =>
          this.sessions.set([...list].sort((a, b) => b.sessionDate.localeCompare(a.sessionDate))),
        error: () => this.error.set('Could not load sessions.'),
      });
  }
}
