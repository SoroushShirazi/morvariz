// Module 03: safe template schema validator + publication rules. Pure and
// deterministic; no I/O. Rejects duplicate/invalid keys, malformed conditions,
// cycles, unknown references, unsupported types, and invalid attachment config.

using System.Globalization;
using System.Text.RegularExpressions;
using DentalLab.Domain.Prescriptions;

namespace DentalLab.Application.Prescriptions;

public static partial class PrescriptionSchemaValidator
{
    [GeneratedRegex("^[a-z][a-zA-Z0-9_]{0,63}$")]
    private static partial Regex KeyRegex();

    private delegate void IssueSink(string path, string code, string message, string? fieldKey = null);

    private static readonly HashSet<string> AllowedLanguages = new(PrescriptionLimits.Languages, StringComparer.Ordinal);

    public static PrescriptionValidationReport Validate(
        PrescriptionTemplateSchema? schema, bool strictForPublish, PrescriptionLookupSnapshot? lookups = null)
    {
        var errors = new List<PrescriptionValidationIssue>();
        var warnings = new List<PrescriptionValidationIssue>();
        void Err(string path, string code, string message, string? fieldKey = null) =>
            errors.Add(new(path, code, message, fieldKey));
        void Warn(string path, string code, string message, string? fieldKey = null) =>
            warnings.Add(new(path, code, message, fieldKey));

        if (schema is null)
        {
            Err("schema", "schema_required", "A template schema is required.");
            return new PrescriptionValidationReport(errors, warnings);
        }
        if (schema.SchemaVersion != 1)
            Err("schemaVersion", "schema_version", "Unsupported schema version (expected 1).");

        // Languages
        var supported = (schema.SupportedLanguages ?? []).Select(l => (l ?? string.Empty).Trim()).ToList();
        if (supported.Count == 0)
        {
            supported.Add(string.IsNullOrWhiteSpace(schema.DefaultLanguage) ? "fa" : schema.DefaultLanguage.Trim());
            if (strictForPublish)
                Err("supportedLanguages", "languages_required", "At least one supported language is required.");
        }
        if (supported.Any(l => !AllowedLanguages.Contains(l)))
            Err("supportedLanguages", "language_unknown", "Supported languages must be among fa, en, ar, de, ru.");
        if (supported.Distinct(StringComparer.Ordinal).Count() != supported.Count)
            Err("supportedLanguages", "language_duplicate", "Supported languages must not contain duplicates.");
        var defaultLang = (schema.DefaultLanguage ?? string.Empty).Trim();
        if (!AllowedLanguages.Contains(defaultLang) || !supported.Contains(defaultLang))
            Err("defaultLanguage", "default_language_invalid", "Default language must be one of the supported languages.");

        if (schema.ProductCategory is null || schema.ProductCategory.Trim().Length is 0 or > 64)
            Err("productCategory", "category_required", "Product category is required (1-64 characters).");
        CheckTranslations(schema.NameTranslations, "nameTranslations", schema.Name, defaultLang, supported,
            PrescriptionLimits.MaxTitle, strictForPublish, Err, "name");
        CheckTranslations(schema.DescriptionTranslations, "descriptionTranslations", schema.Description, defaultLang, supported,
            PrescriptionLimits.MaxDescription, strictForPublish, Err, "description");

        var sections = schema.Sections ?? [];
        if (sections.Count == 0 && strictForPublish)
            Err("sections", "sections_required", "At least one section is required before publication.");
        if (sections.Count > PrescriptionLimits.MaxSections)
            Err("sections", "sections_limit", $"At most {PrescriptionLimits.MaxSections} sections are allowed.");

        var sectionKeys = new HashSet<string>(StringComparer.Ordinal);
        var fieldKeys = new HashSet<string>(StringComparer.Ordinal);
        var allFields = new List<(PrescriptionSectionSchema Section, PrescriptionFieldSchema Field)>();
        var bindings = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var si = 0; si < sections.Count; si++)
        {
            var section = sections[si];
            var sp = $"sections[{si}]";
            if (section is null) { Err(sp, "section_required", "Section cannot be null."); continue; }
            ValidateKey(section.Key, sp + ".key", Err, "section");
            if (!sectionKeys.Add(section.Key)) Err(sp + ".key", "section_key_duplicate", $"Duplicate section key '{section.Key}'.", section.Key);
            CheckTranslations(section.Labels, sp + ".labels", null, defaultLang, supported,
                PrescriptionLimits.MaxLabel, strictForPublish, Err, "section label");
            CheckOptionalTranslations(section.HelpTexts, sp + ".helpTexts", defaultLang, supported,
                PrescriptionLimits.MaxHelp, strictForPublish, Err);
            var fields = section.Fields ?? [];
            if (fields.Count > PrescriptionLimits.MaxFieldsPerSection)
                Err(sp + ".fields", "fields_limit", $"A section holds at most {PrescriptionLimits.MaxFieldsPerSection} fields.");
            for (var fi = 0; fi < fields.Count; fi++)
            {
                var field = fields[fi];
                var fp = $"{sp}.fields[{fi}]";
                if (field is null) { Err(fp, "field_required", "Field cannot be null."); continue; }
                ValidateField(schema, field, fp, fieldKeys, allFields, bindings, defaultLang, supported,
                    strictForPublish, lookups, Err, Warn);
            }
        }
        if (allFields.Count > PrescriptionLimits.MaxFieldsPerTemplate)
            Err("sections", "fields_template_limit", $"A template holds at most {PrescriptionLimits.MaxFieldsPerTemplate} fields.");

