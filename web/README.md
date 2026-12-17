# Power Buddy web

Angular app for coaches and athletes. Talks to the ASP.NET Core API in `../src/PowerBuddy.Api`.

## Run locally

1. Start the API (`dotnet run --project ../src/PowerBuddy.Api --urls http://localhost:5077`).
2. `npm install`, then `npm start`. The dev server proxies `/api` to the API (`proxy.conf.json`).
3. Open http://localhost:4200.

## Tests and build

- `npm test`: unit tests (Vitest).
- `npm run build`: production build with the service worker (PWA).

## Structure (spec section 11)

```
src/app/
  core/          app-wide plumbing: API models and endpoints, auth state,
                 CSRF token, guards, HTTP interceptors
  shared/        shell layout, pure utilities (dates, formatting)
  features/
    auth/        sign-in
    athlete/     dashboard, training day, workout session (set logging)
    coach/       athletes, workbook import (preview, then confirm), sessions
```

Rules that keep it maintainable:

- Feature screens are lazy-loaded per role (`app.routes.ts`).
- Screens call feature services; services call `HttpClient` with paths from `core/api/endpoints.ts`.
- Business rules that can be tested without the DOM are pure functions (`set-rows.ts`).
- The API enforces roles and ownership. Route guards only keep the screens apart.
- No Google tokens or other secrets reach this app (spec section 12).

## Not built yet

- Offline queue and pending-sync states (Phase 6, IndexedDB).
- Charts with Apache ECharts and analytics screens (Phases 6–7).
- Dark mode (Phase 7).
- Drive connection screens for the coach.
