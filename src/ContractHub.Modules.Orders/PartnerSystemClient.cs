namespace ContractHub.Modules.Orders;

internal sealed class PartnerSystemClient : IPartnerSystemClient
{
    private readonly HttpClient _httpClient;

    public PartnerSystemClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task NotifyOrderCreatedAsync(Guid orderId, CancellationToken cancellationToken)
    {
        // Path is never actually dispatched over the network — SimulatedPartnerFailureHandler
        // intercepts first — but PostAsync still needs a well-formed relative URI against the
        // HttpClient's BaseAddress (set in OrdersModule).
        using var response = await _httpClient.PostAsync(
            $"orders/{orderId}/ack", content: null, cancellationToken);
        response.EnsureSuccessStatusCode();
    }
}
