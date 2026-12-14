// Batch85: manufacturer + product directory (organization-curated identity
// records, verbatim, no verification semantics — verification applies to
// documents only). Blind 404 for foreign ids; suspended orgs block writes.

using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Knowledge.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Knowledge;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Knowledge;

public sealed record ManufacturerDetails(
    Guid ManufacturerId, string Name, string? TradingName, string? Country,
    string? Website, string? SupportChannel, string? ExternalId, bool IsActive,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc);

public sealed class ManufacturerService(
    IManufacturerStore manufacturers,
    IKnowledgeProductStore products,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOrganizationStore orgs)
{
    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    private static string? BlankToNull(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    private static Result<string> CleanName(string? name)
    {
        name = (name ?? string.Empty).Trim();
        return name.Length is < 2 or > 200
            ? Result<string>.Fail(Errors.Validation("Manufacturer name is required (2-200 characters)."))
            : Result<string>.Ok(name);
    }

    public async Task<Result<IReadOnlyList<ManufacturerDetails>>> SearchAsync(
        MembershipContext ctx, string? query, bool? isActive, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.read")) return Result<IReadOnlyList<ManufacturerDetails>>.Fail(Errors.Forbidden());
        query = BlankToNull(query);
        if (query is not null && query.Length > 100)
            return Result<IReadOnlyList<ManufacturerDetails>>.Fail(Errors.Validation("Search is limited to 100 characters."));
        var rows = await manufacturers.SearchAsync(ctx.OrgId, query, isActive, 50, ct);
        return Result<IReadOnlyList<ManufacturerDetails>>.Ok(rows.Select(ToDetails).ToList());
    }

    public async Task<Result<ManufacturerDetails>> GetAsync(
        MembershipContext ctx, Guid manufacturerId, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.read")) return Result<ManufacturerDetails>.Fail(Errors.Forbidden());
        var row = await manufacturers.GetAsync(manufacturerId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<ManufacturerDetails>.Fail(Errors.NotFound("manufacturer", manufacturerId.ToString()));
        return Result<ManufacturerDetails>.Ok(ToDetails(row));
    }

    public async Task<Result<ManufacturerDetails>> CreateAsync(
        MembershipContext ctx, string name, string? tradingName, string? country,
        string? website, string? supportChannel, string? externalId, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.manage")) return Result<ManufacturerDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ManufacturerDetails>.Fail(writable.Error);
        var cleaned = CleanName(name);
        if (cleaned.IsFailure) return Result<ManufacturerDetails>.Fail(cleaned.Error);
        tradingName = BlankToNull(tradingName);
        country = BlankToNull(country);
        website = BlankToNull(website);
        supportChannel = BlankToNull(supportChannel);
        externalId = BlankToNull(externalId);
        if (tradingName is not null && tradingName.Length > 200)
            return Result<ManufacturerDetails>.Fail(Errors.Validation("Trading name is limited to 200 characters."));
        if (country is not null && country.Length > 100)
            return Result<ManufacturerDetails>.Fail(Errors.Validation("Country is limited to 100 characters."));
        if (website is not null && (website.Length > 500 || !Uri.TryCreate(website, UriKind.Absolute, out _)))
            return Result<ManufacturerDetails>.Fail(Errors.Validation("Website must be an absolute URL (max 500 characters) when provided."));
        if (supportChannel is not null && supportChannel.Length > 500)
            return Result<ManufacturerDetails>.Fail(Errors.Validation("Support channel is limited to 500 characters."));
        if (externalId is not null && externalId.Length > 100)
            return Result<ManufacturerDetails>.Fail(Errors.Validation("Manufacturer identifier is limited to 100 characters."));
        if (await manufacturers.GetByNameAsync(ctx.OrgId, cleaned.Value, ct) is not null)
            return Result<ManufacturerDetails>.Fail(Errors.Conflict($"Manufacturer '{cleaned.Value}' already exists."));
        var row = new Manufacturer
        {
            ManufacturerId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            Name = cleaned.Value,
            TradingName = tradingName,
            Country = country,
            Website = website,
            SupportChannel = supportChannel,
            ExternalId = externalId,
            IsActive = true,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await manufacturers.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<ManufacturerDetails>.Fail(Errors.Conflict($"Manufacturer '{cleaned.Value}' already exists.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "knowledge.manufacturer.created",
            "manufacturer", row.ManufacturerId.ToString(), "success", detail: row.Name, ct: ct);
        return Result<ManufacturerDetails>.Ok(ToDetails(row));
    }

    public async Task<Result<ManufacturerDetails>> UpdateAsync(
        MembershipContext ctx, Guid manufacturerId, string name, string? tradingName, string? country,
        string? website, string? supportChannel, string? externalId, bool isActive, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.manage")) return Result<ManufacturerDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ManufacturerDetails>.Fail(writable.Error);
        var row = await manufacturers.GetAsync(manufacturerId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<ManufacturerDetails>.Fail(Errors.NotFound("manufacturer", manufacturerId.ToString()));
        var cleaned = CleanName(name);
        if (cleaned.IsFailure) return Result<ManufacturerDetails>.Fail(cleaned.Error);
        tradingName = BlankToNull(tradingName);
        country = BlankToNull(country);
        website = BlankToNull(website);
        supportChannel = BlankToNull(supportChannel);
        externalId = BlankToNull(externalId);
        if (tradingName is not null && tradingName.Length > 200)
            return Result<ManufacturerDetails>.Fail(Errors.Validation("Trading name is limited to 200 characters."));
        if (country is not null && country.Length > 100)
            return Result<ManufacturerDetails>.Fail(Errors.Validation("Country is limited to 100 characters."));
        if (website is not null && (website.Length > 500 || !Uri.TryCreate(website, UriKind.Absolute, out _)))
            return Result<ManufacturerDetails>.Fail(Errors.Validation("Website must be an absolute URL (max 500 characters) when provided."));
        if (supportChannel is not null && supportChannel.Length > 500)
            return Result<ManufacturerDetails>.Fail(Errors.Validation("Support channel is limited to 500 characters."));
        if (externalId is not null && externalId.Length > 100)
            return Result<ManufacturerDetails>.Fail(Errors.Validation("Manufacturer identifier is limited to 100 characters."));
        if (!string.Equals(row.Name, cleaned.Value, StringComparison.Ordinal))
        {
            if (await manufacturers.GetByNameAsync(ctx.OrgId, cleaned.Value, ct) is not null)
                return Result<ManufacturerDetails>.Fail(Errors.Conflict($"Manufacturer '{cleaned.Value}' already exists."));
            row.Name = cleaned.Value;
        }
        row.TradingName = tradingName;
        row.Country = country;
        row.Website = website;
        row.SupportChannel = supportChannel;
        row.ExternalId = externalId;
        row.IsActive = isActive;
        await manufacturers.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<ManufacturerDetails>.Fail(Errors.Conflict("Manufacturer changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "knowledge.manufacturer.updated",
            "manufacturer", row.ManufacturerId.ToString(), "success", detail: row.Name, ct: ct);
        return Result<ManufacturerDetails>.Ok(ToDetails(row));
    }

    private static ManufacturerDetails ToDetails(Manufacturer m) => new(
        m.ManufacturerId, m.Name, m.TradingName, m.Country, m.Website, m.SupportChannel,
        m.ExternalId, m.IsActive, m.CreatedByMembershipId, m.CreatedAtUtc);
}
