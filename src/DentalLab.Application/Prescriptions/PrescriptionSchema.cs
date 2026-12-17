// Module 03: declarative prescription template schema + shared validation
// contracts. The schema is data only; conditions are a small closed AST with
// no code evaluation.

using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using DentalLab.Application.Cases;

namespace DentalLab.Application.Prescriptions;

public static class PrescriptionJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = false
    };

    public static readonly JsonSerializerOptions Indented = new(Options) { WriteIndented = true };

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static T? Deserialize<T>(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return default;
        return JsonSerializer.Deserialize<T>(json, Options);
    }

    public static bool TryDeserialize<T>(string? json, out T? value, out string? error)
    {
        value = default;
        error = null;
        if (string.IsNullOrWhiteSpace(json)) { error = "JSON is empty."; return false; }
        try
        {
            value = JsonSerializer.Deserialize<T>(json, Options);
            if (value is null) { error = "JSON is null."; return false; }
            return true;
        }
        catch (JsonException ex)
        {
            error = ex.Message.Length > 300 ? ex.Message[..300] : ex.Message;
            return false;
        }
    }

    public static string Sha256Hex(string text)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(text));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public static string NormalizeJson(JsonElement element) =>
        element.ValueKind == JsonValueKind.Undefined ? "null" : JsonSerializer.Serialize(element, Options);
}

public static class PrescriptionFieldTypes
{
    public const string Text = "text";
    public const string Textarea = "textarea";
    public const string Integer = "integer";
    public const string Decimal = "decimal";
    public const string Number = "number";
    public const string Date = "date";
    public const string DateTime = "datetime";
    public const string Boolean = "boolean";
    public const string Select = "select";
    public const string MultiSelect = "multiselect";
    public const string Radio = "radio";
    public const string CheckboxGroup = "checkboxGroup";
    public const string Email = "email";
    public const string Phone = "phone";
    public const string ToothSelector = "toothSelector";
    public const string MaterialSelector = "materialSelector";
    public const string ShadeSelector = "shadeSelector";
    public const string CatalogItem = "catalogItem";
    public const string Attachment = "attachment";

    public static readonly string[] All =
    [
        Text, Textarea, Integer, Decimal, Number, Date, DateTime, Boolean,
        Select, MultiSelect, Radio, CheckboxGroup, Email, Phone,
        ToothSelector, MaterialSelector, ShadeSelector, CatalogItem, Attachment
    ];

    public static bool IsKnown(string? type) => type is not null && All.Contains(type, StringComparer.Ordinal);
    public static bool IsSingleChoice(string? type) => type is Select or Radio;
    public static bool IsMultiChoice(string? type) => type is MultiSelect or CheckboxGroup;
    public static bool IsNumeric(string? type) => type is Integer or Decimal or Number;
    public static bool IsDateLike(string? type) => type is Date or DateTime;
    public static bool IsStringScalar(string? type) => type is Text or Textarea or Email or Phone or Select or Radio or CatalogItem or MaterialSelector or ShadeSelector;
    public static bool IsArrayType(string? type) => type is MultiSelect or CheckboxGroup or ToothSelector or Attachment;
}

public static class PrescriptionBindings
{
    public const string PatientRef = "patientRef";
    public const string CatalogItem = "catalogItem";
    public const string Tooth = "tooth";
    public const string Shade = "shade";
    public const string ShadeSystem = "shadeSystem";
    public const string Material = "material";
    public const string Quantity = "quantity";
    public const string Priority = "priority";
    public const string DueDate = "dueDate";
    public const string Notes = "notes";
    public const string ImplantSystem = "implantSystem";
    public const string ImplantComponentRef = "implantComponentRef";

    public static readonly string[] All =
    [
        PatientRef, CatalogItem, Tooth, Shade, ShadeSystem, Material, Quantity,
        Priority, DueDate, Notes, ImplantSystem, ImplantComponentRef
    ];

    public static readonly string[] RequiredForPublish = [PatientRef, CatalogItem, Tooth, Shade];

    public static bool IsKnown(string? binding) => binding is not null && All.Contains(binding, StringComparer.Ordinal);

    public static bool TypeCompatible(string binding, string type) => binding switch
    {
        PatientRef => type is PrescriptionFieldTypes.Text or PrescriptionFieldTypes.Textarea,
        CatalogItem => type == PrescriptionFieldTypes.CatalogItem,
        Tooth => type == PrescriptionFieldTypes.ToothSelector,
        Shade => type == PrescriptionFieldTypes.ShadeSelector,
        ShadeSystem => type == PrescriptionFieldTypes.Select,
        Material => type == PrescriptionFieldTypes.MaterialSelector,
        Quantity => type == PrescriptionFieldTypes.Integer,
        Priority => type is PrescriptionFieldTypes.Select or PrescriptionFieldTypes.Radio,
        DueDate => type == PrescriptionFieldTypes.Date,
        Notes => type is PrescriptionFieldTypes.Text or PrescriptionFieldTypes.Textarea,
        ImplantSystem or ImplantComponentRef => type is PrescriptionFieldTypes.Text or PrescriptionFieldTypes.Textarea,
        _ => false
    };
}

