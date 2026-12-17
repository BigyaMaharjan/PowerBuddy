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
4. Phase 5, webhook: a Drive push-notification receiver (HTTPS endpoint, verified and renewed before the channel expires) and the Drive Changes API. The Hangfire `drive-sync` job (H.3) stays as the fallback.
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

## G. Front end

Removed. The Angular app in `web/` was deleted on the owner's instruction, and the CI `web` job went with it. The app is still in git history (last commit before removal: `80c5ce8`). The replacement is the Flutter app in `mobile/` (Android and iOS); see `mobile/README.md`. Not in it yet: workbook upload/preview, Drive connect and file selection, offline logging, trends.

## H. Scale

1. Multi-athlete support is in place: one coach, many athletes. Each athlete has their own workbook (`DriveFile.AthleteId`), uploads take `athleteId`, and the coach creates athlete accounts (`POST /api/athletes`). Still open: athlete invitations by email (section D.3).
2. Multiple API instances: replace the in-process import lock (`ImportService`) with a PostgreSQL advisory lock.
3. Done: background sync runs on Hangfire (PostgreSQL storage, `hangfire` schema). The recurring job `drive-sync` (`DriveSyncJob`) checks every selected workbook on `Drive:SyncCron` (default every 15 minutes, UTC) and imports only when the Drive revision changed. Runs are recorded with trigger `Scheduled`. Dashboard at `/hangfire`, coaches only. Hangfire's distributed lock already keeps runs from overlapping across instances; the import lock (H.2) is still per instance.
