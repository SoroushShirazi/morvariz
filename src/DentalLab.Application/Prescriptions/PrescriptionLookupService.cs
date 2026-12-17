// Module 03: lookup composition + configurable shade catalog. Products and
// materials come from existing authoritative Catalog/Inventory stores; teeth
// come from the canonical ToothNumbering catalog; shade systems/values are
// org-configurable options seeded with sensible defaults.

using System.Text.RegularExpressions;
using DentalLab.Application.Audit;
using DentalLab.Application.Catalog.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Application.Prescriptions.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Prescriptions;

namespace DentalLab.Application.Prescriptions;

public sealed partial class PrescriptionLookupService(
    IPrescriptionStore store,
    ICatalogStore catalog,
    IInventoryItemStore inventory,
    IOrganizationStore orgs,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9_.-]{0,63}$")]
    private static partial Regex OptionCodeRegex();

    private static readonly (string Code, string Name, string[] Values)[] DefaultShadeSystems =
    [
        ("VITA_CLASSICAL", "VITA Classical", ["A1","A2","A3","A3.5","A4","B1","B2","B3","B4","C1","C2","C3","C4","D2","D3","D4"]),
        ("VITA_3D_MASTER", "VITA 3D Master", ["0M1","0M2","0M3","1M1","1M2","2L1.5","2M1","2M2","2R1.5","3L1.5","3M1","3M2","4L1.5","4M1","5M1"]),
        ("BLEACH", "Bleach", ["BL1","BL2","BL3","BL4"])
    ];

    public async Task EnsureShadeDefaultsAsync(Guid orgId, CancellationToken ct = default)
    {
        var existing = await store.ListLookupOptionsAsync(orgId, null, activeOnly: false, ct);
        if (existing.Count > 0) return;
        var now = clock.UtcNow;
        var sort = 0;
        var rows = new List<PrescriptionLookupOption>();
        foreach (var (code, name, values) in DefaultShadeSystems)
        {
            sort += 10;
            rows.Add(new PrescriptionLookupOption
            {
                OptionId = Guid.NewGuid(), OrgId = orgId, Kind = PrescriptionLookupKinds.ShadeSystem,
                Code = code, Name = name, SortOrder = sort, IsActive = true,
                CreatedByMembershipId = Guid.Empty, CreatedAtUtc = now
            });
            var vsort = 0;
            foreach (var value in values)
            {
                vsort += 10;
                rows.Add(new PrescriptionLookupOption
                {
                    OptionId = Guid.NewGuid(), OrgId = orgId, Kind = PrescriptionLookupKinds.ShadeValue,
                    Code = $"{code}:{value}", Name = value, ParentCode = code, SortOrder = vsort,
                    IsActive = true, CreatedByMembershipId = Guid.Empty, CreatedAtUtc = now
                });
            }
        }
        try
        {
            foreach (var row in rows) await store.AddLookupOptionAsync(row, ct);
            await uow.SaveChangesAsync(ct);
        }
        catch (UniqueIndexConflictException)
        {
            // Another request seeded concurrently; the unique index keeps one copy.
        }
    }

    public async Task<PrescriptionLookupCatalog> BuildLookupCatalogAsync(
        Guid orgId, bool includeOptionRows, CancellationToken ct = default)
    {
        await EnsureShadeDefaultsAsync(orgId, ct);
        var itemsPage = await catalog.SearchAsync(orgId, null, null, includeInactive: false, 1, 200, ct);
        var items = itemsPage.Items
            .Select(i => new PrescriptionCatalogItemOption(i.ItemId, i.Code, i.Name, i.Category, i.Unit, i.IsActive))
            .OrderBy(i => i.Category).ThenBy(i => i.Name).ToList();
        var matsPage = await inventory.SearchAsync(orgId, null, null, isActive: true, 1, 200, ct, "name");
        var materials = matsPage.Items
            .Select(i => new PrescriptionMaterialOption(i.ItemId, i.Sku, i.Name, i.Manufacturer, i.Category, i.Unit, i.IsActive))
            .OrderBy(i => i.Name).ToList();
        var options = await store.ListLookupOptionsAsync(orgId, null, activeOnly: true, ct);
        var shadeSystems = options.Where(o => o.Kind == PrescriptionLookupKinds.ShadeSystem)
            .Select(o => new PrescriptionShadeSystemOption(o.Code, o.Name, o.SortOrder, o.IsActive)).ToList();
        var shadeValues = options.Where(o => o.Kind == PrescriptionLookupKinds.ShadeValue)
            .Select(o =>
            {
                var sys = shadeSystems.FirstOrDefault(s => string.Equals(s.Code, o.ParentCode, StringComparison.OrdinalIgnoreCase));
                return new PrescriptionShadeOption(o.Code, o.Name, o.ParentCode ?? string.Empty,
                    sys?.Name ?? o.ParentCode ?? string.Empty, o.SortOrder, o.IsActive);
            }).ToList();
        var teeth = ToothNumbering.All.Select(t => new PrescriptionToothOption(
            t.Code, t.Universal, t.Palmer,
            t.Dentition == ToothDentition.Permanent ? "permanent" : "deciduous",
            t.Arch == ToothArch.Maxilla ? "maxilla" : "mandible",
            t.Kind switch { ToothKind.Incisor => "incisor", ToothKind.Canine => "canine", ToothKind.Premolar => "premolar", _ => "molar" },
            t.Quadrant, t.Position)).ToList();
        var categories = new HashSet<string>(items.Select(i => i.Category), StringComparer.OrdinalIgnoreCase)
        {
            "General", "Crown", "Bridge", "Veneer", "Implant", "Denture", "Orthodontic", "Other"
        };
        var fieldTypes = PrescriptionFieldTypes.All.Select(type => new PrescriptionFieldTypeDescriptor(
            type,
            type switch
            {
                PrescriptionFieldTypes.ToothSelector or PrescriptionFieldTypes.MaterialSelector
                    or PrescriptionFieldTypes.ShadeSelector or PrescriptionFieldTypes.CatalogItem => "dental",
                PrescriptionFieldTypes.Attachment => "file",
                PrescriptionFieldTypes.Select or PrescriptionFieldTypes.Radio
                    or PrescriptionFieldTypes.MultiSelect or PrescriptionFieldTypes.CheckboxGroup => "choice",
                _ => "basic"
            },
            type is PrescriptionFieldTypes.MultiSelect or PrescriptionFieldTypes.CheckboxGroup
                or PrescriptionFieldTypes.ToothSelector or PrescriptionFieldTypes.Attachment,
            type is PrescriptionFieldTypes.Select or PrescriptionFieldTypes.Radio
                or PrescriptionFieldTypes.MultiSelect or PrescriptionFieldTypes.CheckboxGroup,
            PrescriptionBindings.All.Where(b => PrescriptionBindings.TypeCompatible(b, type)).ToList())).ToList();
        var bindings = PrescriptionBindings.All.Select(b => new PrescriptionBindingDescriptor(
            b, PrescriptionFieldTypes.All.Where(t => PrescriptionBindings.TypeCompatible(b, t)).ToList(),
            PrescriptionBindings.RequiredForPublish.Contains(b))).ToList();
        return new PrescriptionLookupCatalog(
            fieldTypes, bindings, categories.OrderBy(c => c, StringComparer.OrdinalIgnoreCase).ToList(),
            items, materials, shadeSystems, shadeValues, teeth,
            includeOptionRows
                ? options.Select(o => new PrescriptionLookupOptionView(
                    o.OptionId, o.Kind, o.Code, o.Name, o.ParentCode, o.SortOrder, o.IsActive)).ToList()
                : []);
    }

    public async Task<PrescriptionLookupSnapshot> BuildSnapshotAsync(Guid orgId, CancellationToken ct = default)
    {
        await EnsureShadeDefaultsAsync(orgId, ct);
        var itemsPage = await catalog.SearchAsync(orgId, null, null, includeInactive: false, 1, 500, ct);
        var matsPage = await inventory.SearchAsync(orgId, null, null, isActive: true, 1, 500, ct, "name");
        var options = await store.ListLookupOptionsAsync(orgId, null, activeOnly: true, ct);
        var systems = options.Where(o => o.Kind == PrescriptionLookupKinds.ShadeSystem)
            .Select(o => new PrescriptionShadeSystemOption(o.Code, o.Name, o.SortOrder, o.IsActive))
            .GroupBy(s => s.Code, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var values = options.Where(o => o.Kind == PrescriptionLookupKinds.ShadeValue)
            .Select(o => new PrescriptionShadeOption(o.Code, o.Name, o.ParentCode ?? string.Empty,
                systems.TryGetValue(o.ParentCode ?? string.Empty, out var s) ? s.Name : o.ParentCode ?? string.Empty,
                o.SortOrder, o.IsActive))
            .GroupBy(v => v.Code, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var teeth = ToothNumbering.All.ToDictionary(t => t.Code, t => new PrescriptionToothOption(
            t.Code, t.Universal, t.Palmer,
            t.Dentition == ToothDentition.Permanent ? "permanent" : "deciduous",
            t.Arch == ToothArch.Maxilla ? "maxilla" : "mandible",
            t.Kind switch { ToothKind.Incisor => "incisor", ToothKind.Canine => "canine", ToothKind.Premolar => "premolar", _ => "molar" },
            t.Quadrant, t.Position), StringComparer.OrdinalIgnoreCase);
        return new PrescriptionLookupSnapshot(
            itemsPage.Items.Select(i => new PrescriptionCatalogItemOption(i.ItemId, i.Code, i.Name, i.Category, i.Unit, i.IsActive))
                .GroupBy(i => i.ItemId).ToDictionary(g => g.Key, g => g.First()),
            matsPage.Items.Select(i => new PrescriptionMaterialOption(i.ItemId, i.Sku, i.Name, i.Manufacturer, i.Category, i.Unit, i.IsActive))
                .GroupBy(i => i.ItemId).ToDictionary(g => g.Key, g => g.First()),
            systems, values, teeth);
    }

    public async Task<Result<PrescriptionLookupCatalog>> GetStaffLookupsAsync(
        MembershipContext ctx, Guid orgId, CancellationToken ct = default)
    {
        if (ctx.OrgId != orgId) return Result<PrescriptionLookupCatalog>.Fail(Errors.Forbidden());
        if (!ctx.Has("catalog.manage")) return Result<PrescriptionLookupCatalog>.Fail(Errors.Forbidden());
        return Result<PrescriptionLookupCatalog>.Ok(await BuildLookupCatalogAsync(orgId, true, ct));
    }

    public async Task<PrescriptionLookupCatalog> GetPortalLookupsAsync(Guid orgId, CancellationToken ct = default) =>
        await BuildLookupCatalogAsync(orgId, false, ct);

    public async Task<Result<PrescriptionLookupOptionView>> AddOptionAsync(
        MembershipContext ctx, Guid orgId, PrescriptionLookupOptionInput input, CancellationToken ct = default)
    {
        if (ctx.OrgId != orgId || !ctx.Has("catalog.manage"))
            return Result<PrescriptionLookupOptionView>.Fail(Errors.Forbidden());
        var org = await orgs.GetAsync(orgId, ct);
        if (org is null || org.Status != OrgStatus.Active)
            return Result<PrescriptionLookupOptionView>.Fail(Errors.Forbidden("This organization is not active."));
        await EnsureShadeDefaultsAsync(orgId, ct);
        var err = await ValidateOptionInputAsync(orgId, input, null, ct);
        if (err is not null) return Result<PrescriptionLookupOptionView>.Fail(err);
        var code = input.Code.Trim();
        if (await store.FindLookupOptionAsync(orgId, input.Kind, code, ct) is not null)
            return Result<PrescriptionLookupOptionView>.Fail(Errors.Conflict("A lookup option with this code already exists."));
        var row = new PrescriptionLookupOption
        {
            OptionId = Guid.NewGuid(), OrgId = orgId, Kind = input.Kind.Trim(), Code = code,
            Name = input.Name.Trim(), ParentCode = input.ParentCode?.Trim(), SortOrder = input.SortOrder,
            IsActive = input.IsActive, CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
        };
        await store.AddLookupOptionAsync(row, ct);
        await audit.WriteAsync(orgId, "membership", ctx.MembershipId.ToString(),
            "prescription.lookup-created", "prescription-lookup", row.OptionId.ToString(),
            "success", detail: $"{row.Kind}:{row.Code}", ct: ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (UniqueIndexConflictException) { return Result<PrescriptionLookupOptionView>.Fail(Errors.Conflict("Lookup option already exists.")); }
        return Result<PrescriptionLookupOptionView>.Ok(ToView(row));
    }

    public async Task<Result<PrescriptionLookupOptionView>> UpdateOptionAsync(
        MembershipContext ctx, Guid orgId, Guid optionId, PrescriptionLookupOptionInput input,
        CancellationToken ct = default)
    {
        if (ctx.OrgId != orgId || !ctx.Has("catalog.manage"))
            return Result<PrescriptionLookupOptionView>.Fail(Errors.Forbidden());
        var org = await orgs.GetAsync(orgId, ct);
        if (org is null || org.Status != OrgStatus.Active)
            return Result<PrescriptionLookupOptionView>.Fail(Errors.Forbidden("This organization is not active."));
        var row = await store.GetLookupOptionAsync(orgId, optionId, ct);
        if (row is null) return Result<PrescriptionLookupOptionView>.Fail(Errors.NotFound("prescription-lookup", optionId.ToString()));
        var check = new PrescriptionLookupOptionInput
        {
            Kind = row.Kind, Code = row.Code, Name = input.Name, ParentCode = input.ParentCode,
            SortOrder = input.SortOrder, IsActive = input.IsActive
        };
        var err = await ValidateOptionInputAsync(orgId, check, optionId, ct);
        if (err is not null) return Result<PrescriptionLookupOptionView>.Fail(err);
        row.Name = input.Name.Trim();
        row.ParentCode = input.ParentCode?.Trim();
        row.SortOrder = input.SortOrder;
        row.IsActive = input.IsActive;
        await audit.WriteAsync(orgId, "membership", ctx.MembershipId.ToString(),
            "prescription.lookup-updated", "prescription-lookup", row.OptionId.ToString(),
            "success", detail: $"{row.Kind}:{row.Code}:{(row.IsActive ? "active" : "inactive")}", ct: ct);
        await uow.SaveChangesAsync(ct);
        return Result<PrescriptionLookupOptionView>.Ok(ToView(row));
    }

    private async Task<Error?> ValidateOptionInputAsync(
        Guid orgId, PrescriptionLookupOptionInput input, Guid? existingId, CancellationToken ct)
    {
        var kind = (input.Kind ?? string.Empty).Trim();
        if (!PrescriptionLookupKinds.All.Contains(kind, StringComparer.Ordinal))
            return Errors.Validation("Lookup kind must be ShadeSystem or ShadeValue.");
        var code = (input.Code ?? string.Empty).Trim();
        if (!OptionCodeRegex().IsMatch(code))
            return Errors.Validation("Lookup code must match ^[A-Za-z0-9][A-Za-z0-9_.-]{0,63}$.");
        var name = (input.Name ?? string.Empty).Trim();
        if (name.Length is < 1 or > 120)
            return Errors.Validation("Lookup name is required (1-120 characters).");
        if (input.SortOrder is < -10000 or > 10000)
            return Errors.Validation("Sort order is out of range.");
        if (kind == PrescriptionLookupKinds.ShadeValue)
        {
            var parent = input.ParentCode?.Trim();
            if (string.IsNullOrWhiteSpace(parent) || !OptionCodeRegex().IsMatch(parent))
                return Errors.Validation("Shade values require a valid parent shade system code.");
            var sys = await store.FindLookupOptionAsync(orgId, PrescriptionLookupKinds.ShadeSystem, parent, ct);
            if (sys is null || (existingId.HasValue && sys.OptionId == existingId)) sys = await store.FindLookupOptionAsync(orgId, PrescriptionLookupKinds.ShadeSystem, parent, ct);
            if (sys is null) return Errors.NotFound("shade-system", parent);
        }
        else if (!string.IsNullOrWhiteSpace(input.ParentCode))
            return Errors.Validation("Shade systems cannot have a parent code.");
        return null;
    }

    private static PrescriptionLookupOptionView ToView(PrescriptionLookupOption o) =>
        new(o.OptionId, o.Kind, o.Code, o.Name, o.ParentCode, o.SortOrder, o.IsActive);
}
