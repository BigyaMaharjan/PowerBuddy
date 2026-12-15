using Microsoft.AspNetCore.Identity;

namespace PowerBuddy.Api.Auth;

// Creates the two roles on every start, and the coach and athlete accounts in Development only.
// Account details come from configuration (user-secrets), never from source.
public sealed class DevSeeder(
    IServiceProvider services,
    IConfiguration config,
    IHostEnvironment env,
    ILogger<DevSeeder> log) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        using var scope = services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        foreach (var role in new[] { Roles.Coach, Roles.Athlete })
        {
            if (!await roles.RoleExistsAsync(role))
                await roles.CreateAsync(new IdentityRole<Guid>(role));
        }

        if (!env.IsDevelopment()) return;

        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        await EnsureAccountAsync(users, "Seed:Coach", Roles.Coach, ct);
        await EnsureAccountAsync(users, "Seed:Athlete", Roles.Athlete, ct);
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;

    private async Task EnsureAccountAsync(UserManager<AppUser> users, string section, string role, CancellationToken ct)
    {
        var email = config[$"{section}:Email"];
        var password = config[$"{section}:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            log.LogWarning("No {Section} credentials configured; skipping seed.", section);
            return;
        }
        if (await users.FindByEmailAsync(email) is not null) return;

        var user = new AppUser
        {
            UserName = email, Email = email, EmailConfirmed = true,
            DisplayName = config[$"{section}:DisplayName"] ?? role, CreatedAt = DateTimeOffset.UtcNow,
        };
        var created = await users.CreateAsync(user, password);
        if (!created.Succeeded)
            throw new InvalidOperationException($"Seeding {role} failed: {string.Join("; ", created.Errors.Select(e => e.Description))}");
        await users.AddToRoleAsync(user, role);
        log.LogInformation("Seeded {Role} account.", role);
    }
}
