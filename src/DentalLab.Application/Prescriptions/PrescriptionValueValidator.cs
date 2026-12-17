// Module 03: server-side value validator + normalizer. The backend never trusts
// frontend validation: hidden fields are dropped, types/options/catalog refs/
// teeth/files/bindings are validated, and structured normalized values plus
// snapshot display strings are produced for persistence.

using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using DentalLab.Application.Cases;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Prescriptions;

namespace DentalLab.Application.Prescriptions;

public static partial class PrescriptionValueValidator
{
    [GeneratedRegex("^[^@\\s]+@[^@\\s]+\\.[^@\\s]+$")]
    private static partial Regex EmailRegex();

    [GeneratedRegex("^[0-9+()\\-.\\s]{3,50}$")]
    private static partial Regex PhoneRegex();

    private static readonly HashSet<char> ControlAllowed = ['\n', '\t'];

    public static PrescriptionValuesValidationResult Validate(
        PrescriptionTemplateSchema schema,
        IReadOnlyDictionary<string, JsonElement>? rawValues,
        PrescriptionLookupSnapshot lookups,
        IReadOnlyDictionary<Guid, PrescriptionAttachmentMeta>? attachments = null,
        bool requireBindings = true)
    {
        var result = new PrescriptionValuesValidationResult();
        void Err(string path, string code, string message, string? fieldKey = null) =>
            result.Errors.Add(new(path, code, message, fieldKey));

        rawValues ??= new Dictionary<string, JsonElement>();
        attachments ??= new Dictionary<Guid, PrescriptionAttachmentMeta>();
        if (rawValues.Count > 200)
        {
            Err("values", "values_limit", "Too many values were submitted.");
            return result;
        }
        var fields = PrescriptionConditionEvaluator.FieldMap(schema);
        foreach (var key in rawValues.Keys)
        {
            if (!fields.ContainsKey(key))
                Err($"values.{(key.Length > 80 ? key[..80] : key)}", "unknown_field",
                    $"Field '{key}' is not part of the published template.", key.Length <= 64 ? key : null);
        }
        var effective = PrescriptionConditionEvaluator.EffectiveValues(schema, rawValues);
        var ordered = schema.Sections.OrderBy(s => s.Order).SelectMany(s => s.Fields.OrderBy(f => f.Order)).ToList();
        var usedAssets = new HashSet<Guid>();
        var normalizedValues = new Dictionary<string, object?>(StringComparer.Ordinal);
        var displayValues = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var field in ordered)
        {
            if (!fields.ContainsKey(field.Key)) continue;
            var visible = field.Visibility is null
                || PrescriptionConditionEvaluator.Evaluate(field.Visibility, effective, fields);
            if (!visible)
            {
                if (rawValues.TryGetValue(field.Key, out var hiddenRaw)
                    && hiddenRaw.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null)
                    && !IsEmpty(hiddenRaw))
                    result.HiddenFieldCount += 1;
                continue;
            }
            var hasRaw = effective.TryGetValue(field.Key, out var raw)
                && raw.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null);
            if (hasRaw && IsEmpty(raw)) hasRaw = false;
            var required = PrescriptionConditionEvaluator.IsRequired(field, effective, fields);
            if (!hasRaw)
            {
                if (required)
                    Err($"values.{field.Key}", "field_required",
                        $"Field '{field.Key}' is required.", field.Key);
                continue;
            }
            var (ok, normalized, display) = ParseField(field, raw, effective, fields, lookups, attachments, usedAssets, result);
            if (!ok) continue;
            normalizedValues[field.Key] = normalized;
            displayValues[field.Key] = display ?? string.Empty;
        }

        // Cross-field rules
        foreach (var rule in schema.Rules ?? [])
        {
            if (rule.When is not null && !PrescriptionConditionEvaluator.Evaluate(rule.When, effective, fields))
                continue;
            var message = Localized(rule.Message, schema.DefaultLanguage)
                ?? $"Validation rule '{rule.Key}' was not satisfied.";
            foreach (var key in rule.RequiredFields ?? [])
            {
                if (!fields.TryGetValue(key, out var rf)) continue;
                var visible = rf.Visibility is null
                    || PrescriptionConditionEvaluator.Evaluate(rf.Visibility, effective, fields);
                if (!visible) continue;
                if (!HasEffectiveValue(effective, key))
                {
                    var msg = Localized(rule.Message, schema.DefaultLanguage) ?? message;
                    Err($"rules.{rule.Key}.required.{key}", "rule_required", msg, key);
                }
            }
            foreach (var key in rule.ForbiddenFields ?? [])
            {
                if (!fields.ContainsKey(key)) continue;
                if (HasEffectiveValue(effective, key))
                    Err($"rules.{rule.Key}.forbidden.{key}", "rule_forbidden", message, key);
            }
        }

        result.NormalizedValues.Clear();
        foreach (var kv in normalizedValues) result.NormalizedValues[kv.Key] = kv.Value;
        foreach (var kv in displayValues) result.DisplayValues[kv.Key] = kv.Value;

        // Binding extraction + case mapping prerequisites
        var bindingField = new Dictionary<string, PrescriptionFieldSchema>(StringComparer.Ordinal);
        foreach (var f in ordered)
            if (!string.IsNullOrWhiteSpace(f.Binding)) bindingField[f.Binding] = f;

        string? BindingString(string binding)
        {
            if (!bindingField.TryGetValue(binding, out var f)) return null;
            return normalizedValues.TryGetValue(f.Key, out var v) ? v as string : null;
        }
        void RequireBinding(string binding, string errorCode, string message)
        {
            if (bindingField.TryGetValue(binding, out var f))
            {
                if (!normalizedValues.ContainsKey(f.Key) && requireBindings)
                    Err($"values.{f.Key}", errorCode, message, f.Key);
            }
            else if (requireBindings)
                Err("bindings", "binding_missing", $"Template does not define the required '{binding}' field.", binding);
        }

        RequireBinding(PrescriptionBindings.PatientRef, "binding_required", "Patient reference is required.");
        RequireBinding(PrescriptionBindings.CatalogItem, "binding_required", "Product/catalog item is required.");
        RequireBinding(PrescriptionBindings.Tooth, "binding_required", "At least one tooth is required.");
        RequireBinding(PrescriptionBindings.Shade, "binding_required", "Shade is required.");

        var patientRef = BindingString(PrescriptionBindings.PatientRef)?.Trim();
        if (!string.IsNullOrEmpty(patientRef))
        {
            if (patientRef.Length > 100)
                Err($"values.{bindingField[PrescriptionBindings.PatientRef].Key}", "binding_length",
                    "Patient reference is limited to 100 characters.", bindingField[PrescriptionBindings.PatientRef].Key);
            result.PatientRef = patientRef;
        }
        if (bindingField.TryGetValue(PrescriptionBindings.CatalogItem, out var catField)
            && normalizedValues.TryGetValue(catField.Key, out var catVal)
            && catVal is string catId && Guid.TryParse(catId, out var catGuid)
            && lookups.CatalogItems.TryGetValue(catGuid, out var catItem))
        {
            result.CatalogItemId = catGuid;
            result.CatalogItemName = catItem.Name;
            result.CatalogItemCode = catItem.Code;
        }
        if (bindingField.TryGetValue(PrescriptionBindings.Tooth, out var toothField)
            && normalizedValues.TryGetValue(toothField.Key, out var toothVal)
            && toothVal is List<string> teeth)
        {
            if (teeth.Count == 0 && requireBindings)
                Err($"values.{toothField.Key}", "binding_required", "At least one tooth is required.", toothField.Key);
            if (teeth.Count > CaseLinePolicy.MaxLinesPerCase)
                Err($"values.{toothField.Key}", "binding_too_many", "At most 64 teeth/case lines are allowed.", toothField.Key);
            result.Teeth = teeth;
        }
        var shade = BindingString(PrescriptionBindings.Shade)?.Trim();
        if (!string.IsNullOrEmpty(shade))
        {
            if (shade.Length > 50)
                Err($"values.{bindingField[PrescriptionBindings.Shade].Key}", "binding_length",
                    "Shade is limited to 50 characters.", bindingField[PrescriptionBindings.Shade].Key);
            result.Shade = shade;
        }
        var shadeSystem = BindingString(PrescriptionBindings.ShadeSystem)?.Trim();
        if (shadeSystem is { Length: > 32 })
            Err($"values.{bindingField[PrescriptionBindings.ShadeSystem].Key}", "binding_length",
                "Shade system is limited to 32 characters.", bindingField[PrescriptionBindings.ShadeSystem].Key);
        result.ShadeSystem = shadeSystem is { Length: > 0 } && shadeSystem.Length <= 32 ? shadeSystem : null;
        if (result.ShadeSystem is null && result.Shade.Length > 0
            && lookups.ShadeValues.TryGetValue(result.Shade, out var shadeOpt))
            result.ShadeSystem = shadeOpt.SystemCode.Length <= 32 ? shadeOpt.SystemCode : null;

        if (bindingField.TryGetValue(PrescriptionBindings.Material, out var matField)
            && normalizedValues.TryGetValue(matField.Key, out var matVal)
            && matVal is string matId && Guid.TryParse(matId, out var matGuid)
            && lookups.Materials.TryGetValue(matGuid, out var matItem))
        {
            if (matItem.Name.Length > 100)
                Err($"values.{matField.Key}", "binding_length", "Material name is limited to 100 characters.", matField.Key);
            else result.MaterialName = matItem.Name.Trim();
        }
        if (bindingField.TryGetValue(PrescriptionBindings.Quantity, out var qtyField))
        {
            if (normalizedValues.TryGetValue(qtyField.Key, out var qtyVal) && qtyVal is long q)
            {
                if (q is < 1 or > 32)
                    Err($"values.{qtyField.Key}", "binding_range", "Quantity must be 1-32.", qtyField.Key);
                else result.Quantity = (int)q;
            }
        }
        var priority = BindingString(PrescriptionBindings.Priority)?.Trim();
        if (!string.IsNullOrEmpty(priority))
        {
            if (priority is not ("Normal" or "Rush"))
                Err($"values.{bindingField[PrescriptionBindings.Priority].Key}", "binding_value",
                    "Priority must be Normal or Rush.", bindingField[PrescriptionBindings.Priority].Key);
            else result.Priority = priority;
        }
        var due = BindingString(PrescriptionBindings.DueDate)?.Trim();
        if (!string.IsNullOrEmpty(due))
        {
            if (!DateOnly.TryParseExact(due, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dueDate))
                Err($"values.{bindingField[PrescriptionBindings.DueDate].Key}", "binding_value",
                    "Due date must be yyyy-MM-dd.", bindingField[PrescriptionBindings.DueDate].Key);
            else result.DueDate = dueDate;
        }
        var notes = BindingString(PrescriptionBindings.Notes)?.Trim();
        if (!string.IsNullOrEmpty(notes))
        {
            if (notes.Length > 2000)
                Err($"values.{bindingField[PrescriptionBindings.Notes].Key}", "binding_length",
                    "Notes are limited to 2000 characters.", bindingField[PrescriptionBindings.Notes].Key);
            else result.Notes = notes;
        }
        var implantSystem = BindingString(PrescriptionBindings.ImplantSystem)?.Trim();
        if (!string.IsNullOrEmpty(implantSystem))
        {
            if (implantSystem.Length > 100)
                Err($"values.{bindingField[PrescriptionBindings.ImplantSystem].Key}", "binding_length",
                    "Implant system is limited to 100 characters.", bindingField[PrescriptionBindings.ImplantSystem].Key);
            else result.ImplantSystem = implantSystem;
        }
        var implantComp = BindingString(PrescriptionBindings.ImplantComponentRef)?.Trim();
        if (!string.IsNullOrEmpty(implantComp))
        {
            if (implantComp.Length > 100)
                Err($"values.{bindingField[PrescriptionBindings.ImplantComponentRef].Key}", "binding_length",
                    "Implant component is limited to 100 characters.", bindingField[PrescriptionBindings.ImplantComponentRef].Key);
            else result.ImplantComponentRef = implantComp;
        }

        if (result.IsValid && result.Teeth.Count > 0)
        {
            foreach (var tooth in result.Teeth)
            {
                result.CaseLines.Add(new CaseLineInput(
                    result.CatalogItemId, tooth, result.Shade, result.MaterialName, result.Quantity,
                    result.Notes, result.ShadeSystem, result.ImplantSystem, result.ImplantComponentRef));
            }
        }
        return result;
    }

    private static (bool Ok, object? Normalized, string? Display) ParseField(
        PrescriptionFieldSchema field, JsonElement raw, IReadOnlyDictionary<string, JsonElement> effective,
        IReadOnlyDictionary<string, PrescriptionFieldSchema> fields, PrescriptionLookupSnapshot lookups,
        IReadOnlyDictionary<Guid, PrescriptionAttachmentMeta> attachments, HashSet<Guid> usedAssets,
        PrescriptionValuesValidationResult result)
    {
        bool Fail(string code, string message)
        {
            result.Errors.Add(new($"values.{field.Key}", code, message, field.Key));
            return false;
        }
        var type = field.Type;
        var v = field.Validation;
        switch (type)
        {
            case PrescriptionFieldTypes.Text:
            case PrescriptionFieldTypes.Textarea:
            case PrescriptionFieldTypes.Email:
            case PrescriptionFieldTypes.Phone:
            {
                if (raw.ValueKind != JsonValueKind.String)
                {
                    Fail("field_type", "Expected text.");
                    return (false, null, null);
                }
                var text = raw.GetString() ?? string.Empty;
                if (type == PrescriptionFieldTypes.Textarea)
                    text = text.Replace("\r\n", "\n").Replace('\r', '\n');
                text = text.Trim();
                var allowNewline = type == PrescriptionFieldTypes.Textarea;
                if (text.Any(c => char.IsControl(c) && !(allowNewline && ControlAllowed.Contains(c)) && c != '\r'))
                {
                    Fail("field_invalid", "Text contains disallowed control characters.");
                    return (false, null, null);
                }
                var max = v?.MaxLength ?? (type switch
                {
                    PrescriptionFieldTypes.Textarea => PrescriptionLimits.MaxStaticText,
                    PrescriptionFieldTypes.Email => 320,
                    PrescriptionFieldTypes.Phone => 50,
                    _ => 500
                });
                max = Math.Min(max, type == PrescriptionFieldTypes.Textarea ? 4000 : type == PrescriptionFieldTypes.Text ? 1000 : max);
                if (text.Length > max) { Fail("field_too_long", $"Text exceeds {max} characters."); return (false, null, null); }
                if (v?.MinLength is { } min && text.Length < min) { Fail("field_too_short", $"Text must be at least {min} characters."); return (false, null, null); }
                if (type == PrescriptionFieldTypes.Email && !EmailRegex().IsMatch(text)) { Fail("field_invalid", "Invalid email address."); return (false, null, null); }
                if (type == PrescriptionFieldTypes.Phone && !PhoneRegex().IsMatch(text)) { Fail("field_invalid", "Invalid phone number."); return (false, null, null); }
                return (true, text, text);
            }
            case PrescriptionFieldTypes.Integer:
            {
                long value;
                if (raw.ValueKind == JsonValueKind.Number && raw.TryGetInt64(out value)) { }
                else if (raw.ValueKind == JsonValueKind.String && long.TryParse(raw.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value)) { }
                else { Fail("field_type", "Expected an integer."); return (false, null, null); }
                if (v?.Min is { } min && value < min) { Fail("field_range", $"Value must be at least {min}."); return (false, null, null); }
                if (v?.Max is { } max && value > max) { Fail("field_range", $"Value must be at most {max}."); return (false, null, null); }
                return (true, value, value.ToString(CultureInfo.InvariantCulture));
            }
            case PrescriptionFieldTypes.Decimal:
            case PrescriptionFieldTypes.Number:
            {
                decimal value;
                if (raw.ValueKind == JsonValueKind.Number && decimal.TryParse(raw.GetRawText(), NumberStyles.Number, CultureInfo.InvariantCulture, out value)) { }
                else if (raw.ValueKind == JsonValueKind.String && decimal.TryParse(raw.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out value)) { }
                else { Fail("field_type", "Expected a number."); return (false, null, null); }
                if (v?.DecimalPlaces is { } dp && decimal.Round(value, dp) != value)
                { Fail("field_precision", $"At most {dp} decimal places are allowed."); return (false, null, null); }
                if (v?.Min is { } min && value < min) { Fail("field_range", $"Value must be at least {min}."); return (false, null, null); }
                if (v?.Max is { } max && value > max) { Fail("field_range", $"Value must be at most {max}."); return (false, null, null); }
                return (true, value, value.ToString(CultureInfo.InvariantCulture));
            }
            case PrescriptionFieldTypes.Date:
            {
                if (raw.ValueKind != JsonValueKind.String
                    || !DateOnly.TryParseExact(raw.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                { Fail("field_date", "Expected a date in yyyy-MM-dd format."); return (false, null, null); }
                if (v?.MinDate is not null && DateOnly.TryParseExact(v.MinDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var minD) && date < minD)
                { Fail("field_range", $"Date must be on or after {v.MinDate}."); return (false, null, null); }
                if (v?.MaxDate is not null && DateOnly.TryParseExact(v.MaxDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var maxD) && date > maxD)
                { Fail("field_range", $"Date must be on or before {v.MaxDate}."); return (false, null, null); }
                var iso = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                return (true, iso, iso);
            }
            case PrescriptionFieldTypes.DateTime:
            {
                if (raw.ValueKind != JsonValueKind.String
                    || !DateTimeOffset.TryParse(raw.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dt))
                { Fail("field_datetime", "Expected an ISO date-time."); return (false, null, null); }
                var iso = dt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
                return (true, iso, iso);
            }
            case PrescriptionFieldTypes.Boolean:
            {
                if (raw.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                { Fail("field_type", "Expected a boolean."); return (false, null, null); }
                var b = raw.GetBoolean();
                return (true, b, b ? "true" : "false");
            }
            case PrescriptionFieldTypes.Select:
            case PrescriptionFieldTypes.Radio:
            case PrescriptionFieldTypes.MultiSelect:
            case PrescriptionFieldTypes.CheckboxGroup:
            {
                var source = string.IsNullOrWhiteSpace(field.OptionsSource) ? "static" : field.OptionsSource;
                var allowed = ResolveChoiceOptions(field, source, lookups);
                var multiple = type is PrescriptionFieldTypes.MultiSelect or PrescriptionFieldTypes.CheckboxGroup;
                if (!multiple)
                {
                    if (raw.ValueKind != JsonValueKind.String) { Fail("field_type", "Expected a single option."); return (false, null, null); }
                    var val = (raw.GetString() ?? string.Empty).Trim();
                    if (!allowed.TryGetValue(val, out var opt)) { Fail("option_invalid", $"Option '{val}' is not allowed."); return (false, null, null); }
                    return (true, opt.Value, opt.Display);
                }
                if (raw.ValueKind != JsonValueKind.Array) { Fail("field_type", "Expected a list of options."); return (false, null, null); }
                var list = new List<string>();
                var labels = new List<string>();
                foreach (var el in raw.EnumerateArray())
                {
                    if (el.ValueKind != JsonValueKind.String) { Fail("field_type", "Options must be strings."); return (false, null, null); }
                    var val = (el.GetString() ?? string.Empty).Trim();
                    if (!allowed.TryGetValue(val, out var opt)) { Fail("option_invalid", $"Option '{val}' is not allowed."); return (false, null, null); }
                    if (!list.Contains(val, StringComparer.Ordinal)) { list.Add(val); labels.Add(opt.Display); }
                }
                var min = v?.MinItems ?? 0;
                var max = v?.MaxItems ?? PrescriptionLimits.MaxOptionsPerField;
                if (list.Count < min) { Fail("field_min_items", $"Select at least {min} option(s)."); return (false, null, null); }
                if (list.Count > max) { Fail("field_max_items", $"Select at most {max} option(s)."); return (false, null, null); }
                return (true, list, string.Join("، ", labels));
            }
            case PrescriptionFieldTypes.CatalogItem:
            {
                if (raw.ValueKind != JsonValueKind.String || !Guid.TryParse(raw.GetString(), out var id))
                { Fail("option_invalid", "A valid catalog item is required."); return (false, null, null); }
                if (!lookups.CatalogItems.TryGetValue(id, out var item) || !item.IsActive)
                { Fail("option_invalid", "Catalog item is unavailable."); return (false, null, null); }
                if (!string.IsNullOrWhiteSpace(field.OptionsFilter)
                    && !string.Equals(item.Category, field.OptionsFilter, StringComparison.OrdinalIgnoreCase))
                { Fail("option_invalid", $"Catalog item must be in category '{field.OptionsFilter}'."); return (false, null, null); }
                return (true, id.ToString("D"), $"{item.Name} ({item.Code})");
            }
            case PrescriptionFieldTypes.MaterialSelector:
            {
                if (raw.ValueKind != JsonValueKind.String || !Guid.TryParse(raw.GetString(), out var id))
                { Fail("option_invalid", "A valid material is required."); return (false, null, null); }
                if (!lookups.Materials.TryGetValue(id, out var mat) || !mat.IsActive)
                { Fail("option_invalid", "Material is unavailable."); return (false, null, null); }
                if (!string.IsNullOrWhiteSpace(field.OptionsFilter)
                    && !string.Equals(mat.Category, field.OptionsFilter, StringComparison.OrdinalIgnoreCase))
                { Fail("option_invalid", $"Material must be in category '{field.OptionsFilter}'."); return (false, null, null); }
                return (true, id.ToString("D"), string.IsNullOrWhiteSpace(mat.Manufacturer) ? mat.Name : $"{mat.Name} — {mat.Manufacturer}");
            }
            case PrescriptionFieldTypes.ShadeSelector:
            {
                if (raw.ValueKind != JsonValueKind.String) { Fail("field_type", "Expected a shade value."); return (false, null, null); }
                var code = (raw.GetString() ?? string.Empty).Trim();
                if (code.Length == 0) { Fail("option_invalid", "Shade value is required."); return (false, null, null); }
                if (!lookups.ShadeValues.TryGetValue(code, out var shade) || !shade.IsActive)
                { Fail("option_invalid", $"Shade '{code}' is unavailable."); return (false, null, null); }
                var expectedSystem = field.OptionsFilter?.Trim();
                if (!string.IsNullOrWhiteSpace(field.ShadeSystemFieldKey)
                    && effective.TryGetValue(field.ShadeSystemFieldKey, out var sysRaw)
                    && sysRaw.ValueKind == JsonValueKind.String)
                    expectedSystem = sysRaw.GetString()?.Trim();
                if (!string.IsNullOrWhiteSpace(expectedSystem)
                    && !string.Equals(shade.SystemCode, expectedSystem, StringComparison.OrdinalIgnoreCase))
                { Fail("option_invalid", $"Shade '{code}' does not belong to system '{expectedSystem}'."); return (false, null, null); }
                return (true, shade.Code, $"{shade.Name} ({shade.SystemName})");
            }
            case PrescriptionFieldTypes.ToothSelector:
            {
                var values = new List<string>();
                if (raw.ValueKind == JsonValueKind.Array)
                {
                    foreach (var el in raw.EnumerateArray())
                    {
                        if (el.ValueKind != JsonValueKind.String) { Fail("tooth_invalid", "Teeth must be FDI codes."); return (false, null, null); }
                        values.Add(el.GetString() ?? string.Empty);
                    }
                }
                else if (raw.ValueKind == JsonValueKind.String) values.Add(raw.GetString() ?? string.Empty);
                else { Fail("tooth_invalid", "Teeth must be a list of FDI codes."); return (false, null, null); }
                var parsed = new List<ToothPosition>();
                foreach (var rawTooth in values)
                {
                    if (!ToothNumbering.TryParseFdi(rawTooth, out var pos) || pos is null)
                    { Fail("tooth_invalid", $"Invalid FDI tooth code '{rawTooth}'."); return (false, null, null); }
                    if (parsed.All(p => p.Code != pos.Code)) parsed.Add(pos);
                }
                var toothOrder = ToothNumbering.All.Select((t, i) => (t.Code, i)).ToDictionary(x => x.Code, x => x.i);
                var orderedTeeth = parsed.OrderBy(p => toothOrder[p.Code]).Select(p => p.Code).ToList();
                var min = v?.MinItems ?? (field.Required ? 1 : 0);
                var max = Math.Min(52, v?.MaxItems ?? (field.Multiple ? 52 : 1));
                if (orderedTeeth.Count < min) { Fail("tooth_min", $"Select at least {min} tooth/teeth."); return (false, null, null); }
                if (orderedTeeth.Count > max) { Fail("tooth_max", $"Select at most {max} tooth/teeth."); return (false, null, null); }
                var display = string.Join("، ", orderedTeeth.Select(code =>
                {
                    if (lookups.Teeth.TryGetValue(code, out var t)) return $"{code} ({t.Universal}/{t.Palmer})";
                    var p = ToothNumbering.All.First(a => a.Code == code);
                    return $"{code} ({p.Universal}/{p.Palmer})";
                }));
                return (true, orderedTeeth, display);
            }
            case PrescriptionFieldTypes.Attachment:
            {
                var cfg = field.Attachment ?? new PrescriptionAttachmentConfigSchema();
                if (raw.ValueKind != JsonValueKind.Array) { Fail("field_type", "Attachments must be a list of asset ids."); return (false, null, null); }
                var ids = new List<Guid>();
                foreach (var el in raw.EnumerateArray())
                {
                    if (el.ValueKind != JsonValueKind.String || !Guid.TryParse(el.GetString(), out var id))
                    { Fail("attachment_invalid", "Attachment references must be valid asset ids."); return (false, null, null); }
                    if (ids.Contains(id)) continue;
                    if (!attachments.TryGetValue(id, out var meta))
                    { Fail("attachment_unavailable", "An attachment is missing or not uploaded by this account."); return (false, null, null); }
                    if (!cfg.AllowedContentTypes.Contains(meta.ContentType, StringComparer.OrdinalIgnoreCase))
                    { Fail("attachment_format", $"Attachment '{meta.FileName}' has an unsupported format."); return (false, null, null); }
                    if (meta.SizeBytes > cfg.MaxFileSizeBytes)
                    { Fail("attachment_size", $"Attachment '{meta.FileName}' exceeds the size limit."); return (false, null, null); }
                    if (usedAssets.Contains(id))
                    { Fail("attachment_duplicate", "The same file cannot be attached to multiple fields."); return (false, null, null); }
                    ids.Add(id);
                }
                var min = v?.MinItems ?? (field.Required ? 1 : 0);
                var max = Math.Min(10, Math.Min(cfg.MaxFiles, v?.MaxItems ?? 10));
                if (ids.Count < min) { Fail("attachment_min", $"Attach at least {min} file(s)."); return (false, null, null); }
                if (ids.Count > max) { Fail("attachment_max", $"Attach at most {max} file(s)."); return (false, null, null); }
                foreach (var id in ids)
                {
                    usedAssets.Add(id);
                    var meta = attachments[id];
                    result.Attachments.Add(new PrescriptionNormalizedAttachment(
                        field.Key, id, meta.FileName, meta.ContentType, meta.SizeBytes, meta.Version));
                }
                var display = string.Join("، ", ids.Select(id => attachments[id].FileName));
                return (true, ids.Select(id => id.ToString("D")).ToList(), display);
            }
            default:
                Fail("field_type_unsupported", $"Unsupported field type '{type}'.");
                return (false, null, null);
        }
    }

    private static Dictionary<string, (string Value, string Display)> ResolveChoiceOptions(
        PrescriptionFieldSchema field, string source, PrescriptionLookupSnapshot lookups)
    {
        var map = new Dictionary<string, (string, string)>(StringComparer.Ordinal);
        if (source == "static")
        {
            foreach (var opt in (field.Options ?? []).Where(o => o.IsActive))
            {
                var value = (opt.Value ?? string.Empty).Trim();
                if (value.Length == 0) continue;
                map[value] = (value, Localized(opt.Labels, "fa") ?? value);
            }
            return map;
        }
        if (source == "shadeSystems")
        {
            foreach (var sys in lookups.ShadeSystems.Values.Where(s => s.IsActive))
                map[sys.Code] = (sys.Code, sys.Name);
            return map;
        }
        return map;
    }

    public static string? Localized(Dictionary<string, string>? map, string lang, string? fallback = null)
    {
        if (map is not null)
        {
            if (map.TryGetValue(lang, out var text) && !string.IsNullOrWhiteSpace(text)) return text;
            if (map.TryGetValue("en", out var en) && !string.IsNullOrWhiteSpace(en)) return en;
            var first = map.Values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
            if (first is not null) return first;
        }
        return fallback;
    }

    private static bool IsEmpty(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Undefined or JsonValueKind.Null => true,
        JsonValueKind.String => string.IsNullOrWhiteSpace(value.GetString()),
        JsonValueKind.Array => value.GetArrayLength() == 0,
        _ => false
    };

    private static bool HasEffectiveValue(IReadOnlyDictionary<string, JsonElement> effective, string key) =>
        effective.TryGetValue(key, out var value) && !IsEmpty(value);
}
