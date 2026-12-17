import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  HostListener,
  computed,
  inject,
  input,
  signal,
} from '@angular/core';
import {
  FormArray,
  FormBuilder,
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { catchError, of, switchMap } from 'rxjs';
import { DayDetail, PerformedSet, SessionDetail } from '../../../core/api/models';
import { repsLabel } from '../../../shared/utils/format';
import { ProgramService } from '../program.service';
import { WorkoutService } from '../workout.service';
import { SetRow, buildSetRows } from './set-rows';

interface SetForm {
  reps: FormControl<number | null>;
  weight: FormControl<number | null>;
  effort: FormControl<number | null>;
  done: FormControl<boolean>;
}

type RowStatus = 'unsaved' | 'saving' | 'saved' | 'error';

// Logs one session. Each set saves on its own; nothing is prefilled with prescribed values (spec 11.2).
@Component({
  selector: 'app-workout-session',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './session.component.html',
  styleUrl: './session.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SessionComponent {
  readonly sessionId = input.required<string>();

  private readonly workouts = inject(WorkoutService);
  private readonly programs = inject(ProgramService);
  private readonly router = inject(Router);
  private readonly fb = inject(FormBuilder);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly session = signal<SessionDetail | null>(null);
  protected readonly day = signal<DayDetail | null>(null);
  protected readonly rows = signal<SetRow[]>([]);
  protected readonly statuses = signal<Record<string, RowStatus>>({});
  protected readonly error = signal<string | null>(null);
  protected readonly finishing = signal(false);
  protected readonly online = signal(typeof navigator === 'undefined' ? true : navigator.onLine);
  protected readonly reps = repsLabel;

  // One form group per row, index-aligned with rows().
  protected readonly forms = new FormArray<FormGroup<SetForm>>([]);

  protected readonly readOnly = computed(() => this.session()?.session.status === 'Completed');
  protected readonly hasUnsaved = signal(false);

  constructor() {
    this.forms.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => this.refreshUnsaved());

    toObservable(this.sessionId)
      .pipe(
        switchMap((id) => this.workouts.session(id)),
        takeUntilDestroyed(),
      )
      .subscribe({
        next: (detail) => {
          this.session.set(detail);
          this.loadDay(detail);
        },
        error: () => this.error.set('Could not load this workout.'),
      });
  }

  @HostListener('window:online')
  protected onOnline(): void {
    this.online.set(true);
  }

  @HostListener('window:offline')
  protected onOffline(): void {
    this.online.set(false);
  }

  // Browser-level guard for reloads and closing the tab. Router navigation is handled by unsavedChangesGuard.
  @HostListener('window:beforeunload', ['$event'])
  protected onBeforeUnload(event: BeforeUnloadEvent): void {
    if (this.hasUnsavedChanges()) event.preventDefault();
  }

  hasUnsavedChanges(): boolean {
    return this.forms.controls.some((form) => form.dirty);
  }

  protected copyTarget(index: number): void {
    const target = this.rows()[index].target;
    if (!target) return;
    this.forms.at(index).patchValue({
      reps: target.targetRepsMin ?? target.targetRepsMax,
      weight: target.targetWeightKg,
      effort: target.targetEffort,
    });
    this.forms.at(index).markAsDirty();
    this.refreshUnsaved();
  }

  protected save(index: number): void {
    const form = this.forms.at(index);
    const row = this.rows()[index];
    if (form.invalid || !this.online() || this.statuses()[row.key] === 'saving') return;

    const value = form.getRawValue();
    const effort = value.effort;
    const common = {
      actualReps: value.reps,
      actualWeightKg: value.weight,
      actualEffort: effort,
      effortScale: effort === null ? null : 'RPE',
      completed: value.done,
      notes: null,
      recordedAt: null,
    };

    this.setStatus(row.key, 'saving');
    const request = row.saved
      ? this.workouts.updateSet(row.saved.id, common)
      : this.workouts.saveSet({
          ...common,
          clientRecordId: row.clientRecordId,
          performedExerciseId: row.performedExerciseId,
          setNumber: row.setNumber,
        });

    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (saved) => this.onSaved(index, saved),
      error: () => this.setStatus(row.key, 'error'),
    });
  }

  protected finish(): void {
    const session = this.session();
    if (!session || this.finishing() || this.hasUnsavedChanges()) return;
    this.finishing.set(true);
    this.workouts
      .complete(session.session.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.router.navigate(['/athlete']),
        error: () => {
          this.finishing.set(false);
          this.error.set('Could not finish the workout. Your saved sets are kept.');
        },
      });
  }

  protected statusOf(row: SetRow): RowStatus {
    return this.statuses()[row.key] ?? (row.saved ? 'saved' : 'unsaved');
  }

  private loadDay(detail: SessionDetail): void {
    // A missing prescription still lets the athlete log sets; the target column just stays empty.
    this.programs
      .day(detail.session.trainingDayId)
      .pipe(
        catchError(() => of(null)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((day) => {
        this.day.set(day);
        this.buildForms(detail, day);
      });
  }

  private buildForms(detail: SessionDetail, day: DayDetail | null): void {
    const rows = buildSetRows(detail, day);
    this.forms.clear();
    for (const row of rows) {
      const form = this.fb.group<SetForm>({
        reps: new FormControl<number | null>(row.saved?.actualReps ?? null, [
          Validators.min(0),
          Validators.max(1000),
        ]),
        weight: new FormControl<number | null>(row.saved?.actualWeightKg ?? null, [
          Validators.min(0),
          Validators.max(99999.99),
        ]),
        effort: new FormControl<number | null>(row.saved?.actualEffort ?? null, [
          Validators.min(1),
          Validators.max(10),
        ]),
        done: new FormControl<boolean>(row.saved?.completed ?? false, { nonNullable: true }),
      });
      if (this.readOnly()) form.disable();
      this.forms.push(form);
    }
    this.rows.set(rows);
    this.statuses.set({});
    this.refreshUnsaved();
  }

  private onSaved(index: number, saved: PerformedSet): void {
    const row = this.rows()[index];
    this.rows.update((rows) => rows.map((r, i) => (i === index ? { ...r, saved } : r)));
    this.forms.at(index).markAsPristine();
    this.setStatus(row.key, 'saved');
    this.refreshUnsaved();
  }

  private setStatus(key: string, status: RowStatus): void {
    this.statuses.update((current) => ({ ...current, [key]: status }));
  }

  private refreshUnsaved(): void {
    this.hasUnsaved.set(this.hasUnsavedChanges());
  }
}
