using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PowerBuddy.Api.Auth;
using PowerBuddy.Api.Persistence;
using Xunit;

namespace PowerBuddy.Api.Tests;

// A dedicated database that is dropped and rebuilt for every run, so tests never see leftover accounts or programs.
// Set POWERBUDDY_API_TEST_DB to override. The database must exist and be owned by the test user,
// e.g. CREATE DATABASE powerbuddy_api_test OWNER powerbuddy;
public sealed class ApiFixture : IDisposable
{
    public const string Password = "Correct-Horse-Battery-1";

    private static readonly string ConnectionString =
        Environment.GetEnvironmentVariable("POWERBUDDY_API_TEST_DB")
        ?? "Host=localhost;Port=5432;Database=powerbuddy_api_test;Username=powerbuddy;Password=powerbuddy_dev";

    public WebApplicationFactory<Program>? Factory { get; }

    public ApiFixture()
    {
        try { ResetDatabase(); }
        catch (Exception ex) { UnavailableReason = ex.Message; return; }
        Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
            b.UseSetting("ConnectionStrings:Default", ConnectionString));
        // Start the host now, so role seeding has run before any test looks at roles.
        _ = Factory.Services;
    }

    public bool Available => Factory is not null;

    public string? UnavailableReason { get; private set; }

    public async Task<Guid> CreateUserAsync(string role, string email)
    {
        using var scope = Factory!.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = new AppUser { UserName = email, Email = email, EmailConfirmed = true, DisplayName = role, CreatedAt = DateTimeOffset.UtcNow };
        var created = await users.CreateAsync(user, Password);
        if (!created.Succeeded) throw new InvalidOperationException(string.Join("; ", created.Errors.Select(e => e.Description)));
        await users.AddToRoleAsync(user, role);
        return user.Id;
    }

    public static byte[] Workbook(int buildIntensity)
    {
        using var wb = new XLWorkbook();
        foreach (var name in new[] { "BUILD", "RESET" })
        {
            var ws = wb.AddWorksheet(name);
            ws.Cell(1, 1).Value = "WEEK 1";
            ws.Cell(6, 1).Value = "SUNDAY";
            string[] labels = ["Movement", "Intensity", "Weight used", "Actual RPE", "Sets", "Reps"];
            for (var i = 0; i < labels.Length; i++) ws.Cell(7, i + 1).Value = labels[i];
            ws.Cell(8, 1).Value = "Squat";
            ws.Cell(8, 2).Value = name == "BUILD" ? buildIntensity : 80;
            ws.Cell(8, 5).Value = 2;
            ws.Cell(8, 6).Value = 5;
        }
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    // Throws when PostgreSQL cannot be reached; the constructor keeps the message so tests can report why they skipped.
    private static void ResetDatabase()
    {
        var target = new NpgsqlConnectionStringBuilder(ConnectionString);
        using (var admin = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(ConnectionString) { Database = "postgres" }.ConnectionString))
        {
            admin.Open();
            using var exists = new NpgsqlCommand("SELECT 1 FROM pg_database WHERE datname = @n", admin);
            exists.Parameters.AddWithValue("n", target.Database!);
            if (exists.ExecuteScalar() is null)
            {
                using var create = new NpgsqlCommand($"CREATE DATABASE \"{target.Database}\"", admin);
                create.ExecuteNonQuery();
            }
        }

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(ConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options;
        using var db = new AppDbContext(options);
        // Clears only this test database's schema, so it needs ownership of the database, not CREATEDB.
        db.Database.ExecuteSqlRaw("DROP SCHEMA IF EXISTS public CASCADE; CREATE SCHEMA public;");
        db.Database.Migrate();
    }

    public void Dispose() => Factory?.Dispose();
}

[CollectionDefinition("api")]
public sealed class ApiCollection : ICollectionFixture<ApiFixture> { }
