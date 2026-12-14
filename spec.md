# Power Buddy

## Product and Technical Specification

**Document:** `spec.md`\
**Status:** Draft --- initial implementation specification\
**Version:** 1.0\
**Date:** 2026-12-14

------------------------------------------------------------------------

## 1. Product overview

Power Buddy is a private training application for
one athlete and their coach. The coach continues maintaining the
training program in an existing `.xlsx` workbook stored in Google Drive.
The application automatically detects workbook updates, imports the
latest programming, and presents it as a mobile-friendly workout
experience.

The athlete uses the application to view prescribed sessions, record
completed work, track effort and performance, and review training
history. The coach remains the source of truth for planned programming
in the Excel workbook.

### 1.1 Product goals

-   Replace the need to navigate a large Excel workbook during training.
-   Preserve the coach's existing Excel-based workflow.
-   Automatically synchronize programming when the source workbook
    changes.
-   Make workout logging quick and reliable on a phone.
-   Preserve historical prescriptions and completed workout records.
-   Support unreliable gym connectivity through offline-capable logging.
-   Keep the initial product intentionally limited to one athlete and
    one coach.

### 1.2 Non-goals for the first release

-   A public multi-athlete SaaS platform.
-   Editing the coach's Excel workbook from the app.
-   Writing athlete performance data back into the coach's workbook.
-   Replacing the coach's programming methodology.
-   AI-generated training plans or coaching recommendations.
-   Video hosting or advanced video analysis.
-   Social features, leaderboards, or public profiles.

------------------------------------------------------------------------

## 2. Users and permissions

The first release has two user roles.

  -----------------------------------------------------------------------
  Role                                Main responsibilities
  ----------------------------------- -----------------------------------
  Coach                               Maintains the source workbook in
                                      Google Drive; reviews athlete
                                      feedback and performance

  Athlete                             Views assigned programming; logs
                                      completed workouts; reviews
                                      personal progress
  -----------------------------------------------------------------------

### 2.1 Permission model

**Coach** - Connects or authorizes access to the source workbook. -
Selects or changes the workbook being synchronized. - Views
synchronization status and import history. - Reviews planned workouts
and athlete-entered results. - Can access the athlete's training
history.

**Athlete** - Views the active training program and daily workouts. -
Records actual weights, reps, sets, effort ratings, and notes. - Marks
exercises and sessions complete. - Views historical workouts and
progress charts. - Can request a synchronization check.

The exact account ownership and login flow should be confirmed before
implementation. A practical initial setup is one coach account and one
athlete account, with role-based authorization.

------------------------------------------------------------------------

## 3. Core user journeys

### 3.1 Initial setup

1.  Coach or administrator signs in.
2.  The coach authorizes Google Drive access using Google OAuth 2.0.
3.  The coach selects the `.xlsx` workbook.
4.  The backend records the Google Drive file ID and metadata.
5.  The import pipeline downloads and inspects the workbook.
6.  The application presents a preview of detected worksheets and
    workout data.
7.  The coach confirms the mapping or import.
8.  The program is saved as the first version and becomes available to
    the athlete.

### 3.2 Automatic workbook update

1.  The coach edits and saves the workbook in Google Drive.
2.  Google Drive change detection signals that the file may have
    changed.
3.  The backend queues a synchronization job.
4.  The backend retrieves the latest file metadata and downloads the
    updated workbook.
5.  The parser extracts the workbook structure and workout data.
6.  Validation checks for missing or invalid values.
7.  The application creates a new program version.
8.  The new version is activated only after successful validation and
    import.
9.  The athlete sees the updated program and the latest synchronization
    time.

A failed import must not replace the currently active program.

### 3.3 Workout logging

1.  Athlete opens the app and sees the current training day.
2.  Athlete opens an exercise.
3.  Prescribed sets, reps, load, percentage, tempo, and effort target
    are displayed when available.
4.  Athlete records actual sets, reps, weight, effort rating, and notes.
5.  Entries are saved locally immediately and synchronized to the
    backend when online.
6.  Athlete completes the exercise and then the session.
7.  The session remains associated with the program version that
    prescribed it.

### 3.4 Coach review

1.  Coach signs in.
2.  Coach views recent completed sessions.
3.  Coach reviews actual performance against the prescription.
4.  Coach reads athlete notes and any supplied video links.
5.  Coach continues updating the Excel workbook as usual.

------------------------------------------------------------------------

## 4. Functional requirements

### 4.1 Google Drive integration

-   Connect to Google Drive through OAuth 2.0.
-   Allow the authorized coach to select one `.xlsx` file.
-   Persist the Drive file ID, file name, MIME type, last known modified
    time, and version metadata.
-   Detect changes using the Google Drive Changes API and push
    notifications where feasible.
-   Renew Drive watch channels before expiration.
-   Verify notifications and treat them as change signals, not as proof
    that a new file version is valid.
-   Retrieve fresh file metadata before downloading.
-   Download the latest workbook only when the relevant file has
    changed.
