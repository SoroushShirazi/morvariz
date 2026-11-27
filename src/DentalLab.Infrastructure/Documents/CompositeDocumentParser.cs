// MP24: bounded, local document parsers. No OCR, no external provider, no
// model. PDF text extraction uses PdfPig (Apache-2.0); DOCX uses the
// framework ZIP/XML stack with explicit expansion limits.

using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using DentalLab.Application.Documents;
using DentalLab.Application.Documents.Ports;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace DentalLab.Infrastructure.Documents;

public sealed class CompositeDocumentParser : IDocumentParser
{
    public const string PdfMethod = "pdf-text-v1";
    public const string TextMethod = "text-utf8-v1";
    public const string DocxMethod = "docx-text-v1";
    public const string UnsupportedMethod = "unsupported-v1";

    private const int MaxPdfPages = 300;
    private const int MaxChars = 500_000;
    private const int MaxTextLines = 8_000;

    public async Task<ParsedDocument> ParseAsync(
        Stream content, string contentType, string fileName, CancellationToken ct = default)
    {
        var type = (contentType ?? string.Empty).ToLowerInvariant();
        var name = (fileName ?? string.Empty).ToLowerInvariant();
        if (type == "application/pdf" || name.EndsWith(".pdf", StringComparison.Ordinal))
            return ParsePdf(content);
        if (type == "text/plain" || name.EndsWith(".txt", StringComparison.Ordinal))
            return await ParseTextAsync(content, ct);
        if (type == "application/vnd.openxmlformats-officedocument.wordprocessingml.document"
            || name.EndsWith(".docx", StringComparison.Ordinal))
            return await ParseDocxAsync(content, ct);
        if (type is "image/png" or "image/jpeg")
            return Unsupported("image-no-ocr-v1", "ocr-unavailable",
                "Image documents are stored and previewable, but OCR is not available in this deployment.");
        if (type == "application/zip")
            return Unsupported("archive-not-parsed", "archive-not-parsed",
                "Archive containers are not expanded by document processing.");
        if (type.StartsWith("model/", StringComparison.Ordinal))
            return Unsupported("non-document-format", "non-document-format",
                "CAD/mesh assets are not document-intelligence inputs.");
        return Unsupported(UnsupportedMethod, "unsupported-format",
            $"No parser is registered for '{contentType}'.");
    }

    private static ParsedDocument Unsupported(string method, string category, string detail) =>
        new(ParsedDocumentState.Unsupported, method, "none", null, 0, [], [],
            category, detail);

