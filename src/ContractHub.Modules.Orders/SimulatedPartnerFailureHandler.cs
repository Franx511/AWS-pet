using Microsoft.Extensions.Options;

namespace ContractHub.Modules.Orders;

// Stands in for "hệ thống đối tác chập chờn" (Week 5 Hands-on #2) — short-circuits the
// HttpClient pipeline BEFORE any real socket is opened, so the chaos test controls the
// failure rate exactly instead of depending on a second process actually being up. Polly
// (registered on the same HttpClient, see OrdersModule) sits in front of this handler in the
// pipeline, so it reacts to these simulated failures exactly as it would to a real partner
// system timing out or returning 500s.
internal sealed class SimulatedPartnerFailureHandler : DelegatingHandler
{
    private readonly IOptionsMonitor<PartnerSystemOptions> _options;

    public SimulatedPartnerFailureHandler(IOptionsMonitor<PartnerSystemOptions> options)
    {
        _options = options;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var options = _options.CurrentValue;

        if (options.SimulatedLatency > TimeSpan.Zero)
        {
            await Task.Delay(options.SimulatedLatency, cancellationToken);
        }

        if (Random.Shared.NextDouble() < options.SimulatedFailureRate)
        {
            throw new HttpRequestException("Simulated partner system failure.");
        }

        return new HttpResponseMessage(System.Net.HttpStatusCode.OK);
    }
}