-   Support a manual "Sync now" action.
-   Show last successful sync, last attempted sync, and current sync
    status.
-   Handle revoked permissions, deleted files, expired watch channels,
    transient errors, and rate limits.
-   Do not expose OAuth refresh tokens to the Angular client.

**Important implementation note:** Google Drive push notification
channels expire and must be renewed. Notifications are not a complete
change history and may not contain the changed file itself. Use the
Drive Changes API or metadata checks to determine what changed. Include
a scheduled reconciliation job as a fallback in case a notification is
missed.

### 4.2 Excel workbook import

The parser must not assume that every worksheet is a workout.

-   Discover all worksheets and their names.
-   Inspect used ranges, headers, formulas, merged cells, hidden sheets,
    and blank rows.
-   Identify likely workout sheets and relevant ranges.
-   Preserve the original workbook as an immutable source artifact or
    retain sufficient metadata to retrieve it.
-   Normalize recognized workout data into the application's domain
    model.
-   Record source worksheet, cell/range references, and import warnings
    where practical.
-   Support a configurable worksheet/range mapping.
-   Provide an import preview before activating a new workbook version.
-   Report unsupported layouts and validation errors clearly.

The actual workbook must be inspected before finalizing parsing rules.
The parser should be adapted to the coach's real template rather than
assuming a generic spreadsheet layout.

### 4.3 Program and workout viewing

-   Display the active training block or program.
-   Display weeks, training days, and exercises in their intended order.
-   Display prescription details when present: sets, reps, load,
    percentage, RPE/RIR or other effort target, tempo, rest, and coach
    notes.
-   Display the source program version.
-   Allow navigation between previous and upcoming sessions.
-   Distinguish planned workouts from completed workouts.

### 4.4 Workout logging

For each performed set, support:

-   Set number.
-   Actual weight.
-   Actual repetitions.
-   Effort rating.
-   Optional notes.
-   Completion status.

At exercise level, support:

-   Exercise name.
-   Exercise order.
-   Optional substitutions or variations.
-   Exercise notes.
-   Completion status.

At session level, support:

-   Session date and start/end time (optional).
-   Overall session notes.
-   Session completion status.
-   Optional links to training videos.

The meaning of "RPR" must be confirmed from the coach's workbook and
training terminology. Do not silently treat RPR as RPE or RIR. The
effort-rating field should be configurable until the workbook clarifies
the intended scale.

### 4.5 History and analytics

Initial analytics should include:

-   Training calendar and completed-session history.
-   Squat, bench press, and deadlift history where those exercises are
    identified.
-   Prescribed versus performed sets, reps, and load.
-   Weekly and block-level training volume.
-   Estimated 1RM only when a chosen calculation method is explicitly
    configured.
-   Personal records based on clearly defined rules.
-   Exercise-specific history.

Analytics must distinguish measured values from estimates. Do not infer
missing weights, reps, or effort ratings.

### 4.6 Offline behavior

-   Cache the app shell and the athlete's relevant current program.
-   Allow workout logging when offline.
-   Store pending changes locally in IndexedDB.
-   Assign client-generated UUIDs to offline-created records.
-   Synchronize pending entries when connectivity returns.
-   Make synchronization idempotent to avoid duplicate sets or sessions.
-   Show pending, synced, and failed entries.
-   Never silently discard a locally saved workout entry.

Conflict policy: - Workout log entries should be append-oriented and use
stable IDs. - If the same record is edited on multiple devices, detect
the conflict and ask the user to resolve it or apply a documented
last-write policy. - A newly imported program must not overwrite
historical workout logs.

------------------------------------------------------------------------

## 5. Recommended technology stack

  -----------------------------------------------------------------------
  Layer                   Technology              Purpose
  ----------------------- ----------------------- -----------------------
  Mobile/web client       Angular                 Main application UI

  Mobile delivery         Angular PWA             Installable app and
                                                  offline shell

  Native packaging        Capacitor               Android/iOS app
  (optional later)                                packaging and native
                                                  APIs

  Backend                 ASP.NET Core Web API    Business logic and API

  Database                PostgreSQL              Relational application
                                                  data

  ORM                     Entity Framework Core   Data access and
                                                  migrations

  Excel parser            ClosedXML               Read `.xlsx` workbook
                                                  content

  Google integration      Google Drive API        File metadata,
                                                  download, change
                                                  detection

  Authentication          ASP.NET Core Identity + User sign-in and roles
                          Google OAuth            

  Background jobs         Hangfire or hosted      Sync, retries,
                          background services     reconciliation

  Offline storage         IndexedDB               Local workout queue and
                                                  cached data

  Charts                  Apache ECharts          Progress and training
                                                  analytics

  Deployment              Docker                  Consistent deployment

  Hosting                 Any suitable cloud or   API, database, and web
                          VPS                     hosting
  -----------------------------------------------------------------------

### 5.1 Why Angular PWA first

A PWA offers one Angular codebase for desktop and mobile, can be
installed on supported devices, and can support offline workout logging.
Capacitor can be introduced later if app-store distribution or native
capabilities become necessary.