    private static ParsedDocument ParsePdf(Stream content)
    {
        var blocks = new List<ParsedBlock>();
        var warnings = new List<string>();
        var pageCount = 0;
        var chars = 0;
        var ordinal = 0;
        var partial = false;
        var textPages = 0;
        string? engineVersion = null;
        try
        {
            using var pdf = PdfDocument.Open(content);
            engineVersion = typeof(PdfDocument).Assembly.GetName().Version?.ToString();
            var pages = pdf.GetPages().ToList();
            pageCount = pages.Count;
            foreach (var page in pages.Take(MaxPdfPages))
            {
                var text = ContentOrderTextExtractor.GetText(page) ?? string.Empty;
                if (string.IsNullOrWhiteSpace(text))
                {
                    warnings.Add($"page-{page.Number}-has-no-text-layer");
                    continue;
                }
                textPages++;
                foreach (var raw in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
                {
                    var line = DocumentExtractionRules.CleanLine(raw);
                    if (line.Length == 0) continue;
                    if (chars + line.Length > MaxChars)
                    {
                        partial = true;
                        warnings.Add("text-truncated-by-parser-limit");
                        break;
                    }
                    chars += line.Length;
                    ordinal++;
                    blocks.Add(new ParsedBlock(page.Number, ordinal, "line", null, line));
                }
                if (chars >= MaxChars) { partial = true; break; }
            }
            if (pages.Count > MaxPdfPages)
            {
                partial = true;
                warnings.Add("page-limit-reached");
            }
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            var message = ex.Message ?? string.Empty;
            if (message.Contains("encrypt", StringComparison.OrdinalIgnoreCase)
                || message.Contains("password", StringComparison.OrdinalIgnoreCase))
            {
                return new ParsedDocument(ParsedDocumentState.Unsupported, PdfMethod, "PdfPig",
                    engineVersion, 0, [], ["password-protected"], "password-protected",
                    "Password-protected PDFs are not processed; the original is retained.");
            }
            return new ParsedDocument(ParsedDocumentState.Unsupported, PdfMethod, "PdfPig",
                engineVersion, 0, [], ["malformed-pdf"], "malformed-file",
                "The PDF structure could not be parsed: " + message);
        }

        if (textPages == 0)
            return new ParsedDocument(ParsedDocumentState.Unsupported, PdfMethod, "PdfPig",
                engineVersion, pageCount, [], ["no-text-layer"], "no-text-layer",
                "No embedded text layer was found. OCR is not available, so the content is not searchable.");
        var state = partial ? ParsedDocumentState.Partial : ParsedDocumentState.Completed;
        return new ParsedDocument(state, PdfMethod, "PdfPig", engineVersion, pageCount,
            blocks, warnings, partial ? "partial-extraction" : null,
            partial ? string.Join("; ", warnings) : null);
    }

    private static async Task<ParsedDocument> ParseTextAsync(Stream content, CancellationToken ct)
    {
        var text = await ReadBoundedAsync(content, MaxChars, ct);
        var truncated = text.Length >= MaxChars;
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var blocks = new List<ParsedBlock>();
        var paragraph = new StringBuilder();
        var ordinal = 0;
        var section = (string?)null;
        var added = 0;
        foreach (var raw in lines)
        {
            if (added >= MaxTextLines) { truncated = true; break; }
            var line = DocumentExtractionRules.CleanLine(raw);
            if (line.Length == 0)
            {
                if (paragraph.Length > 0)
                {
                    ordinal = AddParagraph(blocks, ordinal, ref section, paragraph.ToString());
                    added++;
                    paragraph.Clear();
                }
                continue;
            }
            if (IsMetadataLine(line))
            {
                if (paragraph.Length > 0)
                {
                    ordinal = AddParagraph(blocks, ordinal, ref section, paragraph.ToString());
                    added++;
                    paragraph.Clear();
                }
                ordinal = AddParagraph(blocks, ordinal, ref section, line, "line");
                added++;
                continue;
            }
            if (IsHeading(line))
            {
                if (paragraph.Length > 0)
                {
                    ordinal = AddParagraph(blocks, ordinal, ref section, paragraph.ToString());
                    added++;
                    paragraph.Clear();
                }
                section = line.Length > 200 ? line[..200] : line;
                ordinal = AddParagraph(blocks, ordinal, ref section, line, "heading");
                added++;
                continue;
            }
            if (paragraph.Length > 0) paragraph.Append(' ');
            paragraph.Append(line);
            if (paragraph.Length > 2_000)
            {
                ordinal = AddParagraph(blocks, ordinal, ref section, paragraph.ToString());
                added++;
                paragraph.Clear();
            }
        }
        if (paragraph.Length > 0)
            ordinal = AddParagraph(blocks, ordinal, ref section, paragraph.ToString());
        var warnings = new List<string>();
        if (truncated) warnings.Add("text-truncated-by-parser-limit");
        var state = truncated ? ParsedDocumentState.Partial : ParsedDocumentState.Completed;
        return new ParsedDocument(state, TextMethod, "System.Text", null, 1, blocks,
            warnings, truncated ? "partial-extraction" : null,
            truncated ? string.Join("; ", warnings) : null);
    }

    private static int AddParagraph(
        List<ParsedBlock> blocks, int ordinal, ref string? section, string text, string kind = "paragraph")
    {
        ordinal++;
        blocks.Add(new ParsedBlock(1, ordinal, kind, section, text));
        return ordinal;
    }

    private static bool IsHeading(string line) =>
        line.Length is >= 3 and <= 120
        && (line.EndsWith(':') || line.All(c => !char.IsLower(c)));

    /// <summary>A key/value line is kept as its own block so metadata provenance
    /// never depends on paragraph merging. It is still only candidate evidence.</summary>
    private static bool IsMetadataLine(string line)
    {
        var split = line.IndexOfAny([':', '=']);
        if (split <= 0 || split > 60) return false;
        if (line.Length - split - 1 is < 1 or > 300) return false;
        var label = line[..split].Trim();
        return label.Length is >= 2 and <= 60
            && label.All(c => char.IsLetterOrDigit(c) || char.IsWhiteSpace(c) || c is '.' or '-' or '_' or '/');
    }

    private static async Task<string> ReadBoundedAsync(Stream stream, int maxChars, CancellationToken ct)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true,
            bufferSize: 8192, leaveOpen: true);
        var buffer = new char[Math.Min(maxChars + 1, 64 * 1024)];
        var builder = new StringBuilder(Math.Min(maxChars, 64 * 1024));
        while (builder.Length < maxChars)
        {
            var read = await reader.ReadAsync(buffer.AsMemory(0,
                Math.Min(buffer.Length, maxChars - builder.Length + 1)), ct);
            if (read == 0) break;
            builder.Append(buffer, 0, read);
        }
        return builder.Length > maxChars ? builder.ToString(0, maxChars) : builder.ToString();
    }

    private static async Task<ParsedDocument> ParseDocxAsync(Stream content, CancellationToken ct)
    {
        const int maxEntries = 2_000;
        const long maxTotalUncompressed = 64L * 1024 * 1024;
        const long maxDocumentXml = 20L * 1024 * 1024;
        try
        {
            using var archive = new ZipArchive(content, ZipArchiveMode.Read, leaveOpen: true);
            if (archive.Entries.Count > maxEntries)
                return new ParsedDocument(ParsedDocumentState.Unsupported, DocxMethod,
                    "System.IO.Compression", null, 0, [], ["too-many-archive-entries"],
                    "resource-limit", "The DOCX container exceeds the entry limit.");
            var total = 0L;
            foreach (var entry in archive.Entries)
            {
                total += entry.Length;
                if (total > maxTotalUncompressed)
                    return new ParsedDocument(ParsedDocumentState.Unsupported, DocxMethod,
                        "System.IO.Compression", null, 0, [], ["archive-expansion-limit"],
                        "resource-limit", "The DOCX container exceeds the expansion limit.");
            }
            var main = archive.GetEntry("word/document.xml");
            if (main is null || main.Length > maxDocumentXml)
                return new ParsedDocument(ParsedDocumentState.Unsupported, DocxMethod,
                    "System.IO.Compression", null, 0, [], ["missing-document-xml"],
                    "malformed-file", "The DOCX container has no readable word/document.xml.");

            await using var stream = main.Open();
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = maxDocumentXml,
                MaxCharactersFromEntities = 0
            };
            using var reader = XmlReader.Create(stream, settings);
            var doc = XDocument.Load(reader, LoadOptions.None);
            XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
            var body = doc.Root?.Element(w + "body");
            if (body is null)
                return new ParsedDocument(ParsedDocumentState.Unsupported, DocxMethod,
                    "System.IO.Compression", null, 0, [], ["missing-body"],
                    "malformed-file", "The DOCX body is missing.");

            var blocks = new List<ParsedBlock>();
            var warnings = new List<string>();
            var page = 1;
            var ordinal = 0;
            var chars = 0;
            var truncated = false;
            string? section = null;
            var contentIndex = 0;
            foreach (var node in body.Elements())
            {
                ct.ThrowIfCancellationRequested();
                if (node.Name == w + "p")
                {
                    var style = node.Descendants(w + "pStyle").FirstOrDefault()?.Attribute(w + "val")?.Value;
                    var text = string.Concat(node.Descendants(w + "t").Select(t => t.Value)).Trim();
                    var pageBreak = node.Descendants(w + "br")
                        .Any(b => string.Equals(b.Attribute(w + "type")?.Value, "page", StringComparison.OrdinalIgnoreCase))
                        || node.Descendants(w + "lastRenderedPageBreak").Any();
                    if (text.Length > 0)
                    {
                        if (chars + text.Length > MaxChars) { truncated = true; break; }
                        chars += text.Length;
                        var kind = style?.StartsWith("Heading", StringComparison.OrdinalIgnoreCase) == true
                            || IsHeading(text) ? "heading" : "paragraph";
                        if (kind == "heading") section = text.Length > 200 ? text[..200] : text;
                        ordinal++;
                        blocks.Add(new ParsedBlock(page, ordinal, kind, section,
                            text.Length > 8_000 ? text[..8_000] : text));
                        contentIndex++;
                    }
                    if (pageBreak) page++;
                }
                else if (node.Name == w + "tbl")
                {
                    foreach (var row in node.Elements(w + "tr"))
                    {
                        var cells = row.Elements(w + "tc")
                            .Select(c => string.Concat(c.Descendants(w + "t").Select(t => t.Value)).Trim())
                            .ToList();
                        var line = string.Join(" | ", cells.Where(c => c.Length > 0));
                        if (line.Length == 0) continue;
                        if (chars + line.Length > MaxChars) { truncated = true; break; }
                        chars += line.Length;
                        ordinal++;
                        blocks.Add(new ParsedBlock(page, ordinal, "table-row", section,
                            line.Length > 8_000 ? line[..8_000] : line));
                        contentIndex++;
                    }
                }
            }
            if (contentIndex == 0)
                return new ParsedDocument(ParsedDocumentState.Unsupported, DocxMethod,
                    "System.IO.Compression", null, page, [], ["no-text-content"],
                    "no-text-layer", "The DOCX contains no readable text.");
            if (truncated) warnings.Add("text-truncated-by-parser-limit");
            warnings.Add("table-structure-approximate");
            var state = truncated ? ParsedDocumentState.Partial : ParsedDocumentState.Completed;
            return new ParsedDocument(state, DocxMethod, "System.IO.Compression", null, page,
                blocks, warnings, truncated ? "partial-extraction" : null,
                truncated ? "text-truncated-by-parser-limit" : null);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            return new ParsedDocument(ParsedDocumentState.Unsupported, DocxMethod,
                "System.IO.Compression", null, 0, [], ["malformed-docx"], "malformed-file",
                "The DOCX container could not be parsed: " + ex.Message);
        }
    }
}
