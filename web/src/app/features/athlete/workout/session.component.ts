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
import { catchError, firstValueFrom, of, switchMap, from } from 'rxjs';
import {
  DayDetail,
  PerformedSet,
  PerformedSetWrite,
  SessionDetail,
} from '../../../core/api/models';
import { ProgramService } from '../../../core/api/program.service';
import { WorkoutService } from '../../../core/api/workout.service';
import { OutboxService, isNetworkError, messageFor } from '../../../core/offline/outbox.service';
import { repsLabel } from '../../../shared/utils/format';
import { SetRow, buildSetRows } from './set-rows';

interface SetForm {
  reps: FormControl<number | null>;
  weight: FormControl<number | null>;
  effort: FormControl<number | null>;
  done: FormControl<boolean>;
}

// saved: on the server. queued: on this device, will be sent. rejected: the server refused it, athlete must act.
export type RowStatus = 'unsaved' | 'saving' | 'saved' | 'queued' | 'rejected' | 'error';

// Logs one session. Each set saves on its own. Without a connection, sets are kept on the device and sent later.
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
  private readonly outbox = inject(OutboxService);
  private readonly router = inject(Router);
  private readonly fb = inject(FormBuilder);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly session = signal<SessionDetail | null>(null);
  protected readonly rows = signal<SetRow[]>([]);
  protected readonly statuses = signal<Record<string, RowStatus>>({});
  protected readonly messages = signal<Record<string, string | null>>({});
  protected readonly error = signal<string | null>(null);
  protected readonly finishing = signal(false);
  protected readonly fromCache = signal(false);
  protected readonly online = this.outbox.online;
  protected readonly reps = repsLabel;

  // One form group per row, index-aligned with rows().
  protected readonly forms = new FormArray<FormGroup<SetForm>>([]);

  protected readonly readOnly = computed(() => this.session()?.session.status === 'Completed');
  protected readonly hasUnsaved = signal(false);
  // Sets still on this device or refused by the server. The workout cannot finish until none are left.
  protected readonly localPending = computed(() =>
    Object.values(this.statuses()).some((s) => s === 'queued' || s === 'rejected'),
  );
  protected readonly canFinish = computed(
    () =>
      !this.readOnly() &&
      !this.hasUnsaved() &&
      !this.localPending() &&
      this.online() &&
      !this.finishing(),
  );

  constructor() {
    this.forms.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => this.refreshUnsaved());

    // Sets sent from the queue come back with their server id.
    this.outbox.synced$
      .pipe(takeUntilDestroyed())
      .subscribe(({ clientRecordId, set }) => this.onSynced(clientRecordId, set));

    toObservable(this.sessionId)
      .pipe(
        switchMap((id) =>
          from(this.load(id)).pipe(
            catchError((err) => {
              this.error.set(
                isNetworkError(err)
                  ? 'You are offline and this workout has not been opened on this device yet.'
                  : 'Could not load this workout.',
              );
              return of(null);
            }),
          ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe();
  }

  @HostListener('window:beforeunload', ['$event'])
  protected onBeforeUnload(event: BeforeUnloadEvent): void {
    // Queued sets survive closing the tab, so only unsaved edits warn.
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
    if (form.invalid || this.statuses()[row.key] === 'saving') return;

    const body = this.writeFor(index);
    if (!this.online()) {
      void this.queue(index, body);
      return;
    }

    this.setStatus(row.key, 'saving');
    firstValueFrom(this.workouts.saveSet(body)).then(
      (set) => this.onSaved(index, set),
      (err: unknown) => (isNetworkError(err) ? this.queue(index, body) : this.fail(row.key, err)),
    );
  }

  // Stops retrying a refused set. The values stay on screen so they can be fixed and saved again.
  protected dismiss(index: number): void {
    const row = this.rows()[index];
    void this.outbox.discard(row.clientRecordId).then(() => {
      this.forms.at(index).markAsDirty();
      this.setStatus(row.key, 'unsaved');
      this.setMessage(row.key, null);
      this.refreshUnsaved();
    });
  }

  protected finish(): void {
    const session = this.session();
    if (!session || !this.canFinish()) return;
    this.finishing.set(true);
    this.workouts
      .complete(session.session.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.router.navigate(['/athlete']),
        error: () => {
          this.finishing.set(false);
          this.error.set('Could not finish the workout. Your sets are kept.');
        },
      });
  }

  protected statusOf(row: SetRow): RowStatus {
    return this.statuses()[row.key] ?? (row.saved ? 'saved' : 'unsaved');
  }

  protected messageOf(row: SetRow): string | null {
    return this.messages()[row.key] ?? null;
  }

  // Loads from the server and keeps a copy on the device. Falls back to that copy when offline.
  private async load(id: string): Promise<void> {
    const cached = await this.outbox.cachedSession(id);
    try {
      const detail = await firstValueFrom(this.workouts.session(id));
      const day = await firstValueFrom(
        this.programs
          .day(detail.session.trainingDayId)
          .pipe(catchError(() => of(cached?.day ?? null))),
      );
      await this.outbox.cacheSession(id, detail, day);
      this.fromCache.set(false);
      await this.show(id, detail, day);
    } catch (err) {
      if (!cached || !isNetworkError(err)) throw err;
      this.fromCache.set(true);
      await this.show(id, cached.detail, cached.day);
    }
  }

  private async show(
    sessionId: string,
    detail: SessionDetail,
    day: DayDetail | null,
  ): Promise<void> {
    this.session.set(detail);
    const rows = buildSetRows(detail, day);
    const local = await this.outbox.entriesFor(sessionId);
    const statuses: Record<string, RowStatus> = {};
    const messages: Record<string, string | null> = {};
    const overlay = new Map<number, PerformedSetWrite>();

    // Sets saved on this device, not yet on the server, come back onto their rows.
    for (const entry of local) {
      const index = rows.findIndex(
        (r) =>
          r.performedExerciseId === entry.body.performedExerciseId &&
          r.setNumber === entry.body.setNumber,
      );
      if (index < 0) continue;
      rows[index] = { ...rows[index], clientRecordId: entry.clientRecordId };
      statuses[rows[index].key] = entry.state === 'rejected' ? 'rejected' : 'queued';
      messages[rows[index].key] = entry.message;
      overlay.set(index, entry.body);
    }

    this.rows.set(rows);
    this.statuses.set(statuses);
    this.messages.set(messages);
    this.buildForms(rows, overlay);
  }

  private buildForms(rows: SetRow[], overlay: Map<number, PerformedSetWrite>): void {
    this.forms.clear();
    rows.forEach((row, index) => {
      const local = overlay.get(index);
      const form = this.fb.group<SetForm>({
        reps: new FormControl<number | null>(local?.actualReps ?? row.saved?.actualReps ?? null, [
          Validators.min(0),
          Validators.max(1000),
        ]),
        weight: new FormControl<number | null>(
          local?.actualWeightKg ?? row.saved?.actualWeightKg ?? null,
          [Validators.min(0), Validators.max(99999.99)],
        ),
        effort: new FormControl<number | null>(
          local?.actualEffort ?? row.saved?.actualEffort ?? null,
          [Validators.min(1), Validators.max(10)],
        ),
        done: new FormControl<boolean>(local?.completed ?? row.saved?.completed ?? false, {
          nonNullable: true,
        }),
      });
      if (this.readOnly()) form.disable();
      this.forms.push(form);
    });
    this.refreshUnsaved();
  }

  private writeFor(index: number): PerformedSetWrite {
    const row = this.rows()[index];
    const value = this.forms.at(index).getRawValue();
    return {
      clientRecordId: row.clientRecordId,
      performedExerciseId: row.performedExerciseId,
      setNumber: row.setNumber,
      actualReps: value.reps,
      actualWeightKg: value.weight,
      actualEffort: value.effort,
      effortScale: value.effort === null ? null : 'RPE',
      completed: value.done,
      notes: null,
      recordedAt: null,
    };
  }

  private async queue(index: number, body: PerformedSetWrite): Promise<void> {
    const row = this.rows()[index];
    const sessionId = this.session()?.session.id ?? this.sessionId();
    await this.outbox.enqueue({
      clientRecordId: body.clientRecordId,
      sessionId,
      body,
      state: 'queued',
      message: null,
      createdAt: new Date().toISOString(),
    });
    this.forms.at(index).markAsPristine();
    this.setStatus(row.key, 'queued');
    this.setMessage(row.key, null);
    this.refreshUnsaved();
  }

  private onSaved(index: number, saved: PerformedSet): void {
    const row = this.rows()[index];
    this.rows.update((rows) => rows.map((r, i) => (i === index ? { ...r, saved } : r)));
    this.forms.at(index).markAsPristine();
    this.setStatus(row.key, 'saved');
    this.setMessage(row.key, null);
    this.refreshUnsaved();
  }

  private onSynced(clientRecordId: string, saved: PerformedSet): void {
    const index = this.rows().findIndex((r) => r.clientRecordId === clientRecordId);
    if (index < 0) return;
    const row = this.rows()[index];
    this.rows.update((rows) => rows.map((r, i) => (i === index ? { ...r, saved } : r)));
    // Only mark saved when nothing was edited since it was queued.
    if (!this.forms.at(index).dirty) this.setStatus(row.key, 'saved');
    this.setMessage(row.key, null);
    this.refreshUnsaved();
  }

  private fail(key: string, err: unknown): void {
    this.setStatus(key, 'error');
    this.setMessage(key, messageFor(err));
  }

  private setStatus(key: string, status: RowStatus): void {
    this.statuses.update((current) => ({ ...current, [key]: status }));
  }

  private setMessage(key: string, message: string | null): void {
    this.messages.update((current) => ({ ...current, [key]: message }));
  }

  private refreshUnsaved(): void {
    this.hasUnsaved.set(this.hasUnsavedChanges());
  }
}
