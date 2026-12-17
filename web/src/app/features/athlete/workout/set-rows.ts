import { DayDetail, PerformedSet, PrescribedSet, SessionDetail } from '../../../core/api/models';

export interface SetRow {
  key: string;
  performedExerciseId: string;
  exerciseName: string;
  setNumber: number;
  // What the coach prescribed for this set, or null when the day has no such set.
  target: PrescribedSet | null;
  // The logged set, or null until the athlete saves it.
  saved: PerformedSet | null;
  // Client-generated, so a retried save updates the same row on the server (spec 4.6).
  clientRecordId: string;
}

// One row per set: every prescribed set, plus any logged set the prescription does not cover.
export function buildSetRows(
  session: SessionDetail,
  day: DayDetail | null,
  newId: () => string = () => crypto.randomUUID(),
): SetRow[] {
  return [...session.exercises]
    .sort((a, b) => a.sortOrder - b.sortOrder)
    .flatMap((exercise) => {
      const targets =
        day?.exercises.find((e) => e.id === exercise.prescribedExerciseId)?.sets ?? [];
      const numbers = new Set<number>([
        ...targets.map((t) => t.setNumber),
        ...exercise.sets.map((s) => s.setNumber),
      ]);
      return [...numbers]
        .sort((a, b) => a - b)
        .map((setNumber): SetRow => {
          const saved = exercise.sets.find((s) => s.setNumber === setNumber) ?? null;
          return {
            key: `${exercise.id}:${setNumber}`,
            performedExerciseId: exercise.id,
            exerciseName: exercise.exerciseName,
            setNumber,
            target: targets.find((t) => t.setNumber === setNumber) ?? null,
            saved,
            clientRecordId: saved?.clientRecordId ?? newId(),
          };
        });
    });
}
