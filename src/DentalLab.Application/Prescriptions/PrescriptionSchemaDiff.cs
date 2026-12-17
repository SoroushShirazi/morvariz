// Module 03: version comparison / backward-compatibility notes. Pure diff of
// two declarative template schemas; historical submissions are never migrated.

namespace DentalLab.Application.Prescriptions;

public sealed record PrescriptionFieldChange(
    string FieldKey, string Path, string Kind, string? Before, string? After, string Description);

public sealed record PrescriptionCompatibilityNote(
    string Code, string Severity, string Message, string? FieldKey = null);

public sealed class PrescriptionSchemaDiffResult
{
    public int FromVersionNumber { get; set; }
    public int ToVersionNumber { get; set; }
    public List<string> AddedSections { get; set; } = [];
    public List<string> RemovedSections { get; set; } = [];
    public List<string> AddedFields { get; set; } = [];
    public List<string> RemovedFields { get; set; } = [];
    public List<PrescriptionFieldChange> ChangedFields { get; set; } = [];
    public List<string> AddedRules { get; set; } = [];
    public List<string> RemovedRules { get; set; } = [];
    public List<string> ChangedRules { get; set; } = [];
    public int CommonFieldsCount { get; set; }
    public List<PrescriptionCompatibilityNote> Compatibility { get; set; } = [];
}

public static class PrescriptionSchemaDiff
{
    public static PrescriptionSchemaDiffResult Compare(
        PrescriptionTemplateSchema from, PrescriptionTemplateSchema to,
        int fromVersionNumber, int toVersionNumber)
    {
        var diff = new PrescriptionSchemaDiffResult
        {
            FromVersionNumber = fromVersionNumber,
            ToVersionNumber = toVersionNumber
        };
        var fromSections = (from.Sections ?? []).GroupBy(s => s.Key, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var toSections = (to.Sections ?? []).GroupBy(s => s.Key, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        foreach (var key in toSections.Keys.Except(fromSections.Keys, StringComparer.Ordinal).OrderBy(k => k))
            diff.AddedSections.Add(key);
        foreach (var key in fromSections.Keys.Except(toSections.Keys, StringComparer.Ordinal).OrderBy(k => k))
            diff.RemovedSections.Add(key);

        var fromFields = (from.Sections ?? []).SelectMany(s => s.Fields ?? [])
            .GroupBy(f => f.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var toFields = (to.Sections ?? []).SelectMany(s => s.Fields ?? [])
            .GroupBy(f => f.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        foreach (var key in toFields.Keys.Except(fromFields.Keys, StringComparer.Ordinal).OrderBy(k => k))
        {
            diff.AddedFields.Add(key);
            var f = toFields[key];
            if (f.Required || f.Visibility is not null || f.RequiredWhen is not null)
                diff.Compatibility.Add(new PrescriptionCompatibilityNote(
                    f.Required ? "new_required_field" : "new_conditional_field",
                    f.Required ? "warning" : "info",
                    $"New field '{key}' was added; previous prescriptions have no value for it.", key));
        }
        foreach (var key in fromFields.Keys.Except(toFields.Keys, StringComparer.Ordinal).OrderBy(k => k))
        {
            diff.RemovedFields.Add(key);
            diff.Compatibility.Add(new PrescriptionCompatibilityNote(
                "historical_values_unmapped", "warning",
                $"Field '{key}' was removed; historical submissions remain readable under their original template version, but new forms will not collect it.", key));
        }
        foreach (var key in fromFields.Keys.Intersect(toFields.Keys, StringComparer.Ordinal).OrderBy(k => k))
        {
            diff.CommonFieldsCount += 1;
            var a = fromFields[key];
            var b = toFields[key];
            void Changed(string path, string kind, string? before, string? after, string description)
            {
                if (before == after) return;
                diff.ChangedFields.Add(new PrescriptionFieldChange(key, path, kind, before, after, description));
            }
            Changed("type", "type_changed", a.Type, b.Type, "Field type changed.");
            if (a.Type != b.Type)
                diff.Compatibility.Add(new PrescriptionCompatibilityNote(
                    "type_changed", "warning", $"Field '{key}' changed type from '{a.Type}' to '{b.Type}'; old values may not map.", key));
            Changed("required", "required_changed", a.Required.ToString(), b.Required.ToString(), "Required rule changed.");
            if (!a.Required && b.Required)
                diff.Compatibility.Add(new PrescriptionCompatibilityNote(
                    "required_added", "warning", $"Field '{key}' became required; historical submissions may lack it.", key));
            Changed("binding", "binding_changed", a.Binding, b.Binding, "Case mapping binding changed.");
            Changed("multiple", "multiple_changed", a.Multiple.ToString(), b.Multiple.ToString(), "Multi-select capability changed.");
            Changed("optionsSource", "options_changed", a.OptionsSource, b.OptionsSource, "Option source changed.");
            Changed("optionsFilter", "options_changed", a.OptionsFilter, b.OptionsFilter, "Option filter changed.");
            Changed("shadeSystemFieldKey", "options_changed", a.ShadeSystemFieldKey, b.ShadeSystemFieldKey, "Shade system dependency changed.");
            Changed("options", "options_changed",
                PrescriptionJson.Serialize(a.Options ?? []), PrescriptionJson.Serialize(b.Options ?? []), "Static options changed.");
            Changed("validation", "validation_changed",
                PrescriptionJson.Serialize(a.Validation), PrescriptionJson.Serialize(b.Validation), "Validation limits changed.");
            Changed("visibility", "condition_changed",
                PrescriptionJson.Serialize(a.Visibility), PrescriptionJson.Serialize(b.Visibility), "Visibility condition changed.");
            Changed("requiredWhen", "condition_changed",
                PrescriptionJson.Serialize(a.RequiredWhen), PrescriptionJson.Serialize(b.RequiredWhen), "Conditional requirement changed.");
            Changed("attachment", "attachment_changed",
                PrescriptionJson.Serialize(a.Attachment), PrescriptionJson.Serialize(b.Attachment), "Attachment rules changed.");
            Changed("labels", "labels_changed",
                PrescriptionJson.Serialize(a.Labels ?? []), PrescriptionJson.Serialize(b.Labels ?? []), "Labels/translations changed.");
        }
        var fromRules = (from.Rules ?? []).GroupBy(r => r.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var toRules = (to.Rules ?? []).GroupBy(r => r.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        foreach (var key in toRules.Keys.Except(fromRules.Keys, StringComparer.Ordinal).OrderBy(k => k)) diff.AddedRules.Add(key);
        foreach (var key in fromRules.Keys.Except(toRules.Keys, StringComparer.Ordinal).OrderBy(k => k)) diff.RemovedRules.Add(key);
        foreach (var key in fromRules.Keys.Intersect(toRules.Keys, StringComparer.Ordinal).OrderBy(k => k))
            if (PrescriptionJson.Serialize(fromRules[key]) != PrescriptionJson.Serialize(toRules[key]))
                diff.ChangedRules.Add(key);
        if (diff.AddedRules.Count > 0 || diff.ChangedRules.Count > 0)
            diff.Compatibility.Add(new PrescriptionCompatibilityNote(
                "rules_changed", "warning", "Cross-field validation rules changed; review submission behavior."));
        if ((from.SupportedLanguages ?? []).Except(to.SupportedLanguages ?? []).Any())
            diff.Compatibility.Add(new PrescriptionCompatibilityNote(
                "languages_reduced", "warning", "Some template languages were removed."));
        return diff;
    }
}
