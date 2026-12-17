import { describe, expect, it } from 'vitest';
import { DayDetail, SessionDetail } from '../../../core/api/models';
import { buildSetRows } from './set-rows';

const day = {
  id: 'day-1',
  dayNumber: 1,
  name: 'Lower',
  scheduledDate: null,
  notes: null,
  exercises: [
    {
      id: 'px-1',
      name: 'Squat',
      variation: null,
      notes: null,
      sortOrder: 1,
      tempo: null,
      rest: null,
      sets: [1, 2, 3].map((n) => ({
        setNumber: n,
        targetRepsMin: 5,
        targetRepsMax: 5,
        targetWeightKg: 100,
        targetEffort: 8,
        effortScale: 'RPE',
        rawIntensity: null,
      })),
    },
  ],
} as DayDetail;

const session = {
  session: {
    id: 's-1',
    athleteId: 'a-1',
    trainingDayId: 'day-1',
    programVersionId: 'v-1',
    sessionDate: '2026-12-20',
    status: 'InProgress',
    startedAt: null,
    completedAt: null,
    sessionNotes: null,
  },
  exercises: [
    {
      id: 'pe-1',
      prescribedExerciseId: 'px-1',
      exerciseName: 'Squat',
      sortOrder: 1,
      status: 'Pending',
      notes: null,
      videoUrl: null,
      sets: [
        {
          id: 'set-1',
          clientRecordId: 'client-1',
          setNumber: 1,
          actualReps: 5,
          actualWeightKg: 100,
          actualEffort: 8,
          effortScale: 'RPE',
          completed: true,
          notes: null,
          recordedAt: '2026-12-20T10:00:00Z',
          updatedAt: '2026-12-20T10:00:00Z',
        },
      ],
    },
  ],
} as SessionDetail;

describe('buildSetRows', () => {
  it('creates a row for every prescribed set and attaches the target', () => {
    const rows = buildSetRows(session, day, () => 'new');
    expect(rows.map((r) => r.setNumber)).toEqual([1, 2, 3]);
    expect(rows.every((r) => r.target !== null)).toBe(true);
    expect(rows[1].target?.targetWeightKg).toBe(100);
  });

  it('keeps the logged set and its client id when the set was saved', () => {
    const rows = buildSetRows(session, day, () => 'new');
    expect(rows[0].saved?.id).toBe('set-1');
    expect(rows[0].clientRecordId).toBe('client-1');
  });

  it('gives unsaved sets a fresh client id and no saved set', () => {
    const rows = buildSetRows(session, day, () => 'fresh');
    expect(rows[1].saved).toBeNull();
    expect(rows[1].clientRecordId).toBe('fresh');
  });

  it('still shows logged sets when the day prescription is unavailable', () => {
    const rows = buildSetRows(session, null, () => 'fresh');
    expect(rows.map((r) => r.setNumber)).toEqual([1]);
    expect(rows[0].target).toBeNull();
  });
});
