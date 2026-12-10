using System.Diagnostics;
using ContractHub.Modules.Orders;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Polly.CircuitBreaker;

namespace ContractHub.Api.Tests;

// Week 5 Hands-on #2: "giả lập dependency chập chờn (30% fail ngẫu nhiên), tune policy cho
// tới khi đạt SLA (95% thành công trong 3 lần retry), ghi lại quá trình tune." These tests
// exercise the REAL Polly pipeline registered in OrdersModule (Timeout+Retry+CircuitBreaker)
// against SimulatedPartnerFailureHandler — nothing here is mocked at the Polly level, only
// the "network call" itself is faked. Tuning PartnerSystemOptions and rerunning is the
// intended workflow; the numbers printed are the evidence, not just the final Assert.
public sealed class PartnerSystemResilienceTests
{
    private static ServiceProvider BuildProvider(double simulatedFailureRate)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["PartnerSystem:SimulatedFailureRate"] = simulatedFailureRate.ToString(System.Globalization.CultureInfo.InvariantCulture),
            })
            .Build();

        var services = new ServiceCollection();
        services.AddOrdersModule(
            "Host=127.0.0.1;Port=5433;Database=contracthub;Username=contracthub;Password=contracthub_dev_only",
            configuration);

        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task ChaosTest_30PercentFailureRate_MeetsSlaWithRetryAndTimeout()
    {
        using var provider = BuildProvider(simulatedFailureRate: 0.3);

        const int totalCalls = 200;
        var latenciesMs = new List<double>(totalCalls);
        var successCount = 0;

        var exceptionTypeCounts = new Dictionary<string, int>();

        for (var i = 0; i < totalCalls; i++)
        {
            using var scope = provider.CreateScope();
            var client = scope.ServiceProvider.GetRequiredService<IPartnerSystemClient>();

            var sw = Stopwatch.StartNew();
            try
            {
                await client.NotifyOrderCreatedAsync(Guid.NewGuid(), CancellationToken.None);
                successCount++;
            }
            catch (Exception ex)
            {
                var name = ex.GetType().Name;
                exceptionTypeCounts[name] = exceptionTypeCounts.GetValueOrDefault(name) + 1;
            }
            latenciesMs.Add(sw.Elapsed.TotalMilliseconds);
        }

        foreach (var (name, count) in exceptionTypeCounts)
        {
            Console.WriteLine($"[Chaos] failure type {name}: {count}");
        }

        latenciesMs.Sort();
        var successRate = (double)successCount / totalCalls;
        var p50 = latenciesMs[(int)(latenciesMs.Count * 0.50)];
        var p99 = latenciesMs[Math.Min((int)(latenciesMs.Count * 0.99), latenciesMs.Count - 1)];

        // Evidence for the tuning log (month-01-backend.md Week 5 Hands-on #2), not just a
        // pass/fail gate — change RetryCount/TimeoutPerAttempt in PartnerSystemOptions and
        // rerun to see these move.
        Console.WriteLine($"[Chaos] simulated failure rate=30%, calls={totalCalls}");
        Console.WriteLine($"[Chaos] success rate={successRate:P1} ({successCount}/{totalCalls})");
        Console.WriteLine($"[Chaos] latency p50={p50:F0}ms p99={p99:F0}ms");

        // SLA target from the Hands-on brief: 95% success. With 30% per-attempt failure and
        // up to 4 attempts (1 + 3 retries), P(all 4 fail) = 0.3^4 ≈ 0.8% — comfortably inside
        // the 5% budget, which is exactly why 3 retries was picked for this failure rate.
        Assert.True(successRate >= 0.95, $"SLA target 95% not met: {successRate:P1}");
    }

    [Fact]
    public async Task DependencyCompletelyDead_CircuitBreakerOpensAndSubsequentCallsFailFast()
    {
        using var provider = BuildProvider(simulatedFailureRate: 1.0); // dependency "chết hẳn"

        // Default CircuitBreakerMinimumThroughput is 20 — drive exactly that many failing
        // calls through first so the breaker has enough samples to evaluate FailureRatio.
        var slowFailureLatenciesMs = new List<double>();
        for (var i = 0; i < 20; i++)
        {
            using var scope = provider.CreateScope();
            var client = scope.ServiceProvider.GetRequiredService<IPartnerSystemClient>();

            var sw = Stopwatch.StartNew();
            await Assert.ThrowsAnyAsync<Exception>(
                () => client.NotifyOrderCreatedAsync(Guid.NewGuid(), CancellationToken.None));
            slowFailureLatenciesMs.Add(sw.Elapsed.TotalMilliseconds);
        }

        // Circuit should now be open. The next call must fail via BrokenCircuitException —
        // Polly refusing to even attempt the call — not by actually retrying+timing out again.
        using var openScope = provider.CreateScope();
        var clientAfterOpen = openScope.ServiceProvider.GetRequiredService<IPartnerSystemClient>();

        var fastSw = Stopwatch.StartNew();
        await Assert.ThrowsAsync<BrokenCircuitException>(
            () => clientAfterOpen.NotifyOrderCreatedAsync(Guid.NewGuid(), CancellationToken.None));
        var fastFailLatencyMs = fastSw.Elapsed.TotalMilliseconds;

        var avgSlowFailureMs = slowFailureLatenciesMs.Average();

        Console.WriteLine($"[CircuitBreaker] avg latency before open (retry+timeout each time)={avgSlowFailureMs:F0}ms");
        Console.WriteLine($"[CircuitBreaker] latency after open (fail-fast, no real attempt)={fastFailLatencyMs:F0}ms");

        // This is the concrete number behind the Câu 1 review's claim: without the breaker,
        // every request pays the full retry+timeout cost; with it open, failure is ~instant.
        Assert.True(fastFailLatencyMs < avgSlowFailureMs,
            $"Expected fail-fast ({fastFailLatencyMs:F0}ms) to be far cheaper than a full retry+timeout cycle ({avgSlowFailureMs:F0}ms).");
    }
}