PWA capabilities and installation behavior differ across browsers and
operating systems. Validate the required offline and installation
behavior on the actual phones used by the athlete and coach.

### 5.2 Why PostgreSQL

PostgreSQL provides relational constraints, transactions, indexing, and
JSON support. It is suitable for a small private application and leaves
room for future growth.

### 5.3 Why ClosedXML

ClosedXML is a practical .NET library for reading and writing `.xlsx`
workbooks. It avoids requiring Microsoft Excel to be installed on the
server. Validate support for the formulas, formatting, and workbook
features present in the coach's file.

------------------------------------------------------------------------

## 6. High-level architecture

``` text
                    Google Drive
                  Coach's .xlsx file
                         |
             Drive API / Change detection
                         |
                         v
             ASP.NET Core Sync Service
                         |
               Download latest workbook
                         |
                         v
                Excel Import Pipeline
             +-------------------------+
             | Workbook discovery      |
             | Worksheet inspection    |
             | Parsing and mapping     |
             | Validation              |
             | Import preview          |
             +-------------------------+
                         |
                         v
                  PostgreSQL
          +-----------------------------+
          | Program versions            |
          | Weeks, days, prescriptions  |
          | Exercises and set targets  |
          | Workout sessions and logs   |
          | Sync and import history     |
          +-----------------------------+
                         |
                    REST API
                         |
                         v
                  Angular PWA
          +-----------------------------+
          | Program and workout views   |
          | Workout logging             |
          | Offline IndexedDB queue     |
          | History and analytics       |
          +-----------------------------+
```

### 6.1 Backend components

Suggested logical modules:

-   `Authentication`: users, roles, sessions, authorization.
-   `DriveIntegration`: OAuth credentials, file selection, metadata,
    notifications.
-   `Synchronization`: change detection, job orchestration, retries,
    reconciliation.
-   `WorkbookImport`: workbook inspection, parsing, mapping, validation.
-   `Programming`: program versions, weeks, training days, exercises,
    prescriptions.
-   `WorkoutLogging`: sessions, performed exercises, performed sets,
    notes.
-   `Analytics`: volume, history, estimated performance metrics.
-   `Audit`: import events, program activation, and important changes.

These can initially live in one modular ASP.NET Core application. Do not
start with microservices.

------------------------------------------------------------------------

## 7. Database schema

Use PostgreSQL with UUID primary keys, UTC timestamps, foreign keys, and
appropriate unique constraints. The following is a logical schema; exact
column types and indexes should be finalized during implementation.

### 7.1 Entity relationship overview

``` text
Users
  |
  +----< UserRoles

GoogleDriveConnections
  |
  +----< DriveFiles
              |
              +----< SyncRuns
              |
              +----< WorkbookImports
                          |
                          +----< ImportWarnings

Programs
  |
  +----< ProgramVersions
              |
              +----< TrainingWeeks
                          |
                          +----< TrainingDays
                                      |
                                      +----< PrescribedExercises
                                                  |
                                                  +----< PrescribedSets

ProgramVersions
  |
  +----< WorkoutSessions
              |
              +----< PerformedExercises
                          |
                          +----< PerformedSets
```

### 7.2 `users`

Stores the athlete and coach accounts.

  Column          Type           Notes
  --------------- -------------- ---------------------------
  id              UUID           Primary key
  email           VARCHAR(320)   Unique
  display_name    VARCHAR(150)   Required
  password_hash   TEXT           If local login is enabled
  is_active       BOOLEAN        Default true
  created_at      TIMESTAMPTZ    Required
  updated_at      TIMESTAMPTZ    Required

Use ASP.NET Core Identity tables where appropriate rather than
implementing password handling yourself.

### 7.3 `user_roles`

  Column    Type          Notes
  --------- ------------- ----------------------
  user_id   UUID          FK to users
  role      VARCHAR(30)   `Coach` or `Athlete`

Unique constraint: `(user_id, role)`.

### 7.4 `google_drive_connections`

Stores the coach's authorized Drive connection.

  Column                    Type           Notes
  ------------------------- -------------- ---------------------------
  id                        UUID           Primary key
  user_id                   UUID           FK to users
  google_subject_id         VARCHAR(255)   Google account identifier
  encrypted_refresh_token   TEXT           Encrypted at rest
  granted_scopes            TEXT           Granted OAuth scopes
  connected_at              TIMESTAMPTZ    Required
  last_validated_at         TIMESTAMPTZ    Nullable
  revoked_at                TIMESTAMPTZ    Nullable

Security: - Request the narrowest Google Drive scopes that meet the
requirements. - Prefer access limited to files created/opened through
the app where feasible. - Encrypt refresh tokens using a managed key or
a protected application key. - Never return refresh tokens to the
browser. - Provide a disconnect/revoke flow.

### 7.5 `drive_files`

