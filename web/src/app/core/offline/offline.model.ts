import { DayDetail, PerformedSetWrite, SessionDetail } from '../api/models';

// A set waiting to reach the server. 'queued' is retried automatically; 'rejected' needs the athlete to act
// (the server refused it, for example a set number that is already recorded). Nothing is dropped silently.
export interface OutboxEntry {
  clientRecordId: string;
  sessionId: string;
  body: PerformedSetWrite;
  state: 'queued' | 'rejected';
  message: string | null;
  createdAt: string;
}

// A session and its prescription, kept so the workout can be logged without a connection.
export interface CachedSession {
  sessionId: string;
  detail: SessionDetail;
  day: DayDetail | null;
  cachedAt: string;
}
