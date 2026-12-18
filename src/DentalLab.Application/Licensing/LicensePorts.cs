// Licensing: store and file-source ports (thin EF/file adapters live in Infrastructure;
// rules live in LicenseService). Reads are explicit about org and never leak rows
// across tenants — the platform plane lists by explicit owner decision.

using DentalLab.Domain.Licensing;

namespace DentalLab.Application.Licensing;


/// <summary>Outcome of reading the offline license file. A missing file is a normal
/// (Found=false, Error=null) state; an unreadable/invalid file carries the reason so
/// the caller can log it and ignore it.</summary>
public sealed record LicenseFileRead(bool Found, LicenseFilePayload? Payload, string? Error);

public interface ILicenseFileSource
{
    /// <summary>Reads and verifies morvariz.lic. Never throws for a bad file.</summary>
    LicenseFileRead Read();
}