        // Field keys/references are known only after the scan; validate references now.
        var fieldByKey = allFields.GroupBy(x => x.Field.Key, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First().Field, StringComparer.Ordinal);
        foreach (var (section, field) in allFields)
        {
            var fp = $"fields.{field.Key}";
            var nodeCount = 0;
            if (field.Visibility is not null)
                ValidateCondition(field.Visibility, fp + ".visibility", field.Key, fieldByKey, 1, ref nodeCount, Err);
            if (field.RequiredWhen is not null)
                ValidateCondition(field.RequiredWhen, fp + ".requiredWhen", field.Key, fieldByKey, 1, ref nodeCount, Err);
            if (field.Type == PrescriptionFieldTypes.ShadeSelector && !string.IsNullOrWhiteSpace(field.ShadeSystemFieldKey))
            {
                if (field.ShadeSystemFieldKey == field.Key)
                    Err(fp + ".shadeSystemFieldKey", "condition_self_reference", "A shade field cannot depend on itself.", field.Key);
                else if (!fieldByKey.TryGetValue(field.ShadeSystemFieldKey, out var sysField))
                    Err(fp + ".shadeSystemFieldKey", "reference_unknown", $"Unknown shade system field '{field.ShadeSystemFieldKey}'.", field.Key);
                else if (sysField.Type != PrescriptionFieldTypes.Select
                         || !string.Equals(sysField.OptionsSource, "shadeSystems", StringComparison.Ordinal))
                    Err(fp + ".shadeSystemFieldKey", "reference_type", "Shade system field must be a select with optionsSource 'shadeSystems'.", field.Key);
            }
        }

        // Cycles across visibility/requiredWhen dependencies
        var visit = new Dictionary<string, int>(StringComparer.Ordinal);
        var cycleReported = new HashSet<string>(StringComparer.Ordinal);
        bool HasCycle(string key)
        {
            if (visit.TryGetValue(key, out var st))
            {
                if (st == 1) { cycleReported.Add(key); return true; }
                return false;
            }
            if (!fieldByKey.TryGetValue(key, out var f)) return false;
            visit[key] = 1;
            foreach (var dep in PrescriptionConditionEvaluator.Dependencies(f.Visibility)
                         .Concat(PrescriptionConditionEvaluator.Dependencies(f.RequiredWhen)).Distinct())
            {
                if (dep == key || HasCycle(dep)) { cycleReported.Add(key); visit[key] = 2; return true; }
            }
            visit[key] = 2;
            return false;
        }
        foreach (var key in fieldByKey.Keys) HasCycle(key);
        foreach (var key in cycleReported)
            Err($"fields.{key}.conditions", "condition_cycle", "Conditional dependencies contain a cycle.", key);