Represents the selected source workbook.

  Column              Type           Notes
  ------------------- -------------- ----------------------------------
  id                  UUID           Primary key
  connection_id       UUID           FK to google_drive_connections
  google_file_id      VARCHAR(255)   Drive file ID
  file_name           VARCHAR(500)   Original name
  mime_type           VARCHAR(255)   Expected Excel MIME type
  drive_modified_at   TIMESTAMPTZ    Latest known Drive modified time
  drive_version       VARCHAR(100)   Nullable; Drive version metadata
  checksum            VARCHAR(128)   Optional content hash
  is_active_source    BOOLEAN        Only one active source initially
  last_synced_at      TIMESTAMPTZ    Nullable
  created_at          TIMESTAMPTZ    Required

Unique constraint: `(connection_id, google_file_id)`.

### 7.6 `programs`

Represents the long-lived training program.

  Column              Type           Notes
  ------------------- -------------- ---------------------------------
  id                  UUID           Primary key
  name                VARCHAR(200)   Program name
  athlete_id          UUID           FK to users
  coach_id            UUID           FK to users
  active_version_id   UUID           Nullable FK to program_versions
  created_at          TIMESTAMPTZ    Required

### 7.7 `program_versions`

An immutable imported snapshot of programming.

  -----------------------------------------------------------------------
  Column                  Type                    Notes
  ----------------------- ----------------------- -----------------------
  id                      UUID                    Primary key

  program_id              UUID                    FK to programs

  drive_file_id           UUID                    FK to drive_files

  version_number          INTEGER                 Incrementing per
                                                  program

  source_drive_version    VARCHAR(100)            Nullable

  source_modified_at      TIMESTAMPTZ             Nullable

  content_hash            VARCHAR(128)            Detect identical
                                                  content

  import_status           VARCHAR(30)             `Pending`, `Validated`,
                                                  `Active`, `Failed`,
                                                  `Superseded`

  imported_at             TIMESTAMPTZ             Required

  activated_at            TIMESTAMPTZ             Nullable

  import_summary          JSONB                   Counts and summary
  -----------------------------------------------------------------------

Unique constraint: `(program_id, version_number)`.

Do not mutate an activated version's prescriptions. Import a new version
when the workbook changes.

### 7.8 `training_weeks`

  Column               Type           Notes
  -------------------- -------------- ------------------------
  id                   UUID           Primary key
  program_version_id   UUID           FK to program_versions
  week_number          INTEGER        Required
  name                 VARCHAR(150)   Nullable
  start_date           DATE           Nullable
  end_date             DATE           Nullable
  sort_order           INTEGER        Required

Unique constraint: `(program_version_id, week_number)`.

### 7.9 `training_days`

  Column             Type           Notes
  ------------------ -------------- ----------------------
  id                 UUID           Primary key
  training_week_id   UUID           FK to training_weeks
  day_number         INTEGER        Required
  name               VARCHAR(150)   Example: Squat Day
  scheduled_date     DATE           Nullable
  notes              TEXT           Nullable
  sort_order         INTEGER        Required

### 7.10 `prescribed_exercises`

  -----------------------------------------------------------------------
  Column                  Type                    Notes
  ----------------------- ----------------------- -----------------------
  id                      UUID                    Primary key

  training_day_id         UUID                    FK to training_days

  exercise_name           VARCHAR(200)            Required

  exercise_category       VARCHAR(50)             Optional: squat, bench,
                                                  deadlift, accessory

  variation               VARCHAR(200)            Nullable

  notes                   TEXT                    Nullable

  sort_order              INTEGER                 Required

  source_sheet            VARCHAR(200)            Nullable

  source_reference        VARCHAR(100)            Nullable cell/range
                                                  reference
  -----------------------------------------------------------------------

### 7.11 `prescribed_sets`

  Column                   Type           Notes
  ------------------------ -------------- -----------------------------------
  id                       UUID           Primary key
  prescribed_exercise_id   UUID           FK to prescribed_exercises
  set_number               INTEGER        Required
  target_reps              INTEGER        Nullable
  target_weight_kg         NUMERIC(7,2)   Nullable
  target_percentage        NUMERIC(5,2)   Nullable
  target_effort            NUMERIC(4,2)   Nullable
  effort_scale             VARCHAR(20)    Nullable; e.g. RPE/RIR/configured
  tempo                    VARCHAR(30)    Nullable
  rest_seconds             INTEGER        Nullable
  notes                    TEXT           Nullable

A prescription may specify weight, percentage, effort, or another
target. Do not require every field to be populated.

### 7.12 `workout_sessions`

An athlete's real attempt at a training day.

  Column               Type          Notes
  -------------------- ------------- -----------------------------------------
  id                   UUID          Primary key
  athlete_id           UUID          FK to users
  training_day_id      UUID          FK to training_days
  program_version_id   UUID          FK to program_versions
  session_date         DATE          Required
  started_at           TIMESTAMPTZ   Nullable
  completed_at         TIMESTAMPTZ   Nullable
  status               VARCHAR(30)   `NotStarted`, `InProgress`, `Completed`
  session_notes        TEXT          Nullable
  created_at           TIMESTAMPTZ   Required
  updated_at           TIMESTAMPTZ   Required

