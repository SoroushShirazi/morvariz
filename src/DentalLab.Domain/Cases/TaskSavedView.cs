// M38: per-member saved task-queue views. A view is a NAMED filter preset owned
// by one membership (never shared across members or orgs — private by product
// rule). The filter SHAPE is validated by the service against the task search
// contract (assignedTo/status/overdueOnly); JSON keeps the row forward-
// compatible without schema churn. ADR-0008: owner/org links are Guid
// references checked by the service, never cross-schema FKs.

namespace DentalLab.Domain.Cases;

public sealed class TaskSavedView
{
    public Guid ViewId { get; set; }
    public Guid OrgId { get; set; }
    public Guid OwnerMembershipId { get; set; }
    public string Name { get; set; } = string.Empty;
    /// <summary>Validated filter preset: {"assignedTo":..,"status":..,"overdueOnly":..}.</summary>
    public string FiltersJson { get; set; } = "{}";
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