        // Cross-field rules
        var rules = schema.Rules ?? [];
        if (rules.Count > PrescriptionLimits.MaxRules)
            Err("rules", "rules_limit", $"At most {PrescriptionLimits.MaxRules} rules are allowed.");
        var ruleKeys = new HashSet<string>(StringComparer.Ordinal);
        for (var ri = 0; ri < rules.Count; ri++)
        {
            var rule = rules[ri];
            var rp = $"rules[{ri}]";
            if (rule is null) { Err(rp, "rule_required", "Rule cannot be null."); continue; }
            ValidateKey(rule.Key, rp + ".key", Err, "rule");
            if (!ruleKeys.Add(rule.Key)) Err(rp + ".key", "rule_key_duplicate", $"Duplicate rule key '{rule.Key}'.");
            if (rule.When is not null)
            {
                var n = 0;
                ValidateCondition(rule.When, rp + ".when", null, fieldByKey, 1, ref n, Err);
            }
            var required = (rule.RequiredFields ?? []).Distinct(StringComparer.Ordinal).ToList();
            var forbidden = (rule.ForbiddenFields ?? []).Distinct(StringComparer.Ordinal).ToList();
            if (required.Count == 0 && forbidden.Count == 0 && strictForPublish)
                Err(rp, "rule_empty", "A rule must require or forbid at least one field.");
            foreach (var k in required)
                if (!fieldByKey.ContainsKey(k)) Err(rp + ".requiredFields", "reference_unknown", $"Unknown field '{k}'.", k);
            foreach (var k in forbidden)
                if (!fieldByKey.ContainsKey(k)) Err(rp + ".forbiddenFields", "reference_unknown", $"Unknown field '{k}'.", k);
            if (required.Any(forbidden.Contains))
                Err(rp, "rule_contradiction", "A field cannot be both required and forbidden by the same rule.");
            if (rule.Message is { Count: > 0 })
                CheckTranslations(rule.Message, rp + ".message", null, defaultLang, supported,
                    PrescriptionLimits.MaxHelp, strictForPublish, Err, "rule message", requireDefault: false);
        }

        // Publication requirements
        if (strictForPublish)
        {
            if (allFields.Count == 0)
                Err("sections", "fields_required", "At least one field is required before publication.");
            foreach (var binding in PrescriptionBindings.RequiredForPublish)
            {
                if (!bindings.TryGetValue(binding, out var fieldKey))
                    Err("bindings", "binding_required", $"A field bound to '{binding}' is required for publication.", binding);
                else if (fieldByKey.TryGetValue(fieldKey, out var bf) && !bf.Required)
                    Err($"fields.{fieldKey}.required", "binding_must_be_required",
                        $"Field bound to '{binding}' must be required.", fieldKey);
            }
        }

