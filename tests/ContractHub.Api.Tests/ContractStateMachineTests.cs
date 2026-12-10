using ContractHub.Modules.Contracts;

namespace ContractHub.Api.Tests;

// Week 2 hands-on: prove the Contract state machine only allows the wired
// Draft -> PendingApproval -> Approved -> Active -> Expired path (plus Reject and
// Terminate), and rejects everything else instead of silently mutating state.
public sealed class ContractStateMachineTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    [Fact]
    public void HappyPath_DraftToActive_TransitionsInOrder()
    {
        var contract = Contract.CreateDraft(Guid.NewGuid(), Now);

        contract.Submit(Now);
        Assert.Equal(ContractStatus.PendingApproval, contract.Status);

        contract.Approve(Now);
        Assert.Equal(ContractStatus.Approved, contract.Status);

        contract.Activate(Now);
        Assert.Equal(ContractStatus.Active, contract.Status);

        contract.Expire(Now);
        Assert.Equal(ContractStatus.Expired, contract.Status);
    }

    [Fact]
    public void Reject_FromPendingApproval_ReturnsToDraft()
    {
        var contract = Contract.CreateDraft(Guid.NewGuid(), Now);
        contract.Submit(Now);

        contract.Reject(Now);

        Assert.Equal(ContractStatus.Draft, contract.Status);
    }

    [Theory]
    [InlineData(ContractStatus.Approved)]
    [InlineData(ContractStatus.Active)]
    [InlineData(ContractStatus.Expired)]
    public void Approve_WhenNotPendingApproval_Throws(ContractStatus startingStatus)
    {
        var contract = BuildContractIn(startingStatus);

        var ex = Assert.Throws<InvalidOperationException>(() => contract.Approve(Now));

        Assert.Contains(startingStatus.ToString(), ex.Message);
    }

    [Fact]
    public void Activate_SkippingApproval_Throws()
    {
        var contract = Contract.CreateDraft(Guid.NewGuid(), Now);
        contract.Submit(Now);

        Assert.Throws<InvalidOperationException>(() => contract.Activate(Now));
    }

    [Theory]
    [InlineData(ContractStatus.Expired)]
    [InlineData(ContractStatus.Terminated)]
    public void Terminate_FromTerminalStatus_Throws(ContractStatus terminalStatus)
    {
        var contract = BuildContractIn(terminalStatus);

        Assert.Throws<InvalidOperationException>(() => contract.Terminate(Now));
    }

    [Fact]
    public void Terminate_FromActive_Succeeds()
    {
        var contract = BuildContractIn(ContractStatus.Active);

        contract.Terminate(Now);

        Assert.Equal(ContractStatus.Terminated, contract.Status);
    }

    private static Contract BuildContractIn(ContractStatus status)
    {
        var contract = Contract.CreateDraft(Guid.NewGuid(), Now);

        if (status == ContractStatus.Draft)
        {
            return contract;
        }

        contract.Submit(Now);
        if (status == ContractStatus.PendingApproval)
        {
            return contract;
        }

        contract.Approve(Now);
        if (status == ContractStatus.Approved)
        {
            return contract;
        }

        contract.Activate(Now);
        if (status == ContractStatus.Active)
        {
            return contract;
        }

        if (status == ContractStatus.Expired)
        {
            contract.Expire(Now);
            return contract;
        }

        contract.Terminate(Now);
        return contract;
    }
}