public static class PrescriptionOperators
{
    public const string EqualsOp = "equals";
    public const string NotEquals = "notEquals";
    public const string In = "in";
    public const string NotIn = "notIn";
    public const string Exists = "exists";
    public const string NotExists = "notExists";
    public const string GreaterThan = "greaterThan";
    public const string LessThan = "lessThan";

    public static readonly string[] All =
    [
        EqualsOp, NotEquals, In, NotIn, Exists, NotExists, GreaterThan, LessThan
    ];

    public static bool IsKnown(string? op) => op is not null && All.Contains(op, StringComparer.Ordinal);
}

public static class PrescriptionAttachmentFormats
{
    public static readonly string[] Default =
    [
        "application/pdf", "image/png", "image/jpeg", "model/stl", "model/obj", "model/ply"
    ];

    public static readonly IReadOnlyDictionary<string, string> ExtensionToContentType =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["pdf"] = "application/pdf",
            ["png"] = "image/png",
            ["jpg"] = "image/jpeg",
            ["jpeg"] = "image/jpeg",
            ["stl"] = "model/stl",
            ["obj"] = "model/obj",
            ["ply"] = "model/ply",
            ["zip"] = "application/zip",
            ["txt"] = "text/plain",
            ["glb"] = "model/gltf-binary",
            ["3mf"] = "model/3mf"
        };

    public static readonly IReadOnlyDictionary<string, string> ContentTypeToExtension =
        ExtensionToContentType.Reverse().GroupBy(p => p.Value).ToDictionary(g => g.Key, g => g.First().Key);

    public static bool IsSupportedContentType(string? contentType) =>
        contentType is not null && ExtensionToContentType.Values.Contains(contentType, StringComparer.OrdinalIgnoreCase);
}

public sealed class PrescriptionTemplateSchema
{
    public int SchemaVersion { get; set; } = 1;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public Dictionary<string, string> NameTranslations { get; set; } = new();
    public Dictionary<string, string> DescriptionTranslations { get; set; } = new();
    public string DefaultLanguage { get; set; } = "fa";
    public List<string> SupportedLanguages { get; set; } = [];
    public string ProductCategory { get; set; } = "General";
    public List<PrescriptionSectionSchema> Sections { get; set; } = [];
    public List<PrescriptionFieldRuleSchema> Rules { get; set; } = [];
}

public sealed class PrescriptionSectionSchema
{
    public string Key { get; set; } = string.Empty;
    public Dictionary<string, string> Labels { get; set; } = new();
    public Dictionary<string, string> HelpTexts { get; set; } = new();
    public int Order { get; set; }
    public List<PrescriptionFieldSchema> Fields { get; set; } = [];
}

public sealed class PrescriptionFieldSchema
{
    public string Key { get; set; } = string.Empty;
    public string Type { get; set; } = PrescriptionFieldTypes.Text;
    public Dictionary<string, string> Labels { get; set; } = new();
    public Dictionary<string, string> HelpTexts { get; set; } = new();
    public Dictionary<string, string> Placeholders { get; set; } = new();
    public bool Required { get; set; }
    public int Order { get; set; }
    public bool Multiple { get; set; } = true;
    public string? DefaultValue { get; set; }
    public string? Binding { get; set; }
    public string? OptionsSource { get; set; }
    public string? OptionsFilter { get; set; }
    public string? ShadeSystemFieldKey { get; set; }
    public List<PrescriptionOptionSchema> Options { get; set; } = [];
    public PrescriptionFieldValidationSchema? Validation { get; set; }
    public PrescriptionCondition? Visibility { get; set; }
    public PrescriptionCondition? RequiredWhen { get; set; }
    public PrescriptionAttachmentConfigSchema? Attachment { get; set; }
}

public sealed class PrescriptionOptionSchema
{
    public string Value { get; set; } = string.Empty;
    public Dictionary<string, string> Labels { get; set; } = new();
    public bool IsActive { get; set; } = true;
}

public sealed class PrescriptionFieldValidationSchema
{
    public int? MinLength { get; set; }
    public int? MaxLength { get; set; }
    public decimal? Min { get; set; }
    public decimal? Max { get; set; }
    public int? DecimalPlaces { get; set; }
    public int? MinItems { get; set; }
    public int? MaxItems { get; set; }
    public string? MinDate { get; set; }
    public string? MaxDate { get; set; }
}