        return new PrescriptionValidationReport(errors, warnings);
    }

    private static void ValidateField(
        PrescriptionTemplateSchema schema, PrescriptionFieldSchema field, string fp,
        HashSet<string> fieldKeys, List<(PrescriptionSectionSchema, PrescriptionFieldSchema)> allFields,
        Dictionary<string, string> bindings, string defaultLang, List<string> supported,
        bool strict, PrescriptionLookupSnapshot? lookups,
        IssueSink err, IssueSink warn)
    {
        ValidateKey(field.Key, fp + ".key", err, "field");
        if (!fieldKeys.Add(field.Key)) err(fp + ".key", "field_key_duplicate", $"Duplicate field key '{field.Key}'.", field.Key);
        if (!PrescriptionFieldTypes.IsKnown(field.Type))
            err(fp + ".type", "field_type_unsupported", $"Unsupported field type '{field.Type}'.");
        CheckTranslations(field.Labels, fp + ".labels", null, defaultLang, supported,
            PrescriptionLimits.MaxLabel, strict, err, "field label");
        CheckOptionalTranslations(field.HelpTexts, fp + ".helpTexts", defaultLang, supported,
            PrescriptionLimits.MaxHelp, strict, err);
        CheckOptionalTranslations(field.Placeholders, fp + ".placeholders", defaultLang, supported,
            120, strict, err);

        var type = field.Type;
        // Binding
        if (!string.IsNullOrWhiteSpace(field.Binding))
        {
            var binding = field.Binding.Trim();
            if (!PrescriptionBindings.IsKnown(binding))
                err(fp + ".binding", "binding_invalid", $"Unknown binding '{binding}'.", field.Key);
            else
            {
                if (!PrescriptionBindings.TypeCompatible(binding, type))
                    err(fp + ".binding", "binding_type_mismatch", $"Binding '{binding}' is not compatible with field type '{type}'.", field.Key);
                if (bindings.TryGetValue(binding, out var other))
                    err(fp + ".binding", "binding_duplicate", $"Binding '{binding}' is already used by field '{other}'.", field.Key);
                else bindings[binding] = field.Key;
                if (binding == PrescriptionBindings.Priority)
                {
                    if (field.OptionsSource != "static"
                        || !field.Options.Any(o => o.IsActive && o.Value == "Normal")
                        || !field.Options.Any(o => o.IsActive && o.Value == "Rush"))
                        err(fp + ".options", "binding_priority_options", "Priority binding requires static options Normal and Rush.", field.Key);
                }
                if (binding == PrescriptionBindings.PatientRef && field.Validation?.MaxLength > 100)
                    err(fp + ".validation.maxLength", "binding_length", "Patient reference is limited to 100 characters.", field.Key);
                if (binding == PrescriptionBindings.Quantity)
                {
                    if (field.Validation?.Min is < 1 || field.Validation?.Max is > 32)
                        err(fp + ".validation", "binding_quantity_range", "Quantity must be within 1-32.", field.Key);
                }
            }
        }

        // Options/config by type
        switch (type)
        {
            case PrescriptionFieldTypes.Select:
            case PrescriptionFieldTypes.Radio:
            case PrescriptionFieldTypes.MultiSelect:
            case PrescriptionFieldTypes.CheckboxGroup:
            {
                var source = string.IsNullOrWhiteSpace(field.OptionsSource) ? "static" : field.OptionsSource;
                if (source == "static")
                    ValidateStaticOptions(field.Options, fp + ".options", defaultLang, supported, strict, err);
                else if (source == "shadeSystems")
                    warn(fp + ".optionsSource", "options_source_configurable",
                        "Shade system options come from the organization lookup catalog.", field.Key);
                else
                    err(fp + ".optionsSource", "options_source_invalid", $"Unsupported options source '{source}' for type '{type}'.", field.Key);
                if (type == PrescriptionFieldTypes.MultiSelect || type == PrescriptionFieldTypes.CheckboxGroup)
                {
                    if (field.Binding == PrescriptionBindings.ShadeSystem)
                        err(fp + ".binding", "binding_type_mismatch", "Shade system binding must be a single select.", field.Key);
                }
                if (field.OptionsSource == "shadeSystems" && lookups is not null && lookups.ShadeSystems.Count == 0)
                    warn(fp + ".optionsSource", "lookup_empty", "No shade systems are configured for this organization.", field.Key);
                break;
            }
            case PrescriptionFieldTypes.CatalogItem:
                if (!string.IsNullOrWhiteSpace(field.OptionsSource) && field.OptionsSource != "catalogItems")
                    err(fp + ".optionsSource", "options_source_invalid", "Catalog item fields use the active catalog item lookup.", field.Key);
                if (field.Options is { Count: > 0 })
                    err(fp + ".options", "options_unexpected", "Catalog item fields resolve options from the catalog.", field.Key);
                if (field.OptionsFilter is { Length: > 64 })
                    err(fp + ".optionsFilter", "filter_too_long", "Category filter is limited to 64 characters.", field.Key);
                break;
            case PrescriptionFieldTypes.MaterialSelector:
                if (!string.IsNullOrWhiteSpace(field.OptionsSource) && field.OptionsSource != "materials")
                    err(fp + ".optionsSource", "options_source_invalid", "Material fields use the active inventory material lookup.", field.Key);
                if (field.Options is { Count: > 0 })
                    err(fp + ".options", "options_unexpected", "Material fields resolve options from the inventory catalog.", field.Key);
                if (field.OptionsFilter is { Length: > 64 })
                    err(fp + ".optionsFilter", "filter_too_long", "Category filter is limited to 64 characters.", field.Key);
                break;
            case PrescriptionFieldTypes.ShadeSelector:
                if (!string.IsNullOrWhiteSpace(field.OptionsSource) && field.OptionsSource != "shadeValues")
                    err(fp + ".optionsSource", "options_source_invalid", "Shade fields use the configured shade lookup.", field.Key);
                if (field.Options is { Count: > 0 })
                    err(fp + ".options", "options_unexpected", "Shade fields resolve options from the shade lookup.", field.Key);
                if (!string.IsNullOrWhiteSpace(field.OptionsFilter)
                    && lookups is not null
                    && !lookups.ShadeSystems.Values.Any(s => s.IsActive
                        && string.Equals(s.Code, field.OptionsFilter, StringComparison.OrdinalIgnoreCase)))
                    err(fp + ".optionsFilter", "reference_unknown", $"Unknown shade system '{field.OptionsFilter}'.", field.Key);
                break;
            case PrescriptionFieldTypes.ToothSelector:
                if (field.OptionsSource is not null || field.Options is { Count: > 0 })
                    err(fp + ".options", "options_unexpected", "Tooth selection uses the canonical tooth catalog.", field.Key);
                if (!field.Multiple && (field.Validation?.MaxItems ?? 1) > 1)
                    err(fp + ".validation.maxItems", "validation_conflict", "Single tooth selection cannot allow more than one tooth.", field.Key);
                break;
            case PrescriptionFieldTypes.Attachment:
                ValidateAttachment(field, fp, err);
                break;
            default:
                if (field.Options is { Count: > 0 })
                    err(fp + ".options", "options_unexpected", $"Field type '{type}' does not accept options.", field.Key);
                break;
        }

        if (field.Validation is not null) ValidateFieldValidation(field, type, fp, err);
        if (field.DefaultValue is not null && field.DefaultValue.Length > PrescriptionLimits.MaxStaticText)
            err(fp + ".defaultValue", "default_too_long", "Default value is too long.", field.Key);
        allFields.Add((schema.Sections.First(s => s.Fields.Contains(field)), field));
    }

    private static void ValidateFieldValidation(
        PrescriptionFieldSchema field, string type, string fp,
        IssueSink err)
    {
        var v = field.Validation!;
        var vt = fp + ".validation";
        if (v.MinLength is < 0 || v.MaxLength is < 0 || (v.MinLength.HasValue && v.MaxLength.HasValue && v.MinLength > v.MaxLength))
            err(vt, "validation_range", "Length range is invalid.");
        if (v.Min.HasValue && v.Max.HasValue && v.Min > v.Max)
            err(vt, "validation_range", "Numeric range is invalid.");
        if (v.MinItems is < 0 || v.MaxItems is < 0 || (v.MinItems.HasValue && v.MaxItems.HasValue && v.MinItems > v.MaxItems))
            err(vt, "validation_range", "Item count range is invalid.");
        if (v.DecimalPlaces is < 0 or > 6)
            err(vt, "validation_range", "Decimal places must be 0-6.");
        if (v.MaxLength is > 4000) err(vt + ".maxLength", "validation_limit", "Maximum length is 4000 characters.");
        if (type == PrescriptionFieldTypes.Text && v.MaxLength is > 1000)
            err(vt + ".maxLength", "validation_limit", "Text fields are limited to 1000 characters (use textarea for longer text).");
        if (type == PrescriptionFieldTypes.Textarea && v.MaxLength is > 4000)
            err(vt + ".maxLength", "validation_limit", "Textarea fields are limited to 4000 characters.");
        if (type == PrescriptionFieldTypes.Email && v.MaxLength is > 320)
            err(vt + ".maxLength", "validation_limit", "Email fields are limited to 320 characters.");
        if (type == PrescriptionFieldTypes.Phone && v.MaxLength is > 50)
            err(vt + ".maxLength", "validation_limit", "Phone fields are limited to 50 characters.");
        if (v.MinDate is not null && !DateOnly.TryParseExact(v.MinDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            err(vt + ".minDate", "validation_date", "Min date must be yyyy-MM-dd.");
        if (v.MaxDate is not null && !DateOnly.TryParseExact(v.MaxDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            err(vt + ".maxDate", "validation_date", "Max date must be yyyy-MM-dd.");
        if (v.MinDate is not null && v.MaxDate is not null
            && DateOnly.TryParseExact(v.MinDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var minD)
            && DateOnly.TryParseExact(v.MaxDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var maxD)
            && minD > maxD)
            err(vt, "validation_range", "Date range is invalid.");
        if (type == PrescriptionFieldTypes.ToothSelector)
        {
            if ((v.MaxItems ?? 52) > 52) err(vt + ".maxItems", "validation_limit", "At most 52 teeth can be selected.");
            if (!field.Multiple && v.MaxItems is > 1) err(vt + ".maxItems", "validation_conflict", "Single tooth selection allows one tooth.");
        }
        if (type == PrescriptionFieldTypes.Attachment && (v.MinItems is > 10 || v.MaxItems is > 10))
            err(vt, "validation_limit", "Attachment count limits cannot exceed 10.");
    }

    private static void ValidateAttachment(PrescriptionFieldSchema field, string fp,
        IssueSink err)
    {
        var cfg = field.Attachment ??= new PrescriptionAttachmentConfigSchema();
        var allowed = cfg.AllowedContentTypes ?? [];
        if (allowed.Count == 0)
            err(fp + ".attachment.allowedContentTypes", "attachment_formats_required", "At least one allowed attachment format is required.", field.Key);
        if (allowed.Distinct(StringComparer.OrdinalIgnoreCase).Count() != allowed.Count)
            err(fp + ".attachment.allowedContentTypes", "attachment_formats_duplicate", "Allowed attachment formats must be unique.", field.Key);
        foreach (var ct in allowed)
            if (!PrescriptionAttachmentFormats.IsSupportedContentType(ct))
                err(fp + ".attachment.allowedContentTypes", "attachment_format_unsupported", $"Unsupported attachment content type '{ct}'.", field.Key);
        if (cfg.MaxFiles is < 1 or > 10)
            err(fp + ".attachment.maxFiles", "attachment_max_files", "Max files must be within 1-10.", field.Key);
        if (cfg.MaxFileSizeBytes is < 1 or > PrescriptionLimits.MaxAttachmentBytes)
            err(fp + ".attachment.maxFileSizeBytes", "attachment_max_size", "Max file size is out of range.", field.Key);
        if (cfg.Category is { Length: > 60 })
            err(fp + ".attachment.category", "attachment_category", "Attachment category is limited to 60 characters.", field.Key);
        if (field.Validation?.MinItems is > 10 || field.Validation?.MaxItems is > 10)
            err(fp + ".validation", "attachment_items_range", "Attachment item limits cannot exceed 10.", field.Key);
    }

    private static void ValidateStaticOptions(
        List<PrescriptionOptionSchema>? options, string path, string defaultLang, List<string> supported,
        bool strict, IssueSink err)
    {
        if (options is null || options.Count == 0)
        {
            err(path, "options_required", "At least one option is required for a static choice field.");
            return;
        }
        if (options.Count > PrescriptionLimits.MaxOptionsPerField)
            err(path, "options_limit", $"At most {PrescriptionLimits.MaxOptionsPerField} options are allowed.");
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < options.Count; i++)
        {
            var opt = options[i];
            if (opt is null) { err($"{path}[{i}]", "option_required", "Option cannot be null."); continue; }
            var value = (opt.Value ?? string.Empty).Trim();
            if (value.Length is 0 or > 120)
                err($"{path}[{i}].value", "option_value_invalid", "Option value is required (1-120 characters).");
            if (!seen.Add(value))
                err($"{path}[{i}].value", "option_value_duplicate", $"Duplicate option value '{value}'.");
            CheckTranslations(opt.Labels, $"{path}[{i}].labels", null, defaultLang, supported,
                PrescriptionLimits.MaxLabel, strict, err, "option label");
        }
    }

    private static void ValidateKey(string? key, string path,
        IssueSink err, string label)
    {
        if (string.IsNullOrWhiteSpace(key) || !KeyRegex().IsMatch(key))
            err(path, $"{label}_key_invalid", $"{label} key must match ^[a-z][a-zA-Z0-9_]{{0,63}}$.");
    }

    private static void CheckTranslations(
        Dictionary<string, string>? map, string path, string? fallback, string defaultLang,
        List<string> supported, int maxLength, bool strict,
        IssueSink err, string label, bool requireDefault = true)
    {
        map ??= [];
        foreach (var key in map.Keys)
            if (!AllowedLanguages.Contains(key))
                err($"{path}.{key}", "language_unknown", $"Unknown translation language '{key}'.");
        var defaultText = map.TryGetValue(defaultLang, out var d) && !string.IsNullOrWhiteSpace(d)
            ? d.Trim()
            : (defaultLang == "fa" || fallback is null ? null : fallback?.Trim());
        if (defaultLang == "fa") defaultText = map.TryGetValue(defaultLang, out var dd) && !string.IsNullOrWhiteSpace(dd) ? dd.Trim() : fallback?.Trim();
        if (requireDefault && string.IsNullOrWhiteSpace(defaultText))
            err(path, "label_required", $"A {label} in the default language ({defaultLang}) is required.");
        foreach (var lang in supported)
        {
            map.TryGetValue(lang, out var text);
            if (string.IsNullOrWhiteSpace(text) && lang == defaultLang) text = defaultText;
            if (strict && requireDefault && string.IsNullOrWhiteSpace(text))
                err($"{path}.{lang}", "translation_missing", $"Translation for '{lang}' is required before publication.");
            if (!string.IsNullOrWhiteSpace(text) && text.Length > maxLength)
                err($"{path}.{lang}", "translation_too_long", $"Translation for '{lang}' exceeds {maxLength} characters.");
        }
    }

    private static void CheckOptionalTranslations(
        Dictionary<string, string>? map, string path, string defaultLang, List<string> supported,
        int maxLength, bool strict, IssueSink err)
    {
        if (map is null || map.Count == 0) return;
        foreach (var key in map.Keys)
            if (!AllowedLanguages.Contains(key))
                err($"{path}.{key}", "language_unknown", $"Unknown translation language '{key}'.");
        foreach (var lang in supported)
        {
            if (map.TryGetValue(lang, out var text))
            {
                if (string.IsNullOrWhiteSpace(text) && strict)
                    err($"{path}.{lang}", "translation_empty", $"Translation for '{lang}' cannot be empty.");
                if (text is not null && text.Length > maxLength)
                    err($"{path}.{lang}", "translation_too_long", $"Translation for '{lang}' exceeds {maxLength} characters.");
            }
        }
    }

    private static void ValidateCondition(
        PrescriptionCondition? condition, string path, string? ownerField,
        IReadOnlyDictionary<string, PrescriptionFieldSchema> fields, int depth, ref int nodeCount,
        IssueSink err)
    {
        nodeCount += 1;
        if (nodeCount > PrescriptionLimits.MaxConditionNodes)
        {
            err(path, "condition_complexity", "Condition has too many nodes.");
            return;
        }
        if (depth > PrescriptionLimits.MaxConditionDepth)
        {
            err(path, "condition_depth", "Condition nesting is too deep.");
            return;
        }
        if (condition is null) { err(path, "condition_required", "Condition node cannot be null."); return; }
        if (condition.IsGroup)
        {
            if (condition.Combinator is not ("and" or "or"))
                err(path + ".combinator", "condition_combinator", "Condition combinator must be 'and' or 'or'.");
            if (condition.Field is not null || condition.Operator is not null || condition.Value is not null || condition.Values is { Count: > 0 })
                err(path, "condition_mixed", "A condition group cannot also contain a leaf comparison.");
            var children = condition.Children ?? [];
            if (children.Count == 0)
                err(path + ".children", "condition_children_required", "A condition group needs at least one child.");
            if (children.Count > 50)
                err(path + ".children", "condition_complexity", "A condition group holds at most 50 children.");
            foreach (var child in children) ValidateCondition(child, path + ".children", ownerField, fields, depth + 1, ref nodeCount, err);
            return;
        }
        if (condition.Children is { Count: > 0 } || !string.IsNullOrWhiteSpace(condition.Combinator))
            err(path, "condition_mixed", "A leaf condition cannot contain children or a combinator.");
        if (string.IsNullOrWhiteSpace(condition.Field) || !fields.TryGetValue(condition.Field, out var refField))
        {
            err(path + ".field", "condition_unknown_field", $"Condition references unknown field '{condition.Field}'.");
            return;
        }
        if (ownerField is not null && condition.Field == ownerField)
            err(path + ".field", "condition_self_reference", "A field condition cannot reference itself.", ownerField);
        if (!PrescriptionOperators.IsKnown(condition.Operator))
        {
            err(path + ".operator", "condition_operator_invalid", $"Unsupported condition operator '{condition.Operator}'.");
            return;
        }
        var op = condition.Operator!;
        var refType = refField.Type;
        if (op is PrescriptionOperators.Exists or PrescriptionOperators.NotExists)
        {
            if (condition.Value is not null || condition.Values is { Count: > 0 })
                err(path, "condition_value_unexpected", "exists/notExists operators take no value.");
            return;
        }
        if (op is PrescriptionOperators.GreaterThan or PrescriptionOperators.LessThan)
        {
            if (condition.Values is { Count: > 0 })
                err(path + ".values", "condition_value_unexpected", "Comparison operators take a single value.");
            if (condition.Value is null or "" or { Length: > 120 })
                err(path + ".value", "condition_value_required", "Comparison requires a value.");
            if (!(PrescriptionFieldTypes.IsNumeric(refType) || PrescriptionFieldTypes.IsDateLike(refType)))
                err(path + ".field", "condition_operator_type", $"Operator '{op}' is not valid for field type '{refType}'.");
            else if (condition.Value is not null)
            {
                if (PrescriptionFieldTypes.IsNumeric(refType)
                    && !decimal.TryParse(condition.Value, NumberStyles.Number, CultureInfo.InvariantCulture, out _))
                    err(path + ".value", "condition_value_type", "Numeric comparison requires a numeric value.");
                if (refType == PrescriptionFieldTypes.Date
                    && !DateOnly.TryParseExact(condition.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                    err(path + ".value", "condition_value_type", "Date comparison requires yyyy-MM-dd.");
                if (refType == PrescriptionFieldTypes.DateTime && !DateTimeOffset.TryParse(condition.Value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out _))
                    err(path + ".value", "condition_value_type", "DateTime comparison requires an ISO timestamp.");
            }
            return;
        }
        if (op is PrescriptionOperators.In or PrescriptionOperators.NotIn)
        {
            if (condition.Value is not null) err(path + ".value", "condition_value_unexpected", "in/notIn operators use values[].");
            var values = condition.Values ?? [];
            if (values.Count == 0) err(path + ".values", "condition_values_required", "in/notIn requires at least one value.");
            if (values.Count > 50) err(path + ".values", "condition_complexity", "in/notIn accepts at most 50 values.");
            if (values.Any(v => v is null || v.Length > 200))
                err(path + ".values", "condition_value_invalid", "Condition values must be 1-200 characters.");
            if (!PrescriptionFieldTypes.IsStringScalar(refType) && refType != PrescriptionFieldTypes.Boolean)
                err(path + ".field", "condition_operator_type", $"Operator '{op}' is not valid for field type '{refType}'.");
            return;
        }
        // equals / notEquals
        if (condition.Values is { Count: > 0 }) err(path + ".values", "condition_value_unexpected", "equals/notEquals take a single value.");
        if (condition.Value is null or { Length: > 200 })
            err(path + ".value", "condition_value_required", "equals/notEquals requires a value.");
        if (!(PrescriptionFieldTypes.IsStringScalar(refType) || refType == PrescriptionFieldTypes.Boolean))
            err(path + ".field", "condition_operator_type", $"Operator '{op}' is not valid for field type '{refType}'.");
    }
}
