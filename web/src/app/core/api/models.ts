// Mirrors the API's response records (src/PowerBuddy.Api). Enums arrive as their names.

export type Role = 'Coach' | 'Athlete';

export interface Me {
  id: string;
  email: string;
  displayName: string;
  roles: Role[];
}

export interface Program {
  id: string;
  name: string;
  athleteId: string;
  activeVersionId: string | null;
}

export type ImportStatus = 'Pending' | 'Validated' | 'Active' | 'Failed' | 'Superseded';

export interface VersionSummary {
  id: string;
  versionNumber: number;
  sheetName: string;
  status: ImportStatus;
  importedAt: string;
  activatedAt: string | null;
}

export interface DaySummary {
  id: string;
  dayNumber: number;
  name: string;
  scheduledDate: string | null;
}

export interface Week {
  id: string;
  weekNumber: number;
  days: DaySummary[];
}

export interface VersionDetail extends VersionSummary {
  weeks: Week[];
}

export interface PrescribedSet {
  setNumber: number;
  targetRepsMin: number | null;
  targetRepsMax: number | null;
  targetWeightKg: number | null;
  targetEffort: number | null;
  effortScale: string | null;
  rawIntensity: string | null;
}

export interface PrescribedExercise {
  id: string;
  name: string;
  variation: string | null;
  notes: string | null;
  sortOrder: number;
  tempo: string | null;
  rest: string | null;
  sets: PrescribedSet[];
}

export interface DayDetail extends DaySummary {
  notes: string | null;
  exercises: PrescribedExercise[];
}

export type SessionStatus = 'NotStarted' | 'InProgress' | 'Completed';
export type PerformedExerciseStatus = 'Pending' | 'Completed' | 'Skipped';

export interface SessionSummary {
  id: string;
  athleteId: string;
  trainingDayId: string;
  programVersionId: string;
  sessionDate: string;
  status: SessionStatus;
  startedAt: string | null;
  completedAt: string | null;
  sessionNotes: string | null;
}

export interface PerformedSet {
  id: string;
  clientRecordId: string;
  setNumber: number;
  actualReps: number | null;
  actualWeightKg: number | null;
  actualEffort: number | null;
  effortScale: string | null;
  completed: boolean;
  notes: string | null;
  recordedAt: string;
  updatedAt: string;
}

export interface PerformedExercise {
  id: string;
  prescribedExerciseId: string | null;
  exerciseName: string;
  sortOrder: number;
  status: PerformedExerciseStatus;
  notes: string | null;
  videoUrl: string | null;
  sets: PerformedSet[];
}

export interface SessionDetail {
  session: SessionSummary;
  exercises: PerformedExercise[];
}

export interface Athlete {
  id: string;
  email: string;
  displayName: string;
  createdAt: string;
}

export interface ImportWarning {
  sheetName: string | null;
  cellReference: string | null;
  severity: string;
  message: string;
}

export interface PreviewSheet {
  sheetName: string;
  weeks: number;
  days: number;
  exercises: number;
  sets: number;
  hasErrors: boolean;
}

export interface ImportPreview {
  contentHash: string;
  unchanged: boolean;
  canActivate: boolean;
  sheets: PreviewSheet[];
  issues: ImportWarning[];
  previewToken: string | null;
}

export interface ImportOutcome {
  status: string;
  versionsActivated: number;
  errors: number;
  warnings: number;
}

// Body of POST /api/performed-sets. The client id makes the write idempotent (see WorkoutService.saveSet).
export interface PerformedSetWrite {
  clientRecordId: string;
  performedExerciseId: string;
  setNumber: number;
  actualReps: number | null;
  actualWeightKg: number | null;
  actualEffort: number | null;
  effortScale: string | null;
  completed: boolean;
  notes: string | null;
  recordedAt: string | null;
}

// Google Drive connection for one athlete's workbook (coach only).
export type SyncStatus = 'Queued' | 'Running' | 'Succeeded' | 'Failed' | 'NoChange';
export type SyncTrigger = 'Notification' | 'Scheduled' | 'Manual';

export interface SyncRun {
  id: string;
  status: SyncStatus;
  triggerType: SyncTrigger;
  startedAt: string | null;
  completedAt: string | null;
  errorCode: string | null;
  errorMessage: string | null;
}

export interface DriveStatus {
  connected: boolean;
  revokedAt: string | null;
  selectedFileName: string | null;
  lastSuccessfulSyncAt: string | null;
  lastAttempt: SyncRun | null;
}

// Analytics rows (src/PowerBuddy.Api/Analytics). Weights are kg; null when nothing was recorded.
export interface WeeklyVolume {
  weekStart: string;
  sets: number;
  volumeKg: number;
}

export interface ExerciseTrend {
  block: string;
  weekNumber: number;
  exerciseName: string;
  sessionId: string;
  sessionDate: string;
  prescribedSets: number;
  prescribedMaxWeightKg: number | null;
  completedSets: number;
  performedMaxWeightKg: number | null;
  performedVolumeKg: number;
}