The session stores the exact program version used, so later program
changes cannot rewrite the historical context.

### 7.13 `performed_exercises`

  Column                   Type           Notes
  ------------------------ -------------- -------------------------------------
  id                       UUID           Primary key
  workout_session_id       UUID           FK to workout_sessions
  prescribed_exercise_id   UUID           Nullable FK to prescribed_exercises
  exercise_name_snapshot   VARCHAR(200)   Preserves historical name
  sort_order               INTEGER        Required
  status                   VARCHAR(30)    `Pending`, `Completed`, `Skipped`
  notes                    TEXT           Nullable
  video_url                TEXT           Nullable

The nullable prescription link allows future support for unplanned
exercises or substitutions.

### 7.14 `performed_sets`

  -----------------------------------------------------------------------
  Column                  Type                    Notes
  ----------------------- ----------------------- -----------------------
  id                      UUID                    Primary key

  performed_exercise_id   UUID                    FK to
                                                  performed_exercises

  client_record_id        UUID                    UUID generated by
                                                  client for offline
                                                  idempotency

  set_number              INTEGER                 Required

  actual_reps             INTEGER                 Nullable

  actual_weight_kg        NUMERIC(7,2)            Nullable

  actual_effort           NUMERIC(4,2)            Nullable

  effort_scale            VARCHAR(20)             Nullable

  completed               BOOLEAN                 Default false

  notes                   TEXT                    Nullable

  recorded_at             TIMESTAMPTZ             Required

  updated_at              TIMESTAMPTZ             Required
  -----------------------------------------------------------------------

Unique constraint: `(athlete_id or session scope, client_record_id)`;
implement the exact ownership scope using the parent relationship or an
explicit athlete ID column.

### 7.15 `sync_runs`

  ------------------------------------------------------------------------
  Column                   Type                    Notes
  ------------------------ ----------------------- -----------------------
  id                       UUID                    Primary key

  drive_file_id            UUID                    FK to drive_files

  trigger_type             VARCHAR(30)             `Notification`,
                                                   `Scheduled`, `Manual`

  status                   VARCHAR(30)             `Queued`, `Running`,
                                                   `Succeeded`, `Failed`,
                                                   `NoChange`

  started_at               TIMESTAMPTZ             Nullable

  completed_at             TIMESTAMPTZ             Nullable

  detected_drive_version   VARCHAR(100)            Nullable

  error_code               VARCHAR(100)            Nullable

  error_message            TEXT                    Nullable

  retry_count              INTEGER                 Default 0
  ------------------------------------------------------------------------

### 7.16 `workbook_imports` and `import_warnings`

`workbook_imports` records each parsing/import attempt.

  Column                   Type          Notes
  ------------------------ ------------- ---------------------------------
  id                       UUID          Primary key
  sync_run_id              UUID          FK to sync_runs
  program_version_id       UUID          Nullable FK to program_versions
  parser_version           VARCHAR(50)   Required
  status                   VARCHAR(30)   Required
  worksheet_count          INTEGER       Required
  recognized_sheet_count   INTEGER       Required
  imported_at              TIMESTAMPTZ   Required

`import_warnings` stores row-level or worksheet-level issues.

  Column               Type           Notes
  -------------------- -------------- ----------------------------
  id                   UUID           Primary key
  workbook_import_id   UUID           FK to workbook_imports
  sheet_name           VARCHAR(200)   Nullable
  cell_reference       VARCHAR(50)    Nullable
  severity             VARCHAR(20)    `Info`, `Warning`, `Error`
  message              TEXT           Required

### 7.17 Schema rules

-   Use foreign keys and transactions for all program imports.
-   Use `NUMERIC`, not floating-point types, for weights and
    percentages.
-   Store weight units explicitly or define a consistent
    application-wide unit. Initial default: kilograms.
-   Keep original source values or references when parsing ambiguous
    cells.
-   Use immutable program versions.
-   Keep actual performance separate from planned prescriptions.
-   Use UTC for timestamps and local dates for scheduled training days.
-   Add indexes for athlete/date, program/version, and parent-child
    lookup paths.
-   Add audit records for program activation and important
    synchronization actions.

------------------------------------------------------------------------

## 8. Synchronization design

### 8.1 Recommended mechanism

Use Google Drive push notifications with the Changes API, plus scheduled
reconciliation.

A notification indicates that Drive state may have changed. The backend
should then: 1. Validate the notification channel and resource
identifiers. 2. Query the Drive Changes API using a stored page token.
3. Confirm that the selected workbook changed. 4. Retrieve current file
metadata. 5. Compare its version, modified time, or content hash with
the last successful import. 6. Queue a single import job for the latest
version.

Do not assume one notification equals one file update. Notifications can
be duplicated, delayed, or missed.

### 8.2 Initial simpler implementation

For the first working release, scheduled polling is acceptable: - Check
the selected file's metadata periodically. - Compare the current
version/modified time to the last successful sync. - Download and import
only when changed. - Add push notifications after the core import
pipeline is reliable.

