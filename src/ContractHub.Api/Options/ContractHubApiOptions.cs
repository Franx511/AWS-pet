namespace ContractHub.Api.Options;

public sealed class ContractHubApiOptions
{
    public const string SectionName = "ContractHub";

    public string ServiceName { get; init; } = "ContractHub.Api";

    public string CorrelationIdHeaderName { get; init; } = "X-Correlation-Id";

    // Default true preserves existing docker-compose/local-dev behavior. ECS task
    // definition (Terraform, Week 7) sets this false — Week 7-9 run with no
    // Postgres/Valkey in AWS yet, so an unconditional migrate-on-boot crashes the
    // process before it can answer /health/live. Week 14 CI/CD is expected to run
    // migrations as their own pipeline step and make this flag moot in production.
    public bool AutoMigrateOnStartup { get; init; } = true;
}
