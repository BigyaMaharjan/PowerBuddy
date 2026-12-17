# Power Buddy: next steps

Kept up to date as work lands. Items are grouped by what they need.

## A. After PostgreSQL is running

1. Done: all three migrations (`InitialSchema`, `AddIdentity`, `AddAthleteToDriveFiles`) are applied to the local `powerbuddy` database, and `dotnet ef database update` reports nothing pending. `drive_files` has no rows, so no reset was needed.
2. Done: `dotnet test PowerBuddy.slnx` passes against PostgreSQL with no skips (27 tests). Needs the `powerbuddy_test` and `powerbuddy_api_test` databases, owned by `powerbuddy`.
3. Done, covered by tests against the real database:
   - a failed import keeps the active program (`ImportServiceTests`);
   - re-importing unchanged content creates no duplicate version;
   - the analytics SQL (`AnalyticsRepository`) translates and returns rows (checked in the workout flow in `ApiTests`).
4. Check the athlete flows end to end: upload, preview, programs, workout logging, session comparison.

## B. After Google Cloud is set up

1. Create an OAuth client, add the redirect URI `https://<host>/signin-google-drive`, and enable the Drive API.
2. Set `Google:ClientId` and `Google:ClientSecret` (user-secrets locally, environment variables in Docker).
3. Connect a real Google account and check: connect, select a workbook, sync, no-change sync, revoked access (revoke in Google, expect 409), and a missing file (expect 404).
4. Phase 5, webhook: a Drive push-notification receiver (HTTPS endpoint, verified and renewed before the channel expires) and the Drive Changes API. The reconciliation job stays as the fallback.
5. Optional: SignalR for live athlete-facing sync status.

## C. Docker

