namespace ContractHub.Modules.Orders;

// Two different kinds of knobs living in one options class on purpose: the simulation knobs
// (how flaky the fake dependency is) and the resilience knobs (how ContractHub reacts) are
// tuned against EACH OTHER during the Week 5 chaos test — keeping them next to each other
// is what makes that tuning loop ("change a number, rerun, read the SLA") easy to follow.
public sealed class PartnerSystemOptions
{
    public const string SectionName = "PartnerSystem";

    // --- Simulated dependency flakiness ---
    public double SimulatedFailureRate { get; init; } = 0.3;
    public TimeSpan SimulatedLatency { get; init; } = TimeSpan.FromMilliseconds(50);

    // --- Polly pipeline, wrapping the call to that simulated dependency ---
    public TimeSpan TimeoutPerAttempt { get; init; } = TimeSpan.FromMilliseconds(500);
    public int RetryCount { get; init; } = 3;
    public TimeSpan RetryBaseDelay { get; init; } = TimeSpan.FromMilliseconds(50);

    // Tuned against SimulatedFailureRate=0.3 during the Week 5 chaos test (see
    // docs/notebook/week5-anw.md): CircuitBreaker sits INSIDE Retry (OrdersModule), so it
    // counts raw per-ATTEMPT outcomes, not per-operation outcomes — at a true 30% per-attempt
    // failure rate, FailureRatio=0.5 with MinimumThroughput=10 false-tripped the breaker
    // ~4.7% of runs on pure statistical noise (P(≥6 failures in the first 10 attempts) under
    // Binomial(10, 0.3)), well before the dependency was actually "chết hẳn". Raising the
    // ratio to 0.6 and the sample size to 20 pushes that false-trip probability under 0.2%
    // while still tripping almost immediately on a dependency that's genuinely mostly/fully
    // dead (see DependencyCompletelyDead_* test, SimulatedFailureRate=1.0).
    public double CircuitBreakerFailureRatio { get; init; } = 0.6;
    public TimeSpan CircuitBreakerSamplingDuration { get; init; } = TimeSpan.FromSeconds(10);
    public int CircuitBreakerMinimumThroughput { get; init; } = 20;
    public TimeSpan CircuitBreakerBreakDuration { get; init; } = TimeSpan.FromSeconds(5);
}
