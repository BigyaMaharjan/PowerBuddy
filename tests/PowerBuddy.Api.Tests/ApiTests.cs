using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Hangfire;
using Hangfire.Storage;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using PowerBuddy.Api.Auth;
using PowerBuddy.Api.DriveIntegration;
using Xunit;

namespace PowerBuddy.Api.Tests;

// End-to-end API checks against a real PostgreSQL. Needs the fixture database; otherwise each test is skipped.
[Collection("api")]
public sealed class ApiTests(ApiFixture fixture)
{
    private const string CoachEmail = "coach@test.local";
    private const string AthleteEmail = "athlete@test.local";
    private const string OtherAthleteEmail = "athlete2@test.local";

    private static readonly WebApplicationFactoryClientOptions Https = new() { BaseAddress = new Uri("https://localhost") };

    [SkippableFact]
    public async Task Anonymous_request_is_unauthorized_not_redirected()
    {
        Skip.IfNot(fixture.Available, fixture.UnavailableReason);
        var client = fixture.Factory!.CreateClient(Https);

        var response = await client.GetAsync("/api/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [SkippableFact]
    public async Task Wrong_password_is_rejected()
    {
        Skip.IfNot(fixture.Available, fixture.UnavailableReason);
        var client = await WithCsrfAsync(fixture.Factory!.CreateClient(Https));

        var response = await client.PostAsJsonAsync("/api/auth/login", new { email = "nobody@test.local", password = "Wrong-Password-123" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [SkippableFact]
    public async Task Unsafe_request_without_csrf_token_is_refused()
    {
        Skip.IfNot(fixture.Available, fixture.UnavailableReason);
        var client = fixture.Factory!.CreateClient(Https);

        var response = await client.PostAsJsonAsync("/api/auth/login", new { email = "x@test.local", password = "Wrong-Password-123" });

        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.NotEqual(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // One ordered scenario, because each step depends on the data the previous step created.
    [SkippableFact]
    public async Task Coach_imports_and_athlete_logs_workout_with_ownership_and_history_rules()
    {
        Skip.IfNot(fixture.Available, fixture.UnavailableReason);
        var factory = fixture.Factory!;

        await fixture.CreateUserAsync(Roles.Coach, CoachEmail);
        var athleteId = await fixture.CreateUserAsync(Roles.Athlete, AthleteEmail);
        var coach = await LoginAsync(CoachEmail);
        var athlete = await LoginAsync(AthleteEmail);

        // Only the coach may upload.
        var forbidden = await athlete.PostAsync($"/api/imports/upload?athleteId={athleteId}", Upload(ApiFixture.Workbook(80)));
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        var first = await coach.PostAsync($"/api/imports/upload?athleteId={athleteId}", Upload(ApiFixture.Workbook(80)));
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var firstOutcome = await first.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Succeeded", firstOutcome.GetProperty("status").GetString());
        Assert.Equal(2, firstOutcome.GetProperty("versionsActivated").GetInt32());

        // The athlete sees the program and can drill down to a training day.
        var programs = await athlete.GetFromJsonAsync<JsonElement[]>("/api/programs/active");
        var build = programs!.Single(p => p.GetProperty("name").GetString() == "BUILD");
        var programId = build.GetProperty("id").GetGuid();
        var versions = await athlete.GetFromJsonAsync<JsonElement[]>($"/api/programs/{programId}/versions");
        Assert.Single(versions!);
        Assert.Equal("Active", versions![0].GetProperty("status").GetString());
        var versionId = versions[0].GetProperty("id").GetGuid();
        var version = await athlete.GetFromJsonAsync<JsonElement>($"/api/program-versions/{versionId}");
        var dayId = version.GetProperty("weeks")[0].GetProperty("days")[0].GetProperty("id").GetGuid();
        var day = await athlete.GetFromJsonAsync<JsonElement>($"/api/training-days/{dayId}");
        Assert.Equal(2, day.GetProperty("exercises")[0].GetProperty("sets").GetArrayLength());

        // Uploading identical content does not create a new version.
        var unchanged = await coach.PostAsync($"/api/imports/upload?athleteId={athleteId}", Upload(ApiFixture.Workbook(80)));
        var unchangedOutcome = await unchanged.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("NoChange", unchangedOutcome.GetProperty("status").GetString());

        // Start a session. It snapshots the exercise list and pins the program version.
        var created = await athlete.PostAsJsonAsync("/api/workout-sessions", new { trainingDayId = dayId, sessionDate = "2026-12-20" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var session = await created.Content.ReadFromJsonAsync<JsonElement>();
        var sessionId = session.GetProperty("session").GetProperty("id").GetGuid();
        var pinnedVersion = session.GetProperty("session").GetProperty("programVersionId").GetGuid();
        var performedExerciseId = session.GetProperty("exercises")[0].GetProperty("id").GetGuid();

        // An offline retry with the same client id updates the one row. It never adds a second.
        var setBody = new
        {
            clientRecordId = Guid.NewGuid(), performedExerciseId, setNumber = 1,
            actualReps = 5, actualWeightKg = 100.0m, actualEffort = 8.0m, effortScale = "RPE", completed = true, notes = (string?)null, recordedAt = (DateTimeOffset?)null,
        };
        var firstSet = await athlete.PostAsJsonAsync("/api/performed-sets", setBody);
        Assert.Equal(HttpStatusCode.Created, firstSet.StatusCode);
        var retry = await athlete.PostAsJsonAsync("/api/performed-sets", setBody);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal(
            (await firstSet.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid(),
            (await retry.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());

        var detail = await athlete.GetFromJsonAsync<JsonElement>($"/api/workout-sessions/{sessionId}");
        Assert.Single(detail.GetProperty("exercises")[0].GetProperty("sets").EnumerateArray());

        // A changed workbook creates a new version. The session keeps the version it was started against.
        var changed = await coach.PostAsync($"/api/imports/upload?athleteId={athleteId}", Upload(ApiFixture.Workbook(85)));
        Assert.Equal("Succeeded", (await changed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());
        var afterImport = await athlete.GetFromJsonAsync<JsonElement>($"/api/workout-sessions/{sessionId}");
        Assert.Equal(pinnedVersion, afterImport.GetProperty("session").GetProperty("programVersionId").GetGuid());

        // Another athlete cannot see or change this session, and gets the same answer as for a missing one.
        await fixture.CreateUserAsync(Roles.Athlete, OtherAthleteEmail);
        var other = await LoginAsync(OtherAthleteEmail);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/workout-sessions/{sessionId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"/api/workout-sessions/{sessionId}/complete", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/training-days/{dayId}")).StatusCode);

        // The coach can review sessions but cannot start or write one.
        Assert.Equal(HttpStatusCode.OK, (await coach.GetAsync($"/api/workout-sessions/{sessionId}")).StatusCode);
        var coachWrite = await coach.PostAsJsonAsync("/api/workout-sessions", new { trainingDayId = dayId, sessionDate = "2026-12-21" });
        Assert.Equal(HttpStatusCode.Forbidden, coachWrite.StatusCode);

        var completed = await athlete.PostAsync($"/api/workout-sessions/{sessionId}/complete", null);
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        Assert.Equal("Completed", (await completed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("session").GetProperty("status").GetString());

        // Analytics runs its SQL (AnalyticsRepository) against PostgreSQL. The logged set must come back.
        var weekly = await athlete.GetFromJsonAsync<JsonElement>("/api/analytics/weekly-volume");
        Assert.True(weekly.GetArrayLength() > 0);
        var comparison = await athlete.GetAsync($"/api/analytics/sessions/{sessionId}/comparison");
        Assert.Equal(HttpStatusCode.OK, comparison.StatusCode);

        // The trend row for the logged exercise: block and week come from the pinned version, the completed set is counted.
        var trends = (await athlete.GetFromJsonAsync<JsonElement[]>("/api/analytics/trends"))!;
        var trend = Assert.Single(trends, t => t.GetProperty("sessionId").GetGuid() == sessionId);
        Assert.True(trend.GetProperty("prescribedSets").GetInt32() > 0);
        Assert.Equal(1, trend.GetProperty("completedSets").GetInt32());
        Assert.Equal(100m, trend.GetProperty("performedMaxWeightKg").GetDecimal());
    }

    // Without a Google connection, sync is refused and the callback has no token to store.
    [SkippableFact]
    public async Task Hangfire_dashboard_is_for_coaches_only()
    {
        Skip.IfNot(fixture.Available, fixture.UnavailableReason);
        await fixture.CreateUserAsync(Roles.Coach, "jobs-coach@test.local");
        await fixture.CreateUserAsync(Roles.Athlete, "jobs-athlete@test.local");

        var anonymous = await fixture.Factory!.CreateClient(Https).GetAsync("/hangfire");
        var athlete = await (await LoginAsync("jobs-athlete@test.local")).GetAsync("/hangfire");
        var coach = await (await LoginAsync("jobs-coach@test.local")).GetAsync("/hangfire");

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, athlete.StatusCode);
        Assert.Equal(HttpStatusCode.OK, coach.StatusCode);

        // The scheduled Drive sync is registered on startup.
        using var storage = fixture.Factory.Services.GetRequiredService<JobStorage>().GetConnection();
        var job = Assert.Single(storage.GetRecurringJobs(), j => j.Id == DriveSyncJob.Id);
        Assert.Equal("*/15 * * * *", job.Cron);
    }

    [SkippableFact]
    public async Task Drive_sync_and_callback_are_refused_without_a_google_connection()
    {
        Skip.IfNot(fixture.Available, fixture.UnavailableReason);
        await fixture.CreateUserAsync(Roles.Coach, "drive-coach@test.local");
        var athleteId = await fixture.CreateUserAsync(Roles.Athlete, "drive-athlete@test.local");
        var coach = await LoginAsync("drive-coach@test.local");

        var sync = await coach.PostAsync($"/api/drive/sync?athleteId={athleteId}", null);
        Assert.Equal(HttpStatusCode.Conflict, sync.StatusCode);

        var callback = await coach.GetAsync("/api/drive/connected");
        Assert.Equal(HttpStatusCode.BadRequest, callback.StatusCode);

        var status = await coach.GetFromJsonAsync<JsonElement>($"/api/drive/status?athleteId={athleteId}");
        Assert.False(status.GetProperty("connected").GetBoolean());
        var runs = await coach.GetFromJsonAsync<JsonElement[]>($"/api/drive/sync-runs?athleteId={athleteId}");
        Assert.Empty(runs!);
    }

    // One coach, many athletes: the coach creates accounts, and each athlete sees only their own.
    [SkippableFact]
    public async Task Coach_creates_athletes_who_can_only_see_their_own_data()
    {
        Skip.IfNot(fixture.Available, fixture.UnavailableReason);
        await fixture.CreateUserAsync(Roles.Coach, "many-coach@test.local");
        var coach = await LoginAsync("many-coach@test.local");

        var created = await coach.PostAsJsonAsync("/api/athletes",
            new { email = "many-athlete@test.local", displayName = "Many Athlete", password = ApiFixture.Password });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var athlete = await created.Content.ReadFromJsonAsync<JsonElement>();

        var listed = await coach.GetFromJsonAsync<JsonElement[]>("/api/athletes");
        Assert.Contains(listed!, a => a.GetProperty("id").GetGuid() == athlete.GetProperty("id").GetGuid());

        var athleteClient = await LoginAsync("many-athlete@test.local");
        var forbidden = await athleteClient.GetAsync("/api/athletes");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [SkippableFact]
    public async Task Import_preview_reports_sheets_and_refuses_athletes()
    {
        Skip.IfNot(fixture.Available, fixture.UnavailableReason);
        await fixture.CreateUserAsync(Roles.Coach, "preview-coach@test.local");
        await fixture.CreateUserAsync(Roles.Athlete, "preview-athlete@test.local");
        var coach = await LoginAsync("preview-coach@test.local");
        var athlete = await LoginAsync("preview-athlete@test.local");

        var forbidden = await athlete.PostAsync("/api/imports/preview", Upload(ApiFixture.Workbook(80)));
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        var response = await coach.PostAsync("/api/imports/preview", Upload(ApiFixture.Workbook(80)));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var preview = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(preview.GetProperty("canActivate").GetBoolean());
        Assert.Equal(2, preview.GetProperty("sheets").GetArrayLength());
    }

    [SkippableFact]
    public async Task Previewed_workbook_activates_only_on_confirm_and_only_once()
    {
        Skip.IfNot(fixture.Available, fixture.UnavailableReason);
        await fixture.CreateUserAsync(Roles.Coach, "confirm-coach@test.local");
        await fixture.CreateUserAsync(Roles.Coach, "confirm-other-coach@test.local");
        var athleteId = await fixture.CreateUserAsync(Roles.Athlete, "confirm-athlete@test.local");
        var coach = await LoginAsync("confirm-coach@test.local");
        var otherCoach = await LoginAsync("confirm-other-coach@test.local");

        var preview = await (await coach.PostAsync("/api/imports/preview", Upload(ApiFixture.Workbook(80)))).Content.ReadFromJsonAsync<JsonElement>();
        var token = preview.GetProperty("previewToken").GetGuid();
        var url = $"/api/imports/confirm?athleteId={athleteId}&previewToken={token}";

        // Another coach cannot use someone else's preview, and the refusal does not spend it.
        Assert.Equal(HttpStatusCode.BadRequest, (await otherCoach.PostAsync(url, null)).StatusCode);

        var confirmed = await coach.PostAsync(url, null);
        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        Assert.Equal("Succeeded", (await confirmed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());

        // A preview works once.
        Assert.Equal(HttpStatusCode.BadRequest, (await coach.PostAsync(url, null)).StatusCode);
    }

    // Antiforgery tokens are bound to the signed-in user, so this must run again after every sign-in.
    private static async Task<HttpClient> WithCsrfAsync(HttpClient client)
    {
        var csrf = await client.GetFromJsonAsync<JsonElement>("/api/auth/csrf");
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrf.GetProperty("token").GetString());
        return client;
    }

    private async Task<HttpClient> LoginAsync(string email)
    {
        var client = fixture.Factory!.CreateClient(Https);
        await WithCsrfAsync(client);
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password = ApiFixture.Password });
        response.EnsureSuccessStatusCode();
        return await WithCsrfAsync(client);
    }

    private static MultipartFormDataContent Upload(byte[] workbook)
    {
        var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(workbook), "file", "program.xlsx");
        return content;
    }
}
