using ContractHub.Api.Middleware;
using ContractHub.Api.Options;
using ContractHub.Modules.Contracts;
using ContractHub.Modules.Orders;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Npgsql;
using Serilog;
using System.Security.Claims;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    // Week 7: ReadFrom.Configuration() replaces the bootstrap logger above the moment
    // app.Build() runs, and it only wires sinks it finds under a "Serilog" config
    // key — neither appsettings.json nor appsettings.Development.json ever had one
    // (appsettings.Development.json's "Logging" section is the ASP.NET Core schema,
    // a different format Serilog's config reader doesn't look at). The real logger
    // ended up with zero sinks: every request/log call after Build() went nowhere,
    // both locally (docker-compose, 7h healthy with 0 log lines) and on ECS (log
    // streams existed, 0 bytes). .WriteTo.Console() here is the floor that always
    // exists in code regardless of what config does or doesn't provide — awslogs
    // (ECS) and docker-compose both capture container stdout, so this is also what
    // reaches CloudWatch Logs. See docs/notebook/week7-anw.md for the real repro.
    // preserveStaticLogger: true — without it each host freezes the shared static
    // ReloadableLogger (Log.Logger). Tests start several hosts in one process, in
    // parallel, so a second host hit "The logger is already frozen". Each host now
    // gets its own logger; the static bootstrap logger stays, and only the startup
    // Log.Fatal below uses it.
    builder.Host.UseSerilog((context, services, configuration) => configuration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .WriteTo.Console(),
        preserveStaticLogger: true);

    // Fails fast at startup instead of at first request if a singleton captures a
    // scoped/transient dependency (captive dependency) — see ADR-001 discussion.
    builder.Host.UseDefaultServiceProvider(options =>
    {
        options.ValidateScopes = true;
        options.ValidateOnBuild = true;
    });

    builder.Services
        .AddOptions<ContractHubApiOptions>()
        .Bind(builder.Configuration.GetSection(ContractHubApiOptions.SectionName))
        .ValidateDataAnnotations();

    // Week 13 (ADR-011): Cognito proves who the caller is, this API decides what they may do.
    // The Authority is the Cognito issuer, JwtBearer downloads its signing keys (JWKS) and
    // verifies signature, issuer and expiry locally on every request. Cognito access tokens
    // carry `client_id` instead of `aud`, so the audience is checked in the policy below.
    // Fails closed: with no configured client id the policy rejects every token.
    builder.Services
        .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer(options =>
        {
            options.Authority = builder.Configuration["Authentication:Authority"];
            options.MapInboundClaims = false;
            options.TokenValidationParameters.ValidateAudience = false;
        });

    var allowedClientId = builder.Configuration["Authentication:ClientId"];
    builder.Services.AddAuthorizationBuilder()
        .AddPolicy("ApiClient", policy => policy
            .RequireAuthenticatedUser()
            .RequireAssertion(context =>
                !string.IsNullOrEmpty(allowedClientId)
                && context.User.FindFirst("token_use")?.Value == "access"
                && context.User.FindFirst("client_id")?.Value == allowedClientId));

    builder.Services.AddOpenApi();

    // Week 13: on ECS the password comes from Secrets Manager as its own env var, so the
    // connection string is built from parts. Database:Host wins when set, because
    // appsettings.json ships in the image with a localhost ConnectionStrings:ContractHub
    // that would otherwise be picked up silently. Local, docker-compose and tests do not
    // set Database:Host and keep using ConnectionStrings:ContractHub.
    var databaseSection = builder.Configuration.GetSection("Database");
    var connectionString = databaseSection["Host"] is not null
        ? BuildConnectionStringFromParts(databaseSection)
        : builder.Configuration.GetConnectionString("ContractHub")
            ?? throw new InvalidOperationException("Missing ConnectionStrings:ContractHub and Database:Host.");
    // Week 13: the cache is optional until ElastiCache exists (Week 23). An empty or missing
    // ConnectionStrings:Cache means "no cache": the readiness check is not registered, so
    // /health/ready reflects only dependencies that really exist. An empty value (not a
    // missing one) is needed on ECS, because appsettings.json ships in the image with a
    // localhost cache address that a missing variable would not override.
    var cacheConnectionString = builder.Configuration.GetConnectionString("Cache");

    // Week 6: liveness and readiness answer different questions for the orchestrator and
    // must not share a definition. Liveness has NO checks registered under its tag — it
    // only proves the process is still accepting requests, never reaches out to a
    // dependency (a dead Postgres is not a reason to kill+restart this process; see
    // week6-anw.md Review, Câu 3). Readiness is the only place Postgres/Valkey are probed —
    // a dependency outage should stop traffic being routed here, not trigger a restart loop.
    var healthChecks = builder.Services.AddHealthChecks()
        .AddNpgSql(connectionString, name: "postgres", tags: ["ready"]);
    if (!string.IsNullOrWhiteSpace(cacheConnectionString))
    {
        healthChecks.AddRedis(cacheConnectionString, name: "cache", tags: ["ready"]);
    }

    // Week 2: composition root wires both modules, but neither module knows the
    // other is registered here — they only know each other through the public
    // interfaces (IContractDirectory) declared in their own assemblies.
    builder.Services
        .AddContractsModule(connectionString)
        .AddOrdersModule(connectionString, builder.Configuration);

    var app = builder.Build();

    // Week 3: local-dev convenience only — auto-apply pending EF Core migrations on
    // startup. Week 7: this was unconditional, so an unreachable Postgres (no DB
    // stood up in AWS yet, Week 7-9) crashed the whole process before it could
    // answer /health/live, defeating the liveness/readiness split from Week 6.
    // Gated behind AutoMigrateOnStartup (false in the ECS task definition) until
    // Week 14 CI/CD runs migrations as their own pipeline step.
    var apiOptions = app.Services.GetRequiredService<IOptions<ContractHubApiOptions>>().Value;
    if (apiOptions.AutoMigrateOnStartup)
    {
        await app.Services.MigrateContractsDatabaseAsync();
        await app.Services.MigrateOrdersDatabaseAsync();
    }

    // Week 14: the pipeline runs migrations as a one-off ECS task (db-migrate) with the
    // owner login, before the service rolls. That task starts this same image with
    // --migrate-only, so it migrates and exits instead of serving traffic.
    if (args.Contains("--migrate-only"))
    {
        await app.Services.MigrateContractsDatabaseAsync();
        await app.Services.MigrateOrdersDatabaseAsync();
        return;
    }

    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi();
    }

    app.UseHttpsRedirection();

    // Correlation ID must be established before request logging, so the
    // request-completed log line carries it.

    app.UseSerilogRequestLogging();
    app.UseCorrelationId();
    app.UseAuthentication();
    app.UseAuthorization();

    app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
    app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });

    app.MapGet("/", () => Results.Ok(new { service = "ContractHub.Api", status = "running" }));

    // Week 13: the smallest endpoint that exercises authN and authZ end to end. 401 without a
    // valid token, 403 for a valid token whose user is not in the tenant's Cognito group.
    // A user's tenants are the `tenant-<id>` groups in the `cognito:groups` claim, which only
    // an admin can change (see infra/modules/auth).
    app.MapGet("/tenants/{tenantId}/whoami", (string tenantId, ClaimsPrincipal user) =>
        user.FindAll("cognito:groups").Any(group => group.Value == $"tenant-{tenantId}")
            ? Results.Ok(new { sub = user.FindFirst("sub")?.Value, tenantId })
            : Results.Forbid())
        .RequireAuthorization("ApiClient");

    app.Run();

    static string BuildConnectionStringFromParts(IConfigurationSection db) => new NpgsqlConnectionStringBuilder
    {
        Host = db["Host"],
        Port = int.Parse(db["Port"] ?? "5432"),
        Database = db["Name"],
        Username = db["Username"],
        Password = db["Password"],
        // RDS Postgres 15+ rejects non-TLS connections by default.
        // shortcut: Require encrypts but does not verify the RDS server certificate, switch
        // to VerifyFull with the RDS CA bundle in the image when this leaves the lab.
        SslMode = SslMode.Require
    }.ConnectionString;
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "ContractHub.Api terminated unexpectedly during startup");
    throw;
}
finally
{
    Log.CloseAndFlush();
}

public partial class Program
{
}
