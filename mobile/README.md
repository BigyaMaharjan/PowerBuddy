# Power Buddy mobile (Flutter)

Android and iOS app for the Power Buddy API. Athletes see their program, log workouts set by set, and track progress. Coaches add athletes, review workouts, see each athlete's progress, and run a Drive sync.

## What is installed on this PC

| Tool | Where |
|------|-------|
| Flutter 3.50.3 (includes Dart) | `D:\dev\flutter` (`D:\dev\flutter\bin` is on your user PATH) |
| JDK 21 (Temurin) | `D:\dev\jdk` |
| Android SDK (platform 36, build tools, adb) | `D:\dev\android` |

Run `flutter doctor` to see what is ready. iOS builds need a Mac with Xcode.

## Run it

1. Start the API so a phone can reach it (from the repo root):
   `dotnet run --project src/PowerBuddy.Api --urls http://0.0.0.0:5038`
   Windows Firewall may ask to allow it: allow it on private networks.
2. Connect an Android phone with USB debugging on (Settings > About phone > tap "Build number" 7 times, then Developer options > USB debugging).
3. In this folder: `flutter run`
4. On the sign-in screen, open **Server** and enter `http://<your PC's IP>:5038` (find the IP with `ipconfig`, "IPv4 Address"). The Android emulator uses `http://10.0.2.2:5038`, the default.

Or install the built APK: `flutter build apk --release`, then copy `build/app/outputs/flutter-apk/app-release.apk` to the phone and open it.

## Code map

- `lib/api.dart` - HTTP client: cookie session (kept in secure storage), antiforgery token, ProblemDetails errors.
- `lib/logic.dart` - formatting, client ids, and set rows (prescribed + logged sets).
- `lib/widgets.dart` - shared loader, empty/error views, stat tiles, phone/tablet navigation.
- `lib/screens/` - sign-in, athlete (training, day, workout, history, progress), coach (athletes, workouts, athlete detail with Drive).

## Tests

- `flutter test` - unit and widget tests.
- Against a running API: set `PB_API=http://127.0.0.1:5038`, `PB_COACH=email:password` and/or `PB_LIFTER=email:password` (an athlete with an imported program), then `flutter test test/api_live_test.dart`. The lifter test logs and completes a workout, so use a test database.

## Screenshots

`SHOTS=1 flutter test test/screenshots --update-goldens` (PowerShell: `$env:SHOTS='1'`, then the command) draws each screen with sample data into `test/screenshots/out/`.

## Not in the app yet

Workbook upload and preview, Google Drive connect and file selection (use the API for those), offline logging, and the trends endpoint.
