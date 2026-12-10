namespace ContractHub.Modules.Orders;

// Stand-in for a real external dependency (Week 5 "hệ thống đối tác"). The HTTP call this
// wraps never actually leaves the process — see SimulatedPartnerFailureHandler — so this is
// safe to call repeatedly from tests without any real network dependency or second server.
public interface IPartnerSystemClient
{
    Task NotifyOrderCreatedAsync(Guid orderId, CancellationToken cancellationToken);
}
