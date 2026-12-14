// FIN-PDF renderer smoke tests (no DB): valid PDF bytes, embedded shaped text,
// metadata title. Visual glyph review stays a manual first-invoice step.

using System.Text;
using DentalLab.Application.Finance;
using DentalLab.Infrastructure.Finance;

namespace DentalLab.IntegrationTests;

public sealed class InvoicePdfRenderTests
{
    private static InvoiceDetails Sample(string clinic, string desc) => new(
        Guid.NewGuid(), "INV-2026-0007", Guid.NewGuid(), "CASE-11",
        Guid.NewGuid(), clinic, "USD",
        300m, 0m, 300m, 100m, 200m, "Issued",
        DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(14)), null,
        [new InvoiceLineDetails(Guid.NewGuid(), null, desc, 2, 150m, 300m)],
        [new PaymentDetails(Guid.NewGuid(), 100m, "USD", "Cash", "R-1", Guid.NewGuid(), DateTimeOffset.UtcNow)],
        DateTimeOffset.UtcNow);

    [Fact]
    public void Render_Latin_Invoice_Is_Valid_Pdf()
    {
        var bytes = new InvoicePdfRenderer().Render(Sample("Test Clinic", "Zirconia Crown"), "Test Lab", DateTimeOffset.UtcNow);
        Assert.True(bytes.Length > 2048, $"pdf too small: {bytes.Length}");
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
        Assert.Contains("INV-2026-0007", Encoding.ASCII.GetString(bytes));
    }

    [Fact]
    public void Render_Persian_Invoice_Embeds_Shaped_Text()
    {
        var bytes = new InvoicePdfRenderer().Render(
            Sample("کلینیک لبخند", "روکش زیرکونیا"), "لابراتوار دنتال", DateTimeOffset.UtcNow);
        Assert.True(bytes.Length > 2048, $"pdf too small: {bytes.Length}");
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
        // Subset font with a ToUnicode map = real shaped glyphs embedded
        // (not missing-font tofu), plus the ASCII metadata title.
        Assert.Contains("ToUnicode", Encoding.ASCII.GetString(bytes));
        Assert.Contains("INV-2026-0007", Encoding.ASCII.GetString(bytes));
    }
}