This reduces initial integration complexity while preserving the same
import architecture.

### 8.3 Import transaction

A workbook import should follow this sequence:

1.  Download to temporary storage.
2.  Compute a content hash.
3.  Skip import if content is unchanged.
4.  Parse into an intermediate representation.
5.  Validate the intermediate representation.
6.  Create a new `program_version` and its child records in a database
    transaction.
7.  Mark the new version validated.
8.  Activate it only after successful validation and any required coach
    confirmation.
9.  Mark the previous active version superseded.
10. Record the sync result and warnings.

If parsing or validation fails, retain the existing active program.

### 8.4 Change impact and athlete records

A new program version must not delete or modify: - Completed workout
sessions. - Performed sets. - Historical exercise snapshots. - Athlete
notes. - Historical program versions.

If a coach changes a workout that the athlete has already started, the
application should retain the original session's version and show that a
newer program exists.

------------------------------------------------------------------------

## 9. Excel parsing strategy

The workbook structure is currently unknown. Treat the first import as a
discovery exercise.

### 9.1 Discovery phase

Inspect: - Worksheet names and visibility. - Used ranges. - Header
rows. - Merged cells. - Formulas and cached values. - Repeated
weekly/day layouts. - Exercise names and aliases. -
Set/rep/weight/percentage columns. - Effort terminology and scales. -
Date and training-block conventions. - Hidden helper sheets and lookup
tables.

### 9.2 Intermediate representation

Do not map raw cells directly into database entities. First parse into a
normalized intermediate model, for example:

``` json
{
  "programName": "Training Block",
  "weeks": [
    {
      "weekNumber": 1,
      "days": [
        {
          "dayNumber": 1,
          "name": "Squat Day",
          "exercises": [
            {
              "name": "Competition Squat",
              "sets": [
                {
                  "setNumber": 1,
                  "reps": 5,
                  "weightKg": 100,
                  "percentage": null,
                  "effortTarget": null,
                  "effortScale": null
                }
              ]
            }
          ]
        }
      ]
    }
  ]
}
```

This is illustrative only. Actual fields and parsing rules must be based
on the real workbook.

### 9.3 Mapping strategy

Use a configurable mapping profile to associate: - Worksheet names or
patterns with training weeks/days. - Header labels with domain fields. -
Exercise aliases with canonical exercise names. - Cell ranges with
workout tables.

Keep source worksheet and cell references for traceability.

### 9.4 Validation examples

-   A set row has reps but no exercise name.
-   A weight is negative or not numeric.
-   A percentage is outside an accepted range.
-   Duplicate week/day identifiers exist.
-   A worksheet appears to contain a workout but cannot be parsed.
-   An effort value exists but its scale is unknown.

Warnings should be visible in the import preview. Critical errors should
prevent activation.

------------------------------------------------------------------------

## 10. API outline

Illustrative REST endpoints:

### Authentication and account

-   `GET /api/me`
-   `GET /api/auth/google`
-   `GET /api/auth/google/callback`
-   `POST /api/auth/logout`

### Google Drive

-   `GET /api/drive/files`
-   `POST /api/drive/source`
-   `GET /api/drive/source`
-   `POST /api/drive/sync`
-   `GET /api/drive/sync-runs`
-   `POST /api/drive/disconnect`

### Programs

-   `GET /api/programs/active`
-   `GET /api/programs/{programId}/versions`
-   `GET /api/program-versions/{versionId}`
-   `GET /api/program-versions/{versionId}/weeks`
-   `GET /api/training-days/{trainingDayId}`

### Workouts

-   `POST /api/workout-sessions`
-   `GET /api/workout-sessions`
-   `GET /api/workout-sessions/{sessionId}`
-   `PUT /api/workout-sessions/{sessionId}`
-   `POST /api/workout-sessions/{sessionId}/exercises`
-   `POST /api/performed-sets`
-   `PUT /api/performed-sets/{setId}`
-   `POST /api/workout-sessions/{sessionId}/complete`

### Analytics

-   `GET /api/analytics/overview`
-   `GET /api/analytics/exercises/{exerciseName}`
-   `GET /api/analytics/volume`
-   `GET /api/analytics/personal-records`

All endpoints must enforce role and resource authorization. The athlete
must not be able to select or activate a different source workbook
unless explicitly permitted.

------------------------------------------------------------------------

## 11. Frontend application structure

Suggested Angular feature organization:

``` text
src/app/
  core/
    auth/
    api/
    guards/
    interceptors/
    offline/
  shared/
    components/
    pipes/
    models/
  features/
    dashboard/
    program/
    workout/
    history/
    analytics/
    coach-review/
    drive-sync/
    settings/
```

### 11.1 Main screens

**Athlete** - Dashboard - Today's workout - Workout detail and set
logger - Training calendar - Exercise history - Analytics - Sync
status - Settings

**Coach** - Coach dashboard - Drive workbook connection - Import preview
and warnings - Sync history - Athlete workout review - Program version
history

