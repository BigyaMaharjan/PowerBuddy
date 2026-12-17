# Power Buddy

A training app for a powerlifter and their coach. The coach keeps writing the program in their Excel workbook on Google Drive. Power Buddy imports it, shows each session on the athlete's phone, and records what they actually lifted.

<p>
  <img src="docs/screenshots/02-training.png" width="200" alt="Training block with this week's workouts">
  <img src="docs/screenshots/04-workout.png" width="200" alt="Logging a workout set by set">
  <img src="docs/screenshots/05-progress.png" width="200" alt="Weekly volume and personal records">
  <img src="docs/screenshots/09-coach-athletes.png" width="200" alt="Coach view of their athletes">
</p>

## What it does

**Athletes**
- See the current block (for example BUILD or RESET) week by week, with each day's prescribed sets.
- Log reps, weight and RPE for each set, with a rest timer and a plate calculator.
- Look back at past workouts and track weekly volume and personal records.

**Coaches**
- Add athletes and review their logged workouts.
- See each athlete's progress.
- Sync the workbook from Google Drive. A Hangfire job checks for edits every 15 minutes and imports only what changed; a coach can also sync on demand. A new import never overwrites what was already logged.

## Repository layout

| Path | What it is |
|------|------------|
| `src/PowerBuddy.Api` | ASP.NET Core API (.NET 10, EF Core, PostgreSQL): auth, programs, workouts, analytics, Drive sync |
| `src/PowerBuddy.WorkbookImport` | Parses the coach's `.xlsx` workbook (ClosedXML) into programs |
| `tests/` | xUnit tests for the API and the importer, run against a real PostgreSQL database |
| `mobile/` | Flutter app (Android now; iOS builds need a Mac). See [mobile/README.md](mobile/README.md) |
| `spec.md` | Product and technical specification |
| `docs/next-steps.md` | What is done and what is left |
| `scripts/backup.sh` | Database backup |

## Getting started

### 1. Run the API

**With Docker** (API, PostgreSQL and the Seq log viewer):

```sh
cp .env.example .env    # fill in the seed accounts and SEQ_ADMIN_PASSWORD
docker compose up --build
```

The API runs at http://localhost:8080 and Seq at http://localhost:8081.

**Without Docker** (needs .NET 10 SDK and PostgreSQL 16 running locally):

Set `ConnectionStrings:Default` to your PostgreSQL connection string with `dotnet user-secrets`, then:

```sh
dotnet user-secrets --project src/PowerBuddy.Api set "Seed:Coach:Email" "coach@example.com"
dotnet user-secrets --project src/PowerBuddy.Api set "Seed:Coach:Password" "<12+ characters>"
dotnet run --project src/PowerBuddy.Api --urls http://0.0.0.0:5038
```

The API applies database migrations on startup and schedules the Drive sync job. Signed-in coaches can watch it at `/hangfire`; set `Drive:SyncCron` to change how often it runs. In Development, it creates the seed coach and athlete accounts and serves Swagger at `/swagger`.

### 2. Run the app

Requires Flutter and the Android SDK.

```sh
cd mobile
flutter run                    # on a connected phone or emulator
flutter build apk --release    # or build an APK to install
```

On the sign-in screen, open **Server** and enter the API address: `http://10.0.2.2:5038` from the emulator, or `http://<your PC's IP>:5038` from a phone on the same Wi-Fi.

### 3. Google Drive (optional)

To sync the workbook from Drive, create an OAuth client in Google Cloud Console, enable the Drive API and add the redirect URI `https://<host>/signin-google-drive`. Then set `Google:ClientId` and `Google:ClientSecret`, as user-secrets or in `.env`.

## Tests

```sh
dotnet test PowerBuddy.slnx           # needs the powerbuddy_test and powerbuddy_api_test databases
cd mobile && flutter test
```

CI (`.github/workflows/ci.yml`) runs the .NET tests against PostgreSQL, builds the Docker image, and fails if any secret or workbook file is tracked.

## Status

The API and the Android app work end to end. Not done yet:

- Workbook upload, preview, and Drive connect in the app (these work through the API).
- Offline logging.
- Play Store release: a signing key and an app icon.

Workbooks, `.env` files and keys are git-ignored on purpose. Never commit an athlete's workbook.
