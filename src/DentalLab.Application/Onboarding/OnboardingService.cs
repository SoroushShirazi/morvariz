// 2026-11-12: onboarding checklist driven by real system state (no hardcoded
// completion). Each item is computed by querying the corresponding store; an
// item is complete only when the organization has actual data for it.

using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.OrgStructure;
using DentalLab.Application.Workflows.Engine;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;
using DentalLab.Application.OrgStructure.Ports;
using DentalLab.Application.Workflows.Engine.Ports;

namespace DentalLab.Application.Onboarding;

public sealed record OnboardingChecklistItem(
    string Key,
    string Label,
    string? Description,
    bool IsComplete,
    string? NextActionUrl,
    // Stable keys so the client renders its own localized copy. Label/Description
    // stay only as an English fallback for clients without the dictionary.
    string? LabelCode = null,
    string? DescriptionCode = null);

public sealed record OnboardingChecklist(
    IReadOnlyList<OnboardingChecklistItem> Items, int CompletedCount, int TotalCount, double PercentComplete);

public sealed class OnboardingService(
    IOrganizationStore orgs,
    IMembershipStore memberships,
    IRoleStore roles,
    ICustomerAccountStore customers,
    IOrgStructureStore orgStructure,
    IWorkflowStore workflows,
    ICaseStore cases)
{
    public async Task<OnboardingChecklist> GetChecklistAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        var orgComplete = org is not null && org.Status == OrgStatus.Active;

        var members = await memberships.ListByOrgAsync(ctx.OrgId, ct);
        var usersComplete = members.Count(m => m.Status == MembershipStatus.Active) >= 1;

        var roleList = await roles.ListByOrgAsync(ctx.OrgId, ct);
        var rolesComplete = roleList.Count > 0;

        var customerPage = await customers.SearchAsync(ctx.OrgId, null, null, 1, 1, ct);
        var customersComplete = customerPage.Total > 0;

        var definitions = await workflows.ListDefinitionsAsync(ctx.OrgId, ct);
        var workflowsComplete = definitions.Any(d => d.PublishedVersionId is not null);

        var casePage = await cases.SearchAsync(ctx.OrgId, null, null, null, null, false, "updatedDesc", 1, 1, null, false, null, null, ct);
        var ordersComplete = casePage.Total > 0;

        var units = await orgStructure.ListUnitsAsync(ctx.OrgId, false, ct);
        var departmentsComplete = units.Count > 0;

        var items = new List<OnboardingChecklistItem>
        {
            Step("organization-profile", "Organization profile",
                "Complete and activate the organization profile.", orgComplete, $"/org/{ctx.OrgId}"),
            Step("users", "Users",
                "Add at least one active user to the organization.", usersComplete, $"/org/{ctx.OrgId}/members"),
            Step("roles", "Roles and permissions",
                "Define at least one role and assign permissions to it.", rolesComplete, $"/org/{ctx.OrgId}/roles"),
            Step("departments", "Units and departments",
                "Define at least one organizational unit.", departmentsComplete, $"/org/{ctx.OrgId}/org-structure"),
            Step("customers", "Customers",
                "Register at least one active customer or clinic.", customersComplete, $"/org/{ctx.OrgId}/customer-accounts"),
            Step("workflows", "Workflows",
                "Publish at least one version of a workflow.", workflowsComplete, $"/org/{ctx.OrgId}/workflows"),
            Step("first-order", "First case",
                "Record the first laboratory case.", ordersComplete, $"/org/{ctx.OrgId}/cases"),
        };

        var completed = items.Count(i => i.IsComplete);
        return new OnboardingChecklist(items, completed, items.Count, items.Count == 0 ? 0 : (double)completed / items.Count);
    }

    private static OnboardingChecklistItem Step(
        string key, string label, string description, bool complete, string url) =>
        new(key, label, description, complete, url,
            $"onboarding.item.{key}", $"onboarding.item.{key}.description");
}
