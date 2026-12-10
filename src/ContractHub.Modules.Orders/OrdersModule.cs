using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Polly;

namespace ContractHub.Modules.Orders;

public static class OrdersModule
{
    public static IServiceCollection AddOrdersModule(
        this IServiceCollection services, string connectionString, IConfiguration configuration)
    {
        services.AddDbContext<OrdersDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IOrderCreator, OrderCreator>();

        services.AddOptions<PartnerSystemOptions>()
            .Bind(configuration.GetSection(PartnerSystemOptions.SectionName));

        services.AddTransient<SimulatedPartnerFailureHandler>();

        var partnerSystemHttpClientBuilder = services.AddHttpClient<IPartnerSystemClient, PartnerSystemClient>(client =>
        {
            // Never actually dialled — SimulatedPartnerFailureHandler short-circuits every
            // request before a real socket is opened.
            client.BaseAddress = new Uri("https://partner-system.internal/");
        });

        // ADR-005: start from Microsoft's own AddStandardResilienceHandler() (Rate Limiter +
        // TotalRequestTimeout + Retry + CircuitBreaker + AttemptTimeout, correctly ordered
        // internally — the exact ordering bug this code used to have by hand is no longer
        // possible to make) and override ONLY the 3 knobs this week's chaos test actually
        // measured against (Retry/CircuitBreaker/AttemptTimeout). RateLimiter and
        // TotalRequestTimeout keep Microsoft's calibrated defaults — no requirement in this
        // ADR justifies overriding them yet.
        partnerSystemHttpClientBuilder
            .AddStandardResilienceHandler()
            .Configure(resilienceOptions =>
            {
                // Read straight from configuration instead of resolving PartnerSystemOptions
                // via DI here — building a ServiceProvider mid-registration just to read 1
                // options object is the anti-pattern to avoid; this is a one-time snapshot at
                // startup, not something that needs to react to IOptionsMonitor reloads.
                var options = configuration.GetSection(PartnerSystemOptions.SectionName).Get<PartnerSystemOptions>()
                    ?? new PartnerSystemOptions();

                resilienceOptions.Retry.MaxRetryAttempts = options.RetryCount;
                resilienceOptions.Retry.BackoffType = DelayBackoffType.Exponential;
                resilienceOptions.Retry.UseJitter = true;
                resilienceOptions.Retry.Delay = options.RetryBaseDelay;

                resilienceOptions.CircuitBreaker.FailureRatio = options.CircuitBreakerFailureRatio;
                resilienceOptions.CircuitBreaker.SamplingDuration = options.CircuitBreakerSamplingDuration;
                resilienceOptions.CircuitBreaker.MinimumThroughput = options.CircuitBreakerMinimumThroughput;
                resilienceOptions.CircuitBreaker.BreakDuration = options.CircuitBreakerBreakDuration;

                resilienceOptions.AttemptTimeout.Timeout = options.TimeoutPerAttempt;
            });

        partnerSystemHttpClientBuilder.AddHttpMessageHandler<SimulatedPartnerFailureHandler>();

        return services;
    }

    public static async Task MigrateOrdersDatabaseAsync(this IServiceProvider provider, CancellationToken cancellationToken = default)
    {
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrdersDbContext>();
        await db.Database.MigrateAsync(cancellationToken);
    }
}
