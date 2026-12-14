// Phase 36: customer account lifecycle matrix. Pure deterministic rules.

using DentalLab.Domain.Crm;

namespace DentalLab.UnitTests;

public sealed class CustomerAccountPolicyTests
{
    [Fact]
    public void Onboarding_moves_to_pending_verification_or_closed_only()
    {
        Assert.True(CustomerAccountPolicy.CanTransition(
            CustomerAccountStatus.Onboarding, CustomerAccountStatus.PendingVerification));
        Assert.True(CustomerAccountPolicy.CanTransition(
            CustomerAccountStatus.Onboarding, CustomerAccountStatus.Closed));
        Assert.False(CustomerAccountPolicy.CanTransition(
            CustomerAccountStatus.Onboarding, CustomerAccountStatus.Active));
        Assert.False(CustomerAccountPolicy.CanTransition(
            CustomerAccountStatus.Onboarding, CustomerAccountStatus.Restricted));
    }

    [Fact]
    public void Activation_requires_verification()
    {
        Assert.True(CustomerAccountPolicy.RequiresVerification(CustomerAccountStatus.Active));
        Assert.False(CustomerAccountPolicy.RequiresVerification(
            CustomerAccountStatus.PendingVerification));
        Assert.False(CustomerAccountPolicy.RequiresVerification(CustomerAccountStatus.Restricted));
    }

    [Fact]
    public void Active_can_restrict_dormant_or_close_but_not_reopen_onboarding()
    {
        Assert.True(CustomerAccountPolicy.CanTransition(
            CustomerAccountStatus.Active, CustomerAccountStatus.Restricted));
        Assert.True(CustomerAccountPolicy.CanTransition(
            CustomerAccountStatus.Active, CustomerAccountStatus.Dormant));
        Assert.True(CustomerAccountPolicy.CanTransition(
            CustomerAccountStatus.Active, CustomerAccountStatus.Closed));
        Assert.False(CustomerAccountPolicy.CanTransition(
            CustomerAccountStatus.Active, CustomerAccountStatus.Onboarding));
        Assert.False(CustomerAccountPolicy.CanTransition(
            CustomerAccountStatus.Active, CustomerAccountStatus.PendingVerification));
    }

    [Fact]
    public void Restricted_and_dormant_can_return_to_active_or_close()
    {
        Assert.True(CustomerAccountPolicy.CanTransition(
            CustomerAccountStatus.Restricted, CustomerAccountStatus.Active));
        Assert.True(CustomerAccountPolicy.CanTransition(
            CustomerAccountStatus.Restricted, CustomerAccountStatus.Closed));
        Assert.True(CustomerAccountPolicy.CanTransition(
            CustomerAccountStatus.Dormant, CustomerAccountStatus.Active));
        Assert.True(CustomerAccountPolicy.CanTransition(
            CustomerAccountStatus.Dormant, CustomerAccountStatus.Closed));
        Assert.False(CustomerAccountPolicy.CanTransition(
            CustomerAccountStatus.Restricted, CustomerAccountStatus.Dormant));
    }

    [Fact]
    public void Closed_can_only_reopen_to_active()
    {
        Assert.True(CustomerAccountPolicy.CanTransition(
            CustomerAccountStatus.Closed, CustomerAccountStatus.Active));
        Assert.False(CustomerAccountPolicy.CanTransition(
            CustomerAccountStatus.Closed, CustomerAccountStatus.Onboarding));
        Assert.False(CustomerAccountPolicy.CanTransition(
            CustomerAccountStatus.Closed, CustomerAccountStatus.PendingVerification));
        Assert.False(CustomerAccountPolicy.CanTransition(
            CustomerAccountStatus.Closed, CustomerAccountStatus.Dormant));
    }

    [Fact]
    public void High_impact_transitions_require_a_reason()
    {
        Assert.True(CustomerAccountPolicy.RequiresReason(
            CustomerAccountStatus.Active, CustomerAccountStatus.Restricted));
        Assert.True(CustomerAccountPolicy.RequiresReason(
            CustomerAccountStatus.Active, CustomerAccountStatus.Dormant));
        Assert.True(CustomerAccountPolicy.RequiresReason(
            CustomerAccountStatus.Active, CustomerAccountStatus.Closed));
        Assert.True(CustomerAccountPolicy.RequiresReason(
            CustomerAccountStatus.Restricted, CustomerAccountStatus.Active));
        Assert.True(CustomerAccountPolicy.RequiresReason(
            CustomerAccountStatus.Closed, CustomerAccountStatus.Active));
        Assert.False(CustomerAccountPolicy.RequiresReason(
            CustomerAccountStatus.Onboarding, CustomerAccountStatus.PendingVerification));
        Assert.False(CustomerAccountPolicy.RequiresReason(
            CustomerAccountStatus.PendingVerification, CustomerAccountStatus.Active));
    }

    [Fact]
    public void Self_transitions_are_never_allowed()
    {
        foreach (var status in Enum.GetValues<CustomerAccountStatus>())
            Assert.False(CustomerAccountPolicy.CanTransition(status, status));
    }

    [Fact]
    public void Workflow_is_bounded_and_all_targets_are_defined()
    {
        var targets = Enum.GetValues<CustomerAccountStatus>()
            .SelectMany(from => Enum.GetValues<CustomerAccountStatus>()
                .Where(to => CustomerAccountPolicy.CanTransition(from, to))
                .Select(to => (from, to)))
            .ToList();
        Assert.Equal(13, targets.Count);
        Assert.All(targets, t => Assert.NotEqual(t.from, t.to));
    }
}
