// M04: normative permission strings in CODE (human authority stays in
// docs/domain/roles-and-permissions.md). RoleService rejects unknown strings so typo-permissions
// can never be granted. Keep both lists in sync — review checklist item.

namespace DentalLab.Application.Identity;

public static class PermissionCatalog
{
    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal)
    {
        "cases.read", "cases.create", "cases.update", "cases.cancel", "cases.assign", "cases.export",
        "orders.approve",
        "catalog.read", "catalog.manage", "catalog.retire", "catalog.export",
        "pricing.read", "pricing.manage", "pricing.approve",
        "assets.read", "assets.upload", "assets.version", "assets.delete", "assets.share",
        "assets.retention-manage", "assets.download",
        "workflow.read", "workflow.manage", "workflow.publish", "workflow.execute", "workflow.assign",
        "org.structure.read", "org.structure.manage",
        "production.assign", "production.export",
        "scheduling.read", "scheduling.manage", "scheduling.approve", "scheduling.publish",
        "tasks.read", "tasks.create", "tasks.update", "tasks.cancel", "tasks.assign",
        "meetings.read", "meetings.organize", "meetings.cancel", "minutes.approve",
        "design.read", "design.upload", "design.review", "design.decide",
        "messages.internal", "messages.customer",
        "quality.read", "quality.inspect", "quality.override", "quality.export", "capa.manage",
        // Module 08: CAPA & Root Cause Analysis governance.
        "capa.read", "capa.review", "capa.rootcause.review", "capa.actions.approve",
        "capa.effectiveness.verify", "capa.close", "capa.reopen", "capa.analytics",
        "capa.export", "capa.settings.manage", "capa.containment.approve",
        // Module 07: advanced quality plan governance and controlled decisions.
        "quality.plans.manage", "quality.plans.approve", "quality.review", "quality.release",
        "inventory.read", "inventory.item.manage", "inventory.receive", "inventory.adjust", "inventory.reserve", "inventory.consume", "inventory.export",
        "inventory.count.perform", "inventory.count.approve",
        // Module 10: advanced inventory, traceability, quality hold & recall governance.
        "inventory.valuation.read", "inventory.warehouse.manage", "inventory.receipt.approve",
        "inventory.batch.manage", "inventory.quarantine.manage", "inventory.quarantine.release",
        "inventory.recall.manage", "inventory.recall.close", "inventory.traceability.read",
        "inventory.replenishment.manage", "inventory.storage.record", "inventory.storage.manage",
        "inventory.adjust.approve",
        "procurement.request", "procurement.approve", "procurement.order",
        "equipment.read", "equipment.manage", "equipment.retire", "maintenance.execute", "downtime.record",
        "equipment.calibrate.approve", "equipment.return-to-service",
        "finance.read", "finance.quote", "finance.invoice.issue", "finance.payment.record",
        "finance.payment.allocate", "finance.credit.issue", "finance.refund", "finance.export",
        "shipping.read", "shipping.dispatch", "shipping.confirm", "shipping.claim-manage", "shipping.export",
        "crm.read", "crm.write", "crm.deactivate", "crm.export", "support.manage", "support.assign",
        "notifications.read", "notifications.manage-templates", "notifications.broadcast",
        "automation.read", "automation.manage", "automation.disable", "automation.approve-gate", "automation.export",
        "ai.read", "ai.execute", "ai.approve-actions",
        "reports.view", "reports.schedule", "reports.export", "reports.manage",
        "knowledge.read", "knowledge.manage", "knowledge.verify", "knowledge.approve",
        "subscription.view", "billing.manage",
        "saas.read", "saas.manage",
        "integrations.read", "integrations.manage", "integrations.revoke", "imports.execute", "webhooks.manage",
        "partners.read", "partners.manage",
        "users.read", "users.invite", "users.manage", "users.suspend",
        "roles.manage", "ownership.transfer", "organization.manage", "branches.manage", "users.export",
        "audit.read", "audit.export", "retention.manage", "platform.admin",
        "portal.read", "portal.orders.create", "portal.files.upload", "portal.revision.request",
        "portal.communicate", "portal.approve", "portal.profile.manage", "portal.users.manage",
        "portal.invoices.read", "portal.payments.read",
        "branding.read", "branding.manage",
        "customer-success.read",
        // Module 06: workforce and skills management.
        "workforce.read", "workforce.manage", "workforce.skills.manage",
        "workforce.assess", "workforce.verify", "workforce.availability.manage",
        "workforce.development.manage", "workforce.documents.read", "workforce.export",
        // Module 09: job costing and profitability.
        "costing.read", "costing.settings.manage", "costing.policies.manage", "costing.policies.approve",
        "costing.rates.manage", "costing.rates.approve", "costing.estimates.manage", "costing.estimates.approve",
        "costing.entries.manual", "costing.entries.approve", "costing.entries.adjust",
        "costing.labor.record", "costing.labor.approve", "costing.equipment.record", "costing.equipment.approve",
        "costing.overhead.manage", "costing.overhead.approve", "costing.overhead.run",
        "costing.adjustments.approve", "costing.finalize", "costing.reopen",
        "costing.profitability.read", "costing.analytics", "costing.export"
    };

    public static bool IsKnown(string permission) => All.Contains(permission);

    /// <summary>G06-S1 portal ceiling: the only permissions a clinic-scoped
    /// (dentist-portal) membership may ever hold. Invitation binding and role
    /// assignment both enforce this; the dentist role is seeded with exactly
    /// this set. Phase 45 adds portal.orders.create (own-clinic drafts only;
    /// never staff permissions). Phase 71 adds portal.approve: the collaboration
    /// decision route is gated on it, so without it every clinic user would get
    /// 403 on approve/reject while the UI offers the action.</summary>
    public static readonly IReadOnlySet<string> PortalCeiling = new HashSet<string>(StringComparer.Ordinal)
    {
        "portal.read", "portal.orders.create", "portal.files.upload", "portal.revision.request",
        "portal.communicate", "portal.approve", "portal.profile.manage", "portal.users.manage",
        "portal.invoices.read", "portal.payments.read"
    };

    /// <summary>Dentist (clinic-portal) baseline: the portal capabilities the
    /// core clinic workflows require (read, order drafting, uploads, revision
    /// requests, communication, version approvals). Administrative clinic
    /// capabilities (profile, team, billing) live in the other presets.</summary>
    public static readonly IReadOnlySet<string> DentistRolePermissions =
        PortalRolePresets.Dentist.Permissions;

    /// <summary>Pre-expansion Dentist grant shape, used only to migrate the
    /// original seeded role to the expanded dentist baseline without widening a
    /// customized role.</summary>
    internal static readonly IReadOnlySet<string> LegacyDentistBaseline = new HashSet<string>(StringComparer.Ordinal)
    {
        "portal.read", "portal.orders.create", "portal.approve"
    };

    /// <summary>True when the supplied grants are a portal-only subset that
    /// includes <c>portal.read</c> — the shape of the Dentist (clinic-portal)
    /// role. Role top-ups use this so a repurposed/staff role that happens to be
    /// named "Dentist" is never widened; callers leave it untouched and let the
    /// clinic-invite ceiling check reject the assignment instead.</summary>
    public static bool IsPortalRole(IEnumerable<string> permissions)
    {
        var set = permissions as IReadOnlySet<string>
            ?? new HashSet<string>(permissions, StringComparer.Ordinal);
        return set.Contains("portal.read") && set.All(PortalCeiling.Contains);
    }

    /// <summary>Portal grant coherence: every <c>portal.*</c> capability requires
    /// <c>portal.read</c> (the portal shell, case views and account gate all rely
    /// on it). In particular <c>portal.approve</c> without read would offer an
    /// action whose surrounding views are unreachable. Clinic assignment paths
    /// (invite/accept/set-roles/role-edit) reject such sets.</summary>
    public static bool IsValidPortalGrantSet(IEnumerable<string> permissions)
    {
        var set = permissions as IReadOnlySet<string>
            ?? new HashSet<string>(permissions, StringComparer.Ordinal);
        if (set.Any(p => p.StartsWith("portal.", StringComparison.Ordinal)) && !set.Contains("portal.read"))
            return false;
        return true;
    }
}

/// <summary>Per-request actor view built by the membership middleware from validated claims + fresh DB state.</summary>
public sealed record MembershipContext(
    Guid UserId,
    Guid MembershipId,
    Guid OrgId,
    Guid? BranchId,
    bool IsOwner,
    IReadOnlyList<string> Permissions,
    int TokenVersion,
    /// <summary>G06-S1: clinic scope for dentist-portal memberships (null for staff).
    /// Re-checked per request from the scope store, never trusted from claims alone.</summary>
    Guid? PortalClinicId = null)
{
    public bool Has(string permission) => IsOwner || Permissions.Contains(permission);
}