### 11.2 Workout screen UX principles

-   Mobile-first layout.
-   Large tap targets suitable for use between sets.
-   Keep the current exercise and set visible.
-   Minimize typing; provide sensible defaults without inventing
    performance data.
-   Make prescribed and performed values visually distinct.
-   Save each set immediately.
-   Show offline and pending-sync states.
-   Prevent accidental loss when navigating away.
-   Support dark mode as an option.

------------------------------------------------------------------------

## 12. Security and privacy

-   Use HTTPS everywhere.
-   Use secure, HttpOnly, SameSite cookies for browser sessions where
    appropriate.
-   Apply CSRF protection when using cookie-based authentication.
-   Store Google refresh tokens encrypted at rest.
-   Request minimum necessary Drive scopes.
-   Validate OAuth state and redirect URIs.
-   Verify incoming Drive notification headers and channel identifiers.
-   Do not expose Google tokens to Angular.
-   Validate file ID ownership and authorization on the backend.
-   Restrict workbook size and processing time.
-   Treat workbook contents as untrusted input.
-   Avoid executing macros or external workbook content.
-   Keep secrets in environment-specific secret storage.
-   Log security-relevant events without logging tokens or sensitive
    workbook contents.
-   Provide account disconnection and token revocation.
-   Back up the database and test restoration.

------------------------------------------------------------------------

## 13. Reliability and operational requirements

-   Sync jobs must be idempotent.
-   Use retries with exponential backoff for transient Drive/API
    failures.
-   Prevent concurrent imports of the same source file.
-   Keep the last known-good program available during failures.
-   Track sync duration, result, and failure reason.
-   Provide a manual retry mechanism.
-   Run periodic reconciliation even when push notifications are
    enabled.
-   Monitor background job failures.
-   Apply database migrations through a controlled deployment process.
-   Maintain automated backups.

------------------------------------------------------------------------

## 14. Development roadmap

The roadmap is organized around validating the workbook before investing
in the full application.

### Phase 0 --- Workbook discovery and product decisions

**Deliverables** - Inspect the actual `.xlsx` workbook. - Document
worksheet types and layout patterns. - Identify workout tables and
formulas. - Confirm whether the effort metric is RPE, RIR, RPR, or
another scale. - Define exercise naming and aliases. - Produce a sample
normalized JSON representation. - Confirm coach/athlete account
ownership and Drive permissions.

**Exit criteria** - At least one representative training week can be
parsed accurately. - Ambiguous cells and unsupported layouts are
documented. - Coach approves the interpretation of the workbook.

### Phase 1 --- Foundation

**Deliverables** - ASP.NET Core solution and modular structure. -
Angular PWA shell. - PostgreSQL database and EF Core migrations. -
Authentication and Coach/Athlete roles. - Basic deployment
configuration. - API error handling and logging.

**Exit criteria** - Both users can sign in. - Role-based access is
enforced. - The application can be deployed and accessed securely.

### Phase 2 --- Google Drive integration

**Deliverables** - Google OAuth connection. - Drive file picker or
controlled file selection. - Save selected file ID. - Retrieve file
metadata and download workbook. - Manual sync endpoint and UI. - Sync
run history.

**Exit criteria** - Authorized backend can retrieve the selected
workbook. - Revoked access and missing files are handled safely. -
Tokens remain server-side and encrypted.

### Phase 3 --- Excel import pipeline

**Deliverables** - Worksheet discovery. - Workbook parser for the real
template. - Normalized intermediate model. - Validation and import
warnings. - Import preview. - Program version creation and activation. -
Duplicate-content detection.

**Exit criteria** - A representative workbook imports accurately. -
Invalid imports do not replace the active program. - Re-importing
unchanged content does not create duplicate versions.

### Phase 4 --- Workout experience

**Deliverables** - Program/week/day navigation. - Today's workout
screen. - Exercise and prescription display. - Set logging. - Session
completion. - Notes and effort ratings. - Training history.

**Exit criteria** - Athlete can complete and review a workout on a
phone. - Actual performance is separate from planned programming. -
Historical sessions remain intact after a program update.

### Phase 5 --- Automatic synchronization

**Deliverables** - Drive Changes API integration. - Push notification
channel setup and renewal. - Notification validation. - Background sync
jobs. - Scheduled reconciliation. - Retry and failure handling. -
Athlete-facing sync status.

**Exit criteria** - A coach workbook update triggers a new import
without manual upload. - Duplicate notifications do not create duplicate
imports. - Failed imports preserve the last good program. - Missed
notifications are recovered by reconciliation.

### Phase 6 --- Offline logging and analytics

**Deliverables** - PWA installation and caching. - IndexedDB workout
queue. - Offline set logging. - Safe retry and conflict handling. -
Progress charts and training volume. - Exercise history and personal
records.

**Exit criteria** - Athlete can record a workout without internet. -
Pending records sync once connectivity returns. - No duplicate or
silently lost workout records occur in tested scenarios.

