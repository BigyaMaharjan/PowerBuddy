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
import { RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import { ImportOutcome, ImportPreview } from '../../../core/api/models';
import { CoachService } from '../coach.service';

// Two steps: preview shows what would change; confirm activates exactly that file.
@Component({
  selector: 'app-athlete-import',
  imports: [RouterLink],
  templateUrl: './import.component.html',
  styleUrl: './import.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ImportComponent {
  readonly athleteId = input.required<string>();

  private readonly coach = inject(CoachService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly file = signal<File | null>(null);
  protected readonly preview = signal<ImportPreview | null>(null);
  protected readonly outcome = signal<ImportOutcome | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  constructor() {
    // Switching athletes starts from a clean state.
    toObservable(this.athleteId)
      .pipe(takeUntilDestroyed())
      .subscribe(() => this.reset());
  }

  protected choose(event: Event): void {
    const input = event.target as HTMLInputElement;
    this.file.set(input.files?.[0] ?? null);
    this.preview.set(null);
    this.outcome.set(null);
    this.error.set(null);
  }

  protected previewFile(): void {
    const file = this.file();
    if (!file || this.busy()) return;
    this.run(this.coach.previewWorkbook(file), 'Could not read the workbook.', (result) =>
      this.preview.set(result),
    );
  }

  protected confirm(): void {
    const preview = this.preview();
    if (!preview?.previewToken || !preview.canActivate || this.busy()) return;
    this.run(
      this.coach.confirmImport(this.athleteId(), preview.previewToken),
      'The import was not activated. Preview the workbook again.',
      (result) => {
        this.outcome.set(result);
        this.preview.set(null);
        this.file.set(null);
      },
    );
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
        this.error.set(messageFor(err, fallback));
      },
    });
  }

  private reset(): void {
    this.file.set(null);
    this.preview.set(null);
    this.outcome.set(null);
    this.error.set(null);
  }
}

// The API's validation and conflict messages are safe to show; anything else gets the fallback.
function messageFor(err: unknown, fallback: string): string {
  if (err instanceof HttpErrorResponse && typeof err.error?.detail === 'string')
    return err.error.detail;
  return fallback;
}
