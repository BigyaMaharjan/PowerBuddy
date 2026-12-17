import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  inject,
  input,
  signal,
} from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { switchMap } from 'rxjs';
import { DayDetail } from '../../../core/api/models';
import { localDate } from '../../../shared/utils/dates';
import { repsLabel } from '../../../shared/utils/format';
import { ProgramService } from '../../../core/api/program.service';
import { WorkoutService } from '../../../core/api/workout.service';

// The prescribed day. Starting a workout records it against today's date.
@Component({
  selector: 'app-training-day',
  imports: [RouterLink],
  templateUrl: './day.component.html',
  styleUrl: './day.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DayComponent {
  readonly dayId = input.required<string>();

  private readonly programs = inject(ProgramService);
  private readonly workouts = inject(WorkoutService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly day = signal<DayDetail | null>(null);
  protected readonly reps = repsLabel;
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  constructor() {
    // Reloads when the route's dayId changes.
    toObservable(this.dayId)
      .pipe(
        switchMap((id) => this.programs.day(id)),
        takeUntilDestroyed(),
      )
      .subscribe({
        next: (day) => this.day.set(day),
        error: () => this.error.set('Could not load this day.'),
      });
  }

  protected start(): void {
    const day = this.day();
    if (!day || this.busy()) return;
    this.busy.set(true);
    this.error.set(null);
    this.workouts
      .startSession(day.id, localDate(new Date()))
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (detail) => this.router.navigate(['/athlete/sessions', detail.session.id]),
        error: () => {
          this.busy.set(false);
          this.error.set('Could not start the workout. Check your connection and try again.');
        },
      });
  }
}
