// G44 (fazes 431-440): catalog-item CSV import (REQ-IMP).
// Upload needs catalog.manage; job reads need catalog.read. Parsing is a strict
// RFC-4180-subset CSV reader (no new package): comma delimiter, quoted fields,
// CRLF/LF, BOM stripped. ZIP-magic (.xlsx) and binary (NUL) content is rejected
// with Save-As-CSV guidance — never sniffed as data. Limits: 2 MiB, 1000 data
// rows, 32 columns, 2000 chars/cell. File bytes are never persisted.
// Preview validates WITHOUT persisting (checks mirror CatalogService.CheckItem;
// CatalogService stays authoritative at execute). Execute revalidates live state
// (existing codes are skipped as duplicates, races included) and applies creates
// row-by-row with per-row outcomes — partial success is reported exactly, never
// as full success. Re-executing an Executed job returns its summary untouched.

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Catalog;
using DentalLab.Application.Catalog.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Import.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Import;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Import;

public sealed record ImportRowOutcome(
    int Row, string Code, string Outcome, string? Error);

public sealed record ImportJobDetails(
    Guid JobId, string Entity, string FileName, long FileSize, string Status,
    int TotalRows, int ValidRows, int InvalidRows, int DuplicateRows,
    int CreatedCount, int SkippedCount, int FailedCount,
    IReadOnlyList<ImportRowOutcome> Preview, IReadOnlyList<ImportRowOutcome> Results,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? ExecutedAtUtc);