### Phase 7 --- Polish and release

**Deliverables** - Responsive UI and accessibility pass. - Dark mode. -
Security review. - Backup and restore test. - Error monitoring. -
Production deployment. - User acceptance testing with coach and athlete.

------------------------------------------------------------------------

## 15. Testing strategy

### Unit tests

-   Workbook worksheet discovery.
-   Header and cell mapping.
-   Exercise and set parsing.
-   Weight/percentage parsing.
-   Effort scale handling.
-   Validation rules.
-   Program version creation.
-   Analytics calculations.

### Integration tests

-   Google OAuth callback and token storage.
-   Drive file metadata and download.
-   Changes API processing.
-   Sync job idempotency.
-   Database transaction rollback.
-   Import failure preserving active version.
-   Role-based API authorization.

### End-to-end tests

-   Coach connects Drive and selects workbook.
-   Athlete sees imported program.
-   Athlete logs a complete session.
-   Coach updates workbook.
-   New version is imported and displayed.
-   Historical workout remains unchanged.
-   Athlete logs while offline and syncs later.

### Test workbook fixtures

Maintain sanitized test workbooks that cover: - Multiple training
weeks. - Different worksheet layouts. - Hidden worksheets. - Merged
cells. - Formula cells. - Blank rows and notes. - Missing values. -
Invalid set prescriptions. - A workbook with no meaningful changes.

------------------------------------------------------------------------

## 16. Key product decisions and open questions

These should be resolved during Phase 0 rather than guessed.

1.  **Effort terminology:** What exactly does the workbook mean by RPR?
    Is it RPE, RIR, or a distinct metric?
2.  **Workbook layout:** Does each sheet represent a week, a day, an
    exercise, or something else?
3.  **Program updates:** Should a valid new workbook version activate
    automatically, or require coach confirmation?
4.  **Historical sessions:** If a coach changes a workout after the
    athlete has started it, should the athlete finish using the original
    prescription? Recommended: yes.
5.  **Workout scheduling:** Are training days tied to fixed calendar
    dates or simply ordered days within a week?
6.  **Weight units:** Are all prescriptions in kilograms?
7.  **Drive ownership:** Is the workbook owned by the coach, shared with
    the athlete, or stored in a shared drive?
8.  **Login:** Should both users sign in with Google, or should the app
    support separate email/password accounts?
9.  **Video links:** Should the athlete attach Google Drive, YouTube
    unlisted, or other video links for coach review?

------------------------------------------------------------------------

## 17. MVP acceptance criteria

The first usable release is complete when:

-   Coach can connect Google Drive and select the existing `.xlsx`
    workbook.
-   The backend can inspect and import the agreed workbook structure.
-   The athlete can view the active training program on a phone.
-   The athlete can record actual sets, reps, weights, and the agreed
    effort metric.
-   Workout records are saved independently of the source workbook.
-   A coach workbook update is detected and imported automatically.
-   The app shows synchronization status and import errors.
-   A failed import cannot destroy the last valid program.
-   Program updates do not alter completed workout history.
-   Both users can access only the features and data permitted by their
    roles.

------------------------------------------------------------------------

## 18. Recommended implementation order

Do not begin by building every dashboard or chart.

The highest-risk part is understanding and reliably importing the
coach's workbook. The recommended order is:

1.  Inspect the real workbook and write a parser for one representative
    training week.
2.  Define the normalized workout model and database relationships.
3.  Build the import preview and versioning mechanism.
4.  Connect Google Drive and retrieve the workbook.
5.  Build the workout logger in Angular.
6.  Add automatic Drive change detection.
7.  Add offline logging.
8.  Add analytics and visual polish.

**The first technical milestone should be:** Given the coach's real
`.xlsx` file, the backend can produce an accurate, validated JSON
representation of the training program. Everything else depends on
getting this right.

------------------------------------------------------------------------

## 19. Reference documentation

Use official documentation during implementation:

-   [Angular documentation](https://angular.dev/)
-   [Angular service workers /
    PWA](https://angular.dev/ecosystem/service-workers)
-   [Capacitor documentation](https://capacitorjs.com/docs)
-   [ASP.NET Core
    documentation](https://learn.microsoft.com/aspnet/core/)
-   [Entity Framework Core](https://learn.microsoft.com/ef/core/)
-   [Npgsql EF Core provider](https://www.npgsql.org/efcore/)
-   [ClosedXML documentation](https://docs.closedxml.io/)
-   [Google Drive
    API](https://developers.google.com/workspace/drive/api/guides/about-sdk)
-   [Google Drive push
    notifications](https://developers.google.com/workspace/drive/api/guides/push)
-   [Google Drive Changes
    API](https://developers.google.com/workspace/drive/api/guides/manage-changes)
-   [Google OAuth
    2.0](https://developers.google.com/identity/protocols/oauth2)
-   [PostgreSQL documentation](https://www.postgresql.org/docs/)
-   [Hangfire documentation](https://docs.hangfire.io/)

------------------------------------------------------------------------

**End of specification.**
