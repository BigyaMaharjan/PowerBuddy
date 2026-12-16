using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using PowerBuddy.Api.Analytics;
using PowerBuddy.Api.Auth;
using PowerBuddy.Api.Common;
using PowerBuddy.Api.DriveIntegration;
using PowerBuddy.Api.Imports;
using PowerBuddy.Api.Persistence;
using PowerBuddy.Api.Programs;
using PowerBuddy.Api.Workouts;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((ctx, cfg) => cfg.ReadFrom.Configuration(ctx.Configuration).WriteTo.Console());

builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("Default"))
     .UseSnakeCaseNamingConvention());

// Unhandled errors become ProblemDetails, without stack traces leaking to clients.
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<AppExceptionHandler>();
// WithViews only registers the antiforgery filter's dependencies; no views are rendered.
builder.Services.AddControllersWithViews(o =>
{
    // Every unsafe request must echo the antiforgery token in the X-CSRF-TOKEN header (spec §12).
    o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
})
    // Enums go out as names ("Completed"), matching the text columns in the database.
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
builder.Services.AddAntiforgery(o => o.HeaderName = "X-CSRF-TOKEN");
builder.Services.AddSingleton(TimeProvider.System);
// Layers: controllers (HTTP) -> services (rules, logging) -> repositories (EF queries).
// Which worksheets are training blocks comes from config (Import:TrainingSheetNames), not from code.
// Bound as an array, not into MappingProfile: binding into its default list would append to BUILD and RESET instead of replacing them.
var trainingSheets = builder.Configuration.GetSection("Import:TrainingSheetNames").Get<string[]>();
builder.Services.AddSingleton(new PowerBuddy.WorkbookImport.MappingProfile
{
    TrainingSheetNames = trainingSheets ?? ["BUILD", "RESET"],
});
builder.Services.AddScoped<ImportService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IImportRepository, ImportRepository>();
builder.Services.AddScoped<IWorkbookUploadService, WorkbookUploadService>();
builder.Services.AddScoped<IProgramRepository, ProgramRepository>();
builder.Services.AddScoped<IProgramService, ProgramService>();
builder.Services.AddScoped<IWorkoutRepository, WorkoutRepository>();
builder.Services.AddScoped<IWorkoutService, WorkoutService>();
builder.Services.AddScoped<IDriveRepository, DriveRepository>();
builder.Services.AddScoped<IDriveGateway, GoogleDriveGateway>();
builder.Services.AddScoped<IDriveSyncService, DriveSyncService>();
builder.Services.AddHostedService<DriveReconciliationService>();
builder.Services.AddScoped<IAnalyticsRepository, AnalyticsRepository>();
builder.Services.AddScoped<IAnalyticsService, AnalyticsService>();

// Swagger UI is for development only. Sign in with the cookie, then put a token from GET /api/auth/csrf in "csrf" (Authorize).
builder.Services.AddSwaggerGen(o =>
{
    o.SwaggerDoc("v1", new OpenApiInfo { Title = "Power Buddy API", Version = "v1" });
    o.AddSecurityDefinition("csrf", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Header,
        Name = "X-CSRF-TOKEN",
        Description = "Antiforgery token from GET /api/auth/csrf. Sent on every POST, PUT and DELETE.",
    });
    o.AddSecurityRequirement(doc => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("csrf", doc)] = [],
    });
});

// Email/password accounts via ASP.NET Core Identity. The username is the email address.
builder.Services.AddIdentityCore<AppUser>(o =>
{
    o.User.RequireUniqueEmail = true;
    o.Password.RequiredLength = 12;
    o.Lockout.AllowedForNewUsers = true;
    o.Lockout.MaxFailedAccessAttempts = 5;
})
    .AddRoles<IdentityRole<Guid>>()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddSignInManager();

// Google Drive consent for the coach. Client id and secret come from user-secrets or environment, never source.
var authentication = builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme);
authentication.AddIdentityCookies();
authentication.AddGoogle(DriveAuth.Scheme, o =>
    {
        o.ClientId = builder.Configuration["Google:ClientId"] ?? "";
        o.ClientSecret = builder.Configuration["Google:ClientSecret"] ?? "";
        o.CallbackPath = DriveAuth.CallbackPath;
        o.SignInScheme = IdentityConstants.ExternalScheme;
        o.SaveTokens = true;
        o.AccessType = "offline";
        o.Scope.Add(DriveAuth.ReadOnlyScope);
        // Google issues a refresh token only on consent, so ask again on every connect.
        o.Events.OnRedirectToAuthorizationEndpoint = ctx =>
        {
            ctx.Response.Redirect(ctx.RedirectUri + "&prompt=consent");
            return Task.CompletedTask;
        };
    });
builder.Services.ConfigureApplicationCookie(c =>
{
    c.Cookie.HttpOnly = true;
    c.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    c.Cookie.SameSite = SameSiteMode.Lax;
    // An API answers with status codes, not login pages.
    c.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; };
    c.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; };
});

builder.Services.AddAuthorization(o =>
{
    o.AddPolicy(Roles.Coach, p => p.RequireRole(Roles.Coach));
    o.AddPolicy(Roles.Athlete, p => p.RequireRole(Roles.Athlete));
});

// Creates roles, and in Development the two seeded accounts from configuration.
builder.Services.AddHostedService<DevSeeder>();

var app = builder.Build();

app.UseSerilogRequestLogging();
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.Run();

// Lets the integration tests host this app with WebApplicationFactory.
public partial class Program { }
