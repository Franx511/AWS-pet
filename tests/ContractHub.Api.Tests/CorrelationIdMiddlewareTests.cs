using Microsoft.AspNetCore.Mvc.Testing;

namespace ContractHub.Api.Tests;

public sealed class CorrelationIdMiddlewareTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public CorrelationIdMiddlewareTests(WebApplicationFactory<Program> factory)
    {
        // These tests only exercise the middleware and /health/live, so they must not need
        // Postgres: without this the app migrates the database at startup and fails when it is down.
        _factory = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("ContractHub:AutoMigrateOnStartup", "false"));
    }

    [Fact]
    public async Task Response_WithoutRequestCorrelationId_GetsGeneratedOne()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/health/live");

        Assert.True(response.Headers.TryGetValues("X-Correlation-Id", out var values));
        Assert.False(string.IsNullOrWhiteSpace(values!.Single()));
    }

    [Fact]
    public async Task Response_WithRequestCorrelationId_EchoesTheSameOne()
    {
        var client = _factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Get, "/health/live");
        request.Headers.Add("X-Correlation-Id", "test-correlation-id");

        var response = await client.SendAsync(request);

        Assert.Equal("test-correlation-id", response.Headers.GetValues("X-Correlation-Id").Single());
    }

    [Fact]
    public async Task LivenessEndpoint_ReturnsHealthy()
    {
        // /health/live has no checks under its tag (Program.cs, Week 6) — it must stay
        // Healthy even with Postgres/Valkey down, so this test deliberately does not
        // depend on either being up.
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/health/live");

        response.EnsureSuccessStatusCode();
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }
}
