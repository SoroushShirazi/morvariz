// MP24: parser seam. Parser SDKs live in Infrastructure; Application only sees
// bounded, page-aware text and explicit limitations. No parser writes storage.

namespace DentalLab.Application.Documents.Ports;

public sealed record ParsedBlock(
    int PageNumber, int Ordinal, string Kind, string? SectionTitle, string Text);

public enum ParsedDocumentState
{
    Completed = 0,
    Partial = 1,
    Unsupported = 2
}

public sealed record ParsedDocument(
    ParsedDocumentState State,
    string Method,
    string Engine,
    string? EngineVersion,
    int PageCount,
    IReadOnlyList<ParsedBlock> Blocks,
    IReadOnlyList<string> Warnings,
    string? FailureCategory,
    string? FailureDetail);

public interface IDocumentParser
{
    Task<ParsedDocument> ParseAsync(
        Stream content, string contentType, string fileName, CancellationToken ct = default);
}
