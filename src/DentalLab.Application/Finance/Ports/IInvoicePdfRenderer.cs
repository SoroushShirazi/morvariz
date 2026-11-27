// FIN-PDF: invoice PDF rendering contract (text + numbers only; no images,
// no external fonts — resolved from OS font collection at runtime).

namespace DentalLab.Application.Finance.Ports;

public interface IInvoicePdfRenderer
{
    /// <summary>Render a print-ready A4 invoice. Throws only on empty input;
    /// never returns null. Persian/Arabic text is shaped by the renderer.</summary>
    byte[] Render(InvoiceDetails invoice, string orgLegalName, DateTimeOffset generatedAtUtc);
}
