# Power Buddy web

Angular app for coaches and athletes. Talks to the ASP.NET Core API in `../src/PowerBuddy.Api`.

## Run locally

1. Start the API (`dotnet run --project ../src/PowerBuddy.Api --urls http://localhost:5077`).
2. `npm install`, then `npm start`. The dev server proxies `/api` to the API (`proxy.conf.json`).
3. Open http://localhost:4200.

## Tests and build

- `npm test`: unit tests (Vitest).
- `npm run build`: production build with the service worker (PWA).

## Offline reads

The dashboard (program and sessions), the training day and a workout's session are kept on the
device in IndexedDB. Each copy is keyed by the signed-in user. When the network is down, the copy
is shown with a note. `ReadCacheService` does the network-first read.

## Structure (spec section 11)

```
src/app/
  core/          app-wide plumbing: API models and endpoints, auth state,
                 CSRF token, guards, HTTP interceptors
  shared/        shell layout, pure utilities (dates, formatting)
  features/
    auth/        sign-in
    athlete/     dashboard, training day, workout session (set logging)
    coach/       athletes, workbook import (preview, then confirm), sessions,
                 Google Drive workbook (connect, select, sync, history)
    analytics/   weekly volume and prescribed-versus-performed charts (ECharts),
                 shared by the athlete and the coach's view of an athlete
```

Rules that keep it maintainable:

- Feature screens are lazy-loaded per role (`app.routes.ts`).
- Screens call feature services; services call `HttpClient` with paths from `core/api/endpoints.ts`.
- Business rules that can be tested without the DOM are pure functions (`set-rows.ts`).
- The API enforces roles and ownership. Route guards only keep the screens apart.
- No Google tokens or other secrets reach this app (spec section 12).
- Colors for charts are the validated palette steps in `src/styles.scss`. Light and dark values
  come from the same palette; dark mode follows the device setting (`prefers-color-scheme`).
  Each chart has a table beside it (the light-mode orange sits below 3:1 contrast).

## Not built yet

- Offline: starting a new workout needs a connection. Each set refers to an exercise id the
  server creates, so a workout cannot be started on the device yet. A workout already started
  today opens from the device copy.
- The Google Drive connect button sends the coach through Google and back to the API's
  `/api/drive/connected`, which answers with JSON rather than returning to this app.
