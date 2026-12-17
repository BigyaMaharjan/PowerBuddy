import { describe, expect, it } from 'vitest';
import { PrescribedSet } from '../../core/api/models';
import { repsLabel } from './format';
import { localDate } from './dates';

const set = (min: number | null, max: number | null): PrescribedSet => ({
  setNumber: 1,
  targetRepsMin: min,
  targetRepsMax: max,
  targetWeightKg: null,
  targetEffort: null,
  effortScale: null,
  rawIntensity: null,
});

describe('repsLabel', () => {
  it('shows a single value, a range, or a dash', () => {
    expect(repsLabel(set(8, 8))).toBe('8');
    expect(repsLabel(set(12, 15))).toBe('12–15');
    expect(repsLabel(set(null, null))).toBe('–');
  });
});

describe('localDate', () => {
  it('formats the local calendar date as YYYY-MM-DD', () => {
    const date = new Date(2026, 11, 20, 9, 30); // local time
    expect(localDate(date)).toBe('2026-12-20');
  });
});
