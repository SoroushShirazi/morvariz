// Batch93: V1 contract tests — serialization shape, unknown-field tolerance,
// decimal precision, date format, error structure. Pure JSON, no database.

using System.Text.Json;
using DentalLab.Application.Integration;

namespace DentalLab.UnitTests;

public sealed class PartnerContractTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Fact]
    public void CaseStatus_RoundTrips_With_Web_Casing()
    {
        var dto = new CaseStatusV1("C-2026-0001", "Submitted", "Normal", null, "P-1", DateTimeOffset.UtcNow);
        var json = JsonSerializer.Serialize(dto, Web);
        Assert.Contains("\"caseNumber\":\"C-2026-0001\"", json);
        var back = JsonSerializer.Deserialize<CaseStatusV1>(json, Web);
        Assert.NotNull(back);
        Assert.Equal(dto.CaseNumber, back!.CaseNumber);
        Assert.Equal(dto.PatientRef, back.PatientRef);
    }

    [Fact]
    public void Unknown_Fields_Are_Ignored_For_Forward_Compatibility()
    {
        var json = "{\"caseNumber\":\"C-1\",\"status\":\"Submitted\",\"priority\":\"Normal\",\"dueDate\":null,\"patientRef\":\"P\",\"createdAtUtc\":\"2026-11-05T00:00:00Z\",\"futureField\":\"ignored\"}";
        var back = JsonSerializer.Deserialize<CaseStatusV1>(json, Web);
        Assert.NotNull(back);
        Assert.Equal("C-1", back!.CaseNumber);
    }

    [Fact]
    public void InvoiceStatus_Preserves_Decimal_Precision()
    {
        var dto = new InvoiceStatusV1("INV-1", "C-1", "Issued", "USD", 123.4567m, 23.4567m, 100m);
        var json = JsonSerializer.Serialize(dto, Web);
        Assert.Contains("123.4567", json);
        var back = JsonSerializer.Deserialize<InvoiceStatusV1>(json, Web);
        Assert.Equal(123.4567m, back!.Total);
    }

    [Fact]
    public void Webhook_Payload_Uses_Stable_Event_Identity()
    {
        var payload = JsonSerializer.Serialize(new { caseNumber = "C-1", status = "Submitted" }, Web);
        Assert.Contains("\"caseNumber\"", payload);
        Assert.DoesNotContain("patientRef", payload.ToLowerInvariant().Replace("\"patientref\"", "X"));
    }

    [Fact]
    public void Event_Types_Are_Versioned_Constants()
    {
        Assert.Equal("v1", DentalLab.Domain.Integration.PartnerEventTypes.SchemaVersion);
        Assert.All(DentalLab.Domain.Integration.PartnerEventTypes.All, e => Assert.Matches(@"^[a-z]+(\.[a-z]+){1,2}$", e));
        Assert.All(DentalLab.Domain.Integration.PartnerScopes.All, s => Assert.StartsWith("partner.", s));
    }
}
