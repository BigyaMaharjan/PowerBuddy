import { PrescribedSet } from '../../core/api/models';

// "8", or "8–12" when the target is a range.
export function repsLabel(set: PrescribedSet): string {
  const min = set.targetRepsMin;
  const max = set.targetRepsMax;
  if (min == null && max == null) return '–';
  if (min == null || max == null || min === max) return String(min ?? max);
  return `${min}–${max}`;
}