public sealed class PrescriptionAttachmentConfigSchema
{
    public string? Category { get; set; }
    public List<string> AllowedContentTypes { get; set; } = [.. PrescriptionAttachmentFormats.Default];
    public int MaxFiles { get; set; } = 3;
    public long MaxFileSizeBytes { get; set; } = 20 * 1024 * 1024;
}

public sealed class PrescriptionCondition
{
    public string? Field { get; set; }
    public string? Operator { get; set; }
    public string? Value { get; set; }
    public List<string>? Values { get; set; }
    public string? Combinator { get; set; }
    public List<PrescriptionCondition>? Children { get; set; }

    public bool IsGroup => !string.IsNullOrWhiteSpace(Combinator);
}

public sealed class PrescriptionFieldRuleSchema
{
    public string Key { get; set; } = string.Empty;
    public PrescriptionCondition? When { get; set; }
    public List<string> RequiredFields { get; set; } = [];
    public List<string> ForbiddenFields { get; set; } = [];
    public Dictionary<string, string> Message { get; set; } = new();
}

public sealed record PrescriptionValidationIssue(
    string Path, string Code, string Message, string? FieldKey = null);

public sealed record PrescriptionValidationReport(
    IReadOnlyList<PrescriptionValidationIssue> Errors,
    IReadOnlyList<PrescriptionValidationIssue> Warnings)
{
    public bool IsValid => Errors.Count == 0;
    public static PrescriptionValidationReport Ok() => new([], []);
}

public sealed record PrescriptionOptionLookup(
    string Value, Dictionary<string, string> Labels, string? Group = null, bool IsActive = true);

public sealed record PrescriptionCatalogItemOption(
    Guid ItemId, string Code, string Name, string Category, string Unit, bool IsActive);

public sealed record PrescriptionMaterialOption(
    Guid ItemId, string Sku, string Name, string? Manufacturer, string Category, string Unit, bool IsActive);

public sealed record PrescriptionShadeOption(
    string Code, string Name, string SystemCode, string SystemName, int SortOrder, bool IsActive);

public sealed record PrescriptionShadeSystemOption(
    string Code, string Name, int SortOrder, bool IsActive);

public sealed record PrescriptionToothOption(
    string Code, string Universal, string Palmer, string Dentition, string Arch, string Kind, int Quadrant, int Position);

public sealed record PrescriptionLookupSnapshot(
    IReadOnlyDictionary<Guid, PrescriptionCatalogItemOption> CatalogItems,
    IReadOnlyDictionary<Guid, PrescriptionMaterialOption> Materials,
    IReadOnlyDictionary<string, PrescriptionShadeSystemOption> ShadeSystems,
    IReadOnlyDictionary<string, PrescriptionShadeOption> ShadeValues,
    IReadOnlyDictionary<string, PrescriptionToothOption> Teeth)
{
    public static PrescriptionLookupSnapshot Empty { get; } = new(
        new Dictionary<Guid, PrescriptionCatalogItemOption>(),
        new Dictionary<Guid, PrescriptionMaterialOption>(),
        new Dictionary<string, PrescriptionShadeSystemOption>(StringComparer.OrdinalIgnoreCase),
        new Dictionary<string, PrescriptionShadeOption>(StringComparer.OrdinalIgnoreCase),
        new Dictionary<string, PrescriptionToothOption>(StringComparer.OrdinalIgnoreCase));
}

public sealed record PrescriptionAttachmentMeta(
    Guid AssetId, string FileName, string ContentType, long SizeBytes, int Version);

public sealed record PrescriptionNormalizedAttachment(
    string FieldKey, Guid AssetId, string FileName, string ContentType, long SizeBytes, int Version);

public sealed class PrescriptionValuesValidationResult
{
    public bool IsValid => Errors.Count == 0;
    public List<PrescriptionValidationIssue> Errors { get; } = [];
    public List<PrescriptionValidationIssue> Warnings { get; } = [];
    public Dictionary<string, object?> NormalizedValues { get; } = new();
    public Dictionary<string, string> DisplayValues { get; } = new();
    public List<PrescriptionNormalizedAttachment> Attachments { get; } = [];
    public string? PatientRef { get; set; }
    public string Priority { get; set; } = "Normal";
    public DateOnly? DueDate { get; set; }
    public string? Notes { get; set; }
    public Guid CatalogItemId { get; set; }
    public string CatalogItemName { get; set; } = string.Empty;
    public string CatalogItemCode { get; set; } = string.Empty;
    public IReadOnlyList<string> Teeth { get; set; } = [];
    public string Shade { get; set; } = string.Empty;
    public string? ShadeSystem { get; set; }
    public string? MaterialName { get; set; }
    public int Quantity { get; set; } = 1;
    public string? ImplantSystem { get; set; }
    public string? ImplantComponentRef { get; set; }
    public int HiddenFieldCount { get; set; }
    public List<CaseLineInput> CaseLines { get; } = [];
}
