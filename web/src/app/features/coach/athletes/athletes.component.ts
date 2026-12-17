import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Athlete } from '../../../core/api/models';
import { CoachService } from '../coach.service';

@Component({
  selector: 'app-athletes',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './athletes.component.html',
  styleUrl: './athletes.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AthletesComponent {
  private readonly coach = inject(CoachService);
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly athletes = signal<Athlete[]>([]);
  protected readonly error = signal<string | null>(null);
  protected readonly busy = signal(false);

  // Athlete accounts are created by the coach for now (spec open item D.3: invitations need email).
  protected readonly form = this.fb.group({
    displayName: ['', [Validators.required, Validators.maxLength(100)]],
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required, Validators.minLength(12)]],
  });

  constructor() {
    this.reload();
  }

  protected create(): void {
    if (this.form.invalid || this.busy()) return;
    this.busy.set(true);
    this.error.set(null);
    this.coach
      .createAthlete(this.form.getRawValue())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.form.reset();
          this.busy.set(false);
          this.reload();
        },
        error: (err: unknown) => {
          this.busy.set(false);
          this.error.set(this.messageFor(err, 'Could not create the athlete.'));
        },
      });
  }

  private reload(): void {
    this.coach
      .athletes()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (list) => this.athletes.set(list),
        error: () => this.error.set('Could not load athletes.'),
      });
  }

  private messageFor(err: unknown, fallback: string): string {
    // The API's validation and conflict messages are safe to show.
    if (err instanceof HttpErrorResponse && typeof err.error?.detail === 'string')
      return err.error.detail;
    return fallback;
  }
}
