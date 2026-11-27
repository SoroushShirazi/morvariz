// Batch88: minimal clinic agreement — an organization↔clinic commercial
// reference with an explicit validity window. Prices live in the existing
// pricing configuration (price lists + clinic overrides); this record
// never invents prices, terms, or legal obligations.

namespace DentalLab.Domain.Crm;

public sealed class ClinicAgreement
{
    public Guid AgreementId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ClinicId { get; set; }
    /// <summary>Organization's agreement reference (required, verbatim).</summary>
    public string Reference { get; set; } = string.Empty;
    public DateOnly? ValidFrom { get; set; }
    public DateOnly? ValidTo { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
