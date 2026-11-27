// Batch89: clinic contacts — multiple authorized contact persons per clinic.
// Categories are classifications, never permissions. A financial contact
// gains no invoice access from their category; authorization stays explicit.

namespace DentalLab.Domain.Crm;

public static class ContactCategory
{
    public const string Clinical = "Clinical";
    public const string Order = "Order";
    public const string Admin = "Admin";
    public const string Finance = "Finance";
    public const string Procurement = "Procurement";
    public const string General = "General";

    public static readonly string[] All = [Clinical, Order, Admin, Finance, Procurement, General];
    public static bool IsSupported(string? v) => v is not null && All.Contains(v, StringComparer.Ordinal);
}

public sealed class ClinicContact
{
    public Guid ContactId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ClinicId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Category { get; set; } = ContactCategory.General;
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
