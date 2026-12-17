import { describe, expect, it } from 'vitest';
import { ExerciseTrend } from '../../core/api/models';
import { exerciseNames, exerciseSeries } from './analytics.view';

function trend(overrides: Partial<ExerciseTrend>): ExerciseTrend {
  return {
    block: 'BUILD',
    weekNumber: 1,
    exerciseName: 'Squat',
    sessionId: 's-1',
    sessionDate: '2026-12-01',
    prescribedSets: 3,
    prescribedMaxWeightKg: 100,
    completedSets: 3,
    performedMaxWeightKg: 100,
    performedVolumeKg: 900,
    ...overrides,
  };
}

describe('exerciseSeries', () => {
  it('keeps one exercise and orders sessions oldest first', () => {
    const rows = [
      trend({ sessionDate: '2026-12-08', performedMaxWeightKg: 105 }),
      trend({ sessionDate: '2026-12-01' }),
      trend({ exerciseName: 'Bench', sessionDate: '2026-12-01' }),
    ];
    const points = exerciseSeries(rows, 'Squat');
    expect(points.map((p) => p.date)).toEqual(['2026-12-01', '2026-12-08']);
    expect(points[1].performedKg).toBe(105);
  });

  it('merges two lines for one exercise on the same day: heaviest weight wins, sets and volume add up', () => {
    const rows = [
      trend({
        prescribedMaxWeightKg: 100,
        performedMaxWeightKg: 95,
        completedSets: 2,
        performedVolumeKg: 500,
      }),
      trend({
        prescribedMaxWeightKg: 110,
        performedMaxWeightKg: null,
        completedSets: 1,
        performedVolumeKg: 0,
      }),
    ];
    expect(exerciseSeries(rows, 'Squat')).toEqual([
      { date: '2026-12-01', prescribedKg: 110, performedKg: 95, completedSets: 3, volumeKg: 500 },
    ]);
  });

  it('returns nothing without an exercise', () => {
    expect(exerciseSeries([trend({})], null)).toEqual([]);
  });

  it('lists exercise names alphabetically once each', () => {
    expect(
      exerciseNames([
        trend({ exerciseName: 'Squat' }),
        trend({ exerciseName: 'Bench' }),
        trend({}),
      ]),
    ).toEqual(['Bench', 'Squat']);
  });
});