1. Start Docker Desktop, then `docker compose up --build`. Stop the local PostgreSQL first if it uses port 5432.
2. Done: the image builds (`docker build`), and the container answers `/health` with 200 against the local PostgreSQL. Startup logs a "Cannot load library libgssapi_krb5.so.2" line (Npgsql's Kerberos plugin, unused here) and a warning that Data Protection keys have no XML encryptor. Check the encryptor before production.
3. Done: pushed `develop` (`6d5a5b1`). The CI run passed both the test and image jobs.

## D. Decisions needed from you

1. Decided: E1RM uses `Reps` (plus reps in reserve), not the `Sets` column the coach's sheet adds (`Analytics/AnalyticsService.cs`). The sheet's formula is `CEILING(weight / (1.0278 - 0.0278 * (Sets + reps in reserve)), 2.5)` (`J53`, `L53 = K53 + E53`), so it adds `Sets` (`E`), not `Reps` (`F`). Correct the sheet's formula, or the two will keep disagreeing.
2. **Coach review of the workbook:**
   - RESET labels its blocks WEEK 0, 2 and 3, while `WEEK 1` sits in column A with no block under it.
   - Reps typed as a range (such as `12-15`) are read back from Excel's date as month-day.
   - Tempo typed as text (such as `3-2-2001`) is lost to Excel's date conversion and is dropped with a warning.
3. **Athlete onboarding:** coach-created accounts (current) or email invitations (needs an email service).

## E. Phase 3 and 6 gaps

1. Configurable range mapping. Only sheet names are configurable today.
2. Done: preview returns a `previewToken`, and `POST /api/imports/confirm?athleteId=&previewToken=` activates exactly the previewed bytes. A token works once, only for the coach who previewed it, and expires after 15 minutes. Tokens live in this instance's memory, so they need the database when there are several instances (H.2).
3. Done: prescribed-versus-performed trends, grouped block (training sheet) -> week -> exercise. `GET /api/analytics/trends` returns one row per exercise per session: prescribed set count and top target weight, completed set count, top completed weight, and volume (completed sets only). Logged sets that have no prescription are not included. Not yet on the front end (charts come later).

## F. Phase 7 (operations)

1. Done for development: Serilog writes to the console and to Seq when `Seq:ServerUrl` is set. `docker-compose.yml` runs Seq at http://localhost:8081 and sets the URL for the API. Seq needs `SEQ_ADMIN_PASSWORD` (12+ characters) in `.env`, or `docker compose up` stops with an error. Verified: the API sent events to Seq. Production sink is still to be chosen.
2. Backup and restore test: partly done. `scripts/backup.sh` wrote a dump and `pg_restore` restored it into `powerbuddy_test` with no errors. Schema and migration history match (23 tables, 3 migrations). Not yet checked with data, because the dev database has no rows; re-run once there is data and compare counts. Still to do: back up the Data Protection keys volume with it.
3. Done: the dev connection string is in user-secrets (`ConnectionStrings:Default`), not in `appsettings.Development.json`. Left as they are: the password in `docker-compose.yml`, `ci.yml`, and the test fixtures' fallback strings. These are throwaway local/CI values.
4. User acceptance testing with the coach and an athlete.

## G. Front end (Angular, in `web/`)

1. Done: Angular 22 app with a PWA shell (service worker and manifest). Sign-in, role-based routes (athlete and coach), and cookie sessions with CSRF. Architecture is in `web/README.md`.
2. Done: athlete dashboard, training day, and workout session with set logging. Each set saves on its own, and a client id makes retries safe. Nothing is prefilled with prescribed values. Unsaved sets block finishing and warn on leaving.
3. Done: coach athletes (create and list), workbook import (preview, then confirm), and read-only session list.
4. Checked: unit tests (10) and production build pass. The main calls were run against the real API through the dev proxy: sign-in, role checks, import preview and confirm, start, save, retry, update, and finish.
5. Not yet clicked through in a browser. Do this before Phase 1 sign-off.
6. Done: CI runs the web tests and production build (`web` job in `ci.yml`).
7. Done: offline logging (Phase 6). Sets save to an IndexedDB outbox when offline or when a save fails on the network, and sync in order when the connection returns. Each write is an upsert by client id, so a resend is safe. A set the server refuses (e.g. its set number is already recorded) is kept and marked, with a "Stop retrying" action, and is never dropped silently. A session is cached on the device when it is opened, so it can be logged offline. Unit tests cover the outbox rules, and the IndexedDB store is tested on fake IndexedDB.
8. Done: the dashboard (program and sessions), each training day, and each workout are kept on the device, per user, and shown with a note when offline. A workout already started today opens offline. Not done: starting a new workout offline (each set needs a server-created exercise id). Done: the queue is per user. Each queued set records its athlete, and a device sends and counts only the signed-in athlete's sets. Sets from before this change have no athlete and are not sent; they stay in the device's store.
9. Done: charts with Apache ECharts on an analytics screen (athlete: `/athlete/analytics`; coach: `/coach/athletes/:id/analytics`). Weekly volume, and prescribed versus performed top weight per exercise, each with a table. Dark mode follows the device setting. The coach's Google Drive screen (`/coach/athletes/:id/drive`) connects, selects the workbook by Google file ID, syncs now, and shows the sync history.
10. Done: browser check against the local API (dotnet run, PostgreSQL). The workbook imports, the athlete's analytics and the coach's analytics render, the Drive screen renders, dark mode renders, and the offline dashboard and day show the device copy. Open issue: starting a workout twice for the same day creates a second session (the server does not check for an existing one).

## H. Scale

1. Multi-athlete support is in place: one coach, many athletes. Each athlete has their own workbook (`DriveFile.AthleteId`), uploads take `athleteId`, and the coach creates athlete accounts (`POST /api/athletes`). Still open: athlete invitations by email (section D.3).
2. Multiple API instances: replace the in-process import lock (`ImportService`) with a PostgreSQL advisory lock.
3. Queue and background work: keep the database-backed queue until several instances need it. Hangfire is the next step if retries and a dashboard become necessary.
