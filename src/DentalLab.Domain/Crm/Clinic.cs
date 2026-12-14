// M05: clinic + dentist CRM roots (REQ-CRM-01/02/04). Tenant == OrgId; the dentist's clinic
// is a Guid reference checked by services (ADR-0008: no cross-schema FKs). Deactivation is
// explicit with reason + audit; hard-delete never happens (history must stay intact).
// REQ-CRM-04's open-order guard lands with M06 cases (no case table exists yet — recorded).

namespace DentalLab.Domain.Crm;

public sealed class Clinic
{
    public Guid ClinicId { get; set; }
    public Guid OrgId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? ContactName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    /// <summary>Contact preferences + consent (REQ-CRM-01): free-form, opt-out honored by convention.</summary>
    public string? Preferences { get; set; }
    public bool ContactConsent { get; set; } = true;
    public string? PreferredChannel { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class Dentist
{
    public Guid DentistId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ClinicId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Specialty { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