public sealed class ImportService(
    IImportJobStore jobs,
    ICatalogStore catalog,
    CatalogService catalogService,
    IOrganizationStore orgs,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    public const long MaxBytes = 2 * 1024 * 1024;
    public const int MaxRows = 1000;
    public const int MaxColumns = 32;
    public const int MaxCell = 2000;

    private static readonly string[] RequiredFields = ["code", "name", "category", "unit", "basePrice"];
    private static readonly string[] OptionalFields = ["currency", "description"];

    public async Task<Result<ImportJobDetails>> UploadAsync(
        MembershipContext ctx, string fileName, byte[] bytes, string mappingJson,
        CancellationToken ct = default)
    {
        if (!ctx.Has("catalog.manage")) return Result<ImportJobDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ImportJobDetails>.Fail(writable.Error);

        fileName = (fileName ?? string.Empty).Trim();
        if (!fileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
            return Result<ImportJobDetails>.Fail(Errors.Validation(
                "Only .csv files are supported. In Excel use Save As → CSV, then upload the .csv file."));
        if (bytes is null || bytes.Length == 0)
            return Result<ImportJobDetails>.Fail(Errors.Validation("An uploaded file is required."));
        if (bytes.Length > MaxBytes)
            return Result<ImportJobDetails>.Fail(Errors.Validation(
                $"File is limited to {MaxBytes / 1024 / 1024} MiB."));
        if (bytes.Length >= 4 && bytes[0] == 0x50 && bytes[1] == 0x4B && bytes[2] == 0x03 && bytes[3] == 0x04)
            return Result<ImportJobDetails>.Fail(Errors.Validation(
                "This looks like an Excel (.xlsx) file, not CSV. In Excel use Save As → CSV, then upload the .csv file."));
        if (Array.IndexOf(bytes, (byte)0) >= 0)
            return Result<ImportJobDetails>.Fail(Errors.Validation("Binary content is not valid CSV."));

        string text;
        try { text = Encoding.UTF8.GetString(bytes); }
        catch (Exception) { return Result<ImportJobDetails>.Fail(Errors.Validation("File must be valid UTF-8 text.")); }
        List<List<string>> table;
        try { table = ParseCsv(text); }
        catch (ImportValidationException ex) { return Result<ImportJobDetails>.Fail(Errors.Validation(ex.Message)); }
        if (table.Count == 0)
            return Result<ImportJobDetails>.Fail(Errors.Validation("CSV has no rows (a header row is required)."));
        var header = table[0];
        if (header.Count > MaxColumns)
            return Result<ImportJobDetails>.Fail(Errors.Validation($"CSV is limited to {MaxColumns} columns."));
        var dataRows = table.Skip(1).Where(r => r.Any(c => !string.IsNullOrWhiteSpace(c))).ToList();
        if (dataRows.Count == 0)
            return Result<ImportJobDetails>.Fail(Errors.Validation("CSV has no data rows."));
        if (dataRows.Count > MaxRows)
            return Result<ImportJobDetails>.Fail(Errors.Validation($"CSV is limited to {MaxRows} data rows."));

        Dictionary<string, int> mapping;
        try
        {
            mapping = JsonSerializer.Deserialize<Dictionary<string, int>>(mappingJson ?? "{}")
                ?? new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        }
        catch (JsonException)
        {
            return Result<ImportJobDetails>.Fail(Errors.Validation("Column mapping must be a JSON object of field → column index."));
        }
        var ci = StringComparer.OrdinalIgnoreCase;
        foreach (var required in RequiredFields)
            if (!mapping.Keys.Any(k => ci.Equals(k, required)))
                return Result<ImportJobDetails>.Fail(Errors.Validation($"Column mapping must include '{required}'."));
        foreach (var kv in mapping)
        {
            if (!RequiredFields.Any(f => ci.Equals(f, kv.Key)) && !OptionalFields.Any(f => ci.Equals(f, kv.Key)))
                return Result<ImportJobDetails>.Fail(Errors.Validation($"Unknown mapped field '{kv.Key}'."));
            if (kv.Value < 0 || kv.Value >= header.Count)
                return Result<ImportJobDetails>.Fail(Errors.Validation(
                    $"Mapped column {kv.Value} for '{kv.Key}' is outside the file's {header.Count} columns."));
        }
        if (mapping.Values.Distinct().Count() != mapping.Values.Count)
            return Result<ImportJobDetails>.Fail(Errors.Validation("Each field must map to a different column."));

        string Cell(List<string> row, string field)
        {
            var idx = mapping.First(kv => ci.Equals(kv.Key, field)).Value;
            return idx < row.Count ? row[idx].Trim() : string.Empty;
        }

        var preview = new List<ImportRowOutcome>();
        var validRows = new List<Dictionary<string, string>>();
        var seenCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var invalid = 0;
        var duplicates = 0;
        var rowNumber = 1; // 1-based data rows (header is not counted)
        foreach (var row in dataRows)
        {
            rowNumber++;
            if (row.Count > MaxColumns || row.Any(c => c.Length > MaxCell))
            {
                invalid++;
                preview.Add(new ImportRowOutcome(rowNumber - 1, string.Empty, "invalid",
                    $"Row exceeds limits ({MaxColumns} columns, {MaxCell} characters per cell)."));
                continue;
            }
            var code = Cell(row, "code");
            var name = Cell(row, "name");
            var category = Cell(row, "category");
            var unit = Cell(row, "unit");
            var priceText = Cell(row, "basePrice");
            var currency = mapping.Keys.Any(k => ci.Equals(k, "currency")) ? Cell(row, "currency") : "USD";
            var description = mapping.Keys.Any(k => ci.Equals(k, "description")) ? Cell(row, "description") : string.Empty;
            var error = CheckRow(code, name, category, unit, priceText, currency);
            if (error is not null)
            {
                invalid++;
                preview.Add(new ImportRowOutcome(rowNumber - 1, code, "invalid", error));
                continue;
            }
            var normalized = code.Trim().ToUpperInvariant();
            if (!seenCodes.Add(normalized))
            {
                duplicates++;
                preview.Add(new ImportRowOutcome(rowNumber - 1, code, "duplicate",
                    $"Code '{normalized}' appears more than once in this file."));
                continue;
            }
            if (await catalog.CodeExistsAsync(ctx.OrgId, normalized, null, ct))
            {
                duplicates++;
                preview.Add(new ImportRowOutcome(rowNumber - 1, code, "duplicate",
                    $"Code '{normalized}' already exists and will be skipped."));
                continue;
            }
            validRows.Add(new Dictionary<string, string>
            {
                ["code"] = code.Trim(), ["name"] = name.Trim(), ["category"] = category.Trim(),
                ["unit"] = unit.Trim(), ["price"] = priceText.Trim(),
                ["currency"] = currency.Trim(), ["description"] = description.Trim()
            });
            preview.Add(new ImportRowOutcome(rowNumber - 1, code, "valid", null));
        }

        var hash = Convert.ToHexString(SHA256.HashData(bytes));
        var job = new ImportJob
        {
            OrgId = ctx.OrgId, Entity = "catalog-item", FileName = Path.GetFileName(fileName),
            FileHash = hash, FileSize = bytes.Length, MappingJson = mappingJson,
            Status = ImportJobStatus.Previewed,
            TotalRows = dataRows.Count, ValidRows = validRows.Count,
            InvalidRows = invalid, DuplicateRows = duplicates,
            RowsJson = JsonSerializer.Serialize(validRows),
            PreviewJson = JsonSerializer.Serialize(preview),
            ResultsJson = "[]",
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
        };
        await jobs.AddAsync(job, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "import.uploaded",
            "import-job", job.JobId.ToString(), "success",
            detail: $"{fileName}: {validRows.Count}/{dataRows.Count} valid", ct: ct);
        return Result<ImportJobDetails>.Ok(ToDetails(job, preview, []));
    }

    public async Task<Result<ImportJobDetails>> GetAsync(
        MembershipContext ctx, Guid jobId, CancellationToken ct = default)
    {
        if (!ctx.Has("catalog.read")) return Result<ImportJobDetails>.Fail(Errors.Forbidden());
        var job = await jobs.GetAsync(jobId, ct);
        if (job is null || job.OrgId != ctx.OrgId)
            return Result<ImportJobDetails>.Fail(Errors.NotFound("import-job", jobId.ToString()));
        return Result<ImportJobDetails>.Ok(ToDetails(job,
            ReadOutcomes(job.PreviewJson), ReadOutcomes(job.ResultsJson)));
    }

    public async Task<Result<ImportJobPage>> ListAsync(
        MembershipContext ctx, int page, int pageSize, CancellationToken ct = default)
    {
        if (!ctx.Has("catalog.read")) return Result<ImportJobPage>.Fail(Errors.Forbidden());
        var found = await jobs.ListAsync(ctx.OrgId, page, pageSize, ct);
        return Result<ImportJobPage>.Ok(new ImportJobPage(
            found.Items, found.Total));
    }

    public async Task<Result<ImportJobDetails>> ExecuteAsync(
        MembershipContext ctx, Guid jobId, CancellationToken ct = default)
    {
        if (!ctx.Has("catalog.manage")) return Result<ImportJobDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ImportJobDetails>.Fail(writable.Error);
        var job = await jobs.GetAsync(jobId, ct);
        if (job is null || job.OrgId != ctx.OrgId)
            return Result<ImportJobDetails>.Fail(Errors.NotFound("import-job", jobId.ToString()));
        // Idempotent re-execution: an Executed job returns its recorded summary untouched.
        if (job.Status == ImportJobStatus.Executed)
            return Result<ImportJobDetails>.Ok(ToDetails(job, [], ReadOutcomes(job.ResultsJson)));
        if (job.Status != ImportJobStatus.Previewed)
            return Result<ImportJobDetails>.Fail(Errors.Conflict(
                $"Only previewed jobs can execute (current: {job.Status})."));

        var rows = JsonSerializer.Deserialize<List<Dictionary<string, string>>>(job.RowsJson)
            ?? new List<Dictionary<string, string>>();
        var results = new List<ImportRowOutcome>();
        var created = 0;
        var skipped = 0;
        var failed = 0;
        var rowNumber = 0;
        foreach (var row in rows)
        {
            rowNumber++;
            var code = row.GetValueOrDefault("code", string.Empty).Trim().ToUpperInvariant();
            // Live revalidation: the catalog may have changed since preview.
            if (await catalog.CodeExistsAsync(ctx.OrgId, code, null, ct))
            {
                skipped++;
                results.Add(new ImportRowOutcome(rowNumber, code, "skipped-duplicate",
                    $"Code '{code}' now exists and was skipped."));
                continue;
            }
            if (!decimal.TryParse(row.GetValueOrDefault("price", string.Empty),
                    NumberStyles.Number, CultureInfo.InvariantCulture, out var price))
            {
                failed++;
                results.Add(new ImportRowOutcome(rowNumber, code, "failed", "Base price is not a number."));
                continue;
            }
            var outcome = await catalogService.CreateItemAsync(ctx,
                row.GetValueOrDefault("code", string.Empty), row.GetValueOrDefault("name", string.Empty),
                row.GetValueOrDefault("category", string.Empty), row.GetValueOrDefault("unit", string.Empty),
                price, row.GetValueOrDefault("currency", "USD"), row.GetValueOrDefault("description", string.Empty), ct);
            if (outcome.IsSuccess)
            {
                created++;
                results.Add(new ImportRowOutcome(rowNumber, code, "created", null));
            }
            else if (outcome.Error?.Code == "conflict")
            {
                // Lost a create race (or a code landed after preview): skip, never duplicate.
                skipped++;
                results.Add(new ImportRowOutcome(rowNumber, code, "skipped-duplicate", outcome.Error.Message));
            }
            else
            {
                failed++;
                results.Add(new ImportRowOutcome(rowNumber, code, "failed",
                    outcome.Error?.Message ?? outcome.Error?.Code ?? "failed"));
            }
        }

        job.Status = ImportJobStatus.Executed;
        job.ResultsJson = JsonSerializer.Serialize(results);
        job.CreatedCount = created;
        job.SkippedCount = skipped;
        job.FailedCount = failed;
        job.ExecutedAtUtc = clock.UtcNow;
        await jobs.UpdateAsync(job, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<ImportJobDetails>.Fail(Errors.Conflict("Import job was modified concurrently; reload and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "import.executed",
            "import-job", job.JobId.ToString(), "success",
            detail: $"{created} created, {skipped} skipped, {failed} failed", ct: ct);
        return Result<ImportJobDetails>.Ok(ToDetails(job, [], results));
    }

    // Mirrors CatalogService.CheckItem messages (authoritative check reruns at execute).
    private static string? CheckRow(
        string code, string name, string category, string unit, string priceText, string currency)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Trim().Length is < 2 or > 32)
            return "Item code is required (2-32 characters).";
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length is < 2 or > 200)
            return "Item name is required (2-200 characters).";
        if (string.IsNullOrWhiteSpace(category) || category.Trim().Length is < 2 or > 100)
            return "Category is required (2-100 characters).";
        if (string.IsNullOrWhiteSpace(unit) || unit.Trim().Length is < 1 or > 32)
            return "Unit is required.";
        if (!decimal.TryParse(priceText.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var price)
            || price < 0 || price > 999_999_999)
            return "Base price must be between 0 and 999,999,999.";
        if (string.IsNullOrWhiteSpace(currency) || currency.Trim().Length != 3)
            return "Currency must be a 3-letter code.";
        return null;
    }

    private static List<List<string>> ParseCsv(string text)
    {
        // Strict subset: commas, double-quote escaping ("" inside quotes), CR/LF/CRLF
        // rows. Anything else structural (unbalanced quotes) is a validation error.
        text = text.TrimStart('\uFEFF');
        var table = new List<List<string>>();
        var row = new List<string>();
        var cell = new StringBuilder();
        var inQuotes = false;
        var i = 0;
        while (i < text.Length)
        {
            var c = text[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i += 2; }
                    else { inQuotes = false; i++; }
                }
                else { cell.Append(c); i++; }
            }
            else if (c == '"')
            {
                if (cell.Length == 0) { inQuotes = true; i++; }
                else throw new ImportValidationException("Unescaped quote inside a field (wrap the field in quotes).");
            }
            else if (c == ',') { row.Add(cell.ToString()); cell.Clear(); i++; }
            else if (c == '\r' || c == '\n')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                i++;
                row.Add(cell.ToString()); cell.Clear();
                table.Add(row); row = new List<string>();
            }
            else { cell.Append(c); i++; }
        }
        if (inQuotes) throw new ImportValidationException("Unbalanced quote in the CSV file.");
        if (cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); table.Add(row); }
        return table;
    }

    private static ImportJobDetails ToDetails(
        ImportJob job, IReadOnlyList<ImportRowOutcome> preview, IReadOnlyList<ImportRowOutcome> results) =>
        new(job.JobId, job.Entity, job.FileName, job.FileSize, job.Status.ToString(),
            job.TotalRows, job.ValidRows, job.InvalidRows, job.DuplicateRows,
            job.CreatedCount, job.SkippedCount, job.FailedCount,
            preview, results, job.CreatedAtUtc, job.ExecutedAtUtc);

    private static List<ImportRowOutcome> ReadOutcomes(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<ImportRowOutcome>>(json) ?? [];
        }
        catch (JsonException) { return []; }
    }

    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    private sealed class ImportValidationException(string message) : Exception(message);
}
