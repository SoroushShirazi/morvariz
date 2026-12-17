// Module 03: pure schema/condition/value validation engine tests.

using System.Text.Json;
using DentalLab.Application.Prescriptions;

namespace DentalLab.UnitTests;

public sealed class PrescriptionEngineTests
{
    private static Dictionary<string, string> L(string en, string? fa = null) =>
        new() { ["en"] = en, ["fa"] = fa ?? en };

    private static PrescriptionTemplateSchema BaseSchema()
    {
        return new PrescriptionTemplateSchema
        {
            Name = "Zirconia Crown", Description = "Crown order",
            DefaultLanguage = "en", SupportedLanguages = ["en", "fa"],
            NameTranslations = new() { ["en"] = "Zirconia Crown", ["fa"] = "روکش زیرکونیا" },
            DescriptionTranslations = new() { ["en"] = "Crown order", ["fa"] = "سفارش روکش" },
            ProductCategory = "Crown",
            Sections =
            [
                new PrescriptionSectionSchema
                {
                    Key = "order", Labels = L("Order"), Order = 1,
                    Fields =
                    [
                        new PrescriptionFieldSchema { Key = "patient_ref", Type = PrescriptionFieldTypes.Text, Labels = L("Patient ref"), Required = true, Binding = PrescriptionBindings.PatientRef },
                        new PrescriptionFieldSchema { Key = "product", Type = PrescriptionFieldTypes.CatalogItem, Labels = L("Product"), Required = true, Binding = PrescriptionBindings.CatalogItem },
                        new PrescriptionFieldSchema { Key = "teeth", Type = PrescriptionFieldTypes.ToothSelector, Labels = L("Teeth"), Required = true, Binding = PrescriptionBindings.Tooth, Multiple = true },
                        new PrescriptionFieldSchema { Key = "shade_system", Type = PrescriptionFieldTypes.Select, Labels = L("Shade system"), OptionsSource = "shadeSystems", Binding = PrescriptionBindings.ShadeSystem },
                        new PrescriptionFieldSchema { Key = "shade", Type = PrescriptionFieldTypes.ShadeSelector, Labels = L("Shade"), Required = true, Binding = PrescriptionBindings.Shade, ShadeSystemFieldKey = "shade_system" },
                        new PrescriptionFieldSchema { Key = "material", Type = PrescriptionFieldTypes.MaterialSelector, Labels = L("Material"), Binding = PrescriptionBindings.Material },
                        new PrescriptionFieldSchema { Key = "implant", Type = PrescriptionFieldTypes.Text, Labels = L("Implant system"), Binding = PrescriptionBindings.ImplantSystem, Visibility = new PrescriptionCondition { Field = "material", Operator = PrescriptionOperators.Exists } },
                        new PrescriptionFieldSchema { Key = "notes", Type = PrescriptionFieldTypes.Textarea, Labels = L("Notes"), Binding = PrescriptionBindings.Notes }
                    ]
                }
            ]
        };
    }

    private static PrescriptionLookupSnapshot Snapshot()
    {
        var cat = new Dictionary<Guid, PrescriptionCatalogItemOption>
        {
            [Guid.Parse("11111111-1111-1111-1111-111111111111")] = new(Guid.Parse("11111111-1111-1111-1111-111111111111"), "ZIR-CROWN", "Zirconia Crown", "Crown", "unit", true)
        };
        var mat = new Dictionary<Guid, PrescriptionMaterialOption>
        {
            [Guid.Parse("22222222-2222-2222-2222-222222222222")] = new(Guid.Parse("22222222-2222-2222-2222-222222222222"), "ZR-01", "Zirconia Block", "Amann", "Material", "pc", true)
        };
        var systems = new Dictionary<string, PrescriptionShadeSystemOption>(StringComparer.OrdinalIgnoreCase)
        {
            ["VITA_CLASSICAL"] = new("VITA_CLASSICAL", "VITA Classical", 1, true)
        };
        var shades = new Dictionary<string, PrescriptionShadeOption>(StringComparer.OrdinalIgnoreCase)
        {
            ["VITA_CLASSICAL:A2"] = new("VITA_CLASSICAL:A2", "A2", "VITA_CLASSICAL", "VITA Classical", 1, true)
        };
        var teeth = new Dictionary<string, PrescriptionToothOption>(StringComparer.OrdinalIgnoreCase)
        {
            ["16"] = new("16", "3", "8~", "permanent", "maxilla", "molar", 1, 6)
        };
        return new PrescriptionLookupSnapshot(cat, mat, systems, shades, teeth);
    }

    private static JsonElement J(object value) => JsonSerializer.SerializeToElement(value);

    [Fact]
    public void Valid_complete_schema_passes_strict_publication_validation()
    {
        var report = PrescriptionSchemaValidator.Validate(BaseSchema(), strictForPublish: true, Snapshot());
        Assert.True(report.IsValid, string.Join("; ", report.Errors.Select(e => e.Code + ":" + e.Message)));
    }

    [Fact]
    public void Invalid_keys_types_bindings_conditions_and_cycles_are_rejected()
    {
        var schema = BaseSchema();
        schema.Sections[0].Fields.Add(new PrescriptionFieldSchema
        {
            Key = "Bad Key!", Type = "magic", Labels = L("Bad"),
            Visibility = new PrescriptionCondition { Field = "patient_ref", Operator = "eval", Value = "x" }
        });
        schema.Sections[0].Fields.Add(new PrescriptionFieldSchema
        {
            Key = "ghost", Type = PrescriptionFieldTypes.Text, Labels = L("Ghost"),
            Visibility = new PrescriptionCondition { Field = "missing", Operator = PrescriptionOperators.Exists }
        });
        schema.Sections[0].Fields.Add(new PrescriptionFieldSchema
        {
            Key = "dup", Type = PrescriptionFieldTypes.Text, Labels = L("Dup"), Binding = PrescriptionBindings.PatientRef,
            Visibility = new PrescriptionCondition { Field = "dup2", Operator = PrescriptionOperators.Exists }
        });
        schema.Sections[0].Fields.Add(new PrescriptionFieldSchema
        {
            Key = "dup2", Type = PrescriptionFieldTypes.Text, Labels = L("Dup2"),
            Visibility = new PrescriptionCondition { Field = "dup", Operator = PrescriptionOperators.Exists }
        });
        var report = PrescriptionSchemaValidator.Validate(schema, strictForPublish: true, Snapshot());
        Assert.False(report.IsValid);
        var codes = report.Errors.Select(e => e.Code).ToHashSet();
        Assert.Contains("field_key_invalid", codes);
        Assert.Contains("field_type_unsupported", codes);
        Assert.Contains("condition_unknown_field", codes);
        Assert.Contains("condition_operator_invalid", codes);
        Assert.Contains("binding_duplicate", codes);
        Assert.Contains("condition_cycle", codes);
    }

    [Fact]
    public void Publication_requires_mandatory_bindings_and_translations()
    {
        var schema = BaseSchema();
        schema.Sections[0].Fields.RemoveAll(f => f.Binding == PrescriptionBindings.Tooth);
        schema.Sections[0].Fields[0].Labels.Remove("fa");
        schema.NameTranslations.Remove("fa");
        var report = PrescriptionSchemaValidator.Validate(schema, strictForPublish: true, Snapshot());
        Assert.False(report.IsValid);
        var codes = report.Errors.Select(e => e.Code).ToHashSet();
        Assert.Contains("binding_required", codes);
        Assert.Contains("translation_missing", codes);
    }

    [Fact]
    public void Hidden_fields_are_dropped_and_conditional_required_validation_runs()
    {
        var schema = BaseSchema();
        var item = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var values = new Dictionary<string, JsonElement>
        {
            ["patient_ref"] = J("P-100"),
            ["product"] = J(item.ToString()),
            ["teeth"] = J(new[] { "16" }),
            ["shade"] = J("VITA_CLASSICAL:A2"),
            // material absent => implant field hidden, stale value must be dropped
            ["implant"] = J("stale-hidden-value"),
            ["unknown"] = J("x")
        };
        var result = PrescriptionValueValidator.Validate(schema, values, Snapshot(), null);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Code == "unknown_field");
        Assert.DoesNotContain(result.NormalizedValues.Keys, k => k == "implant");
        Assert.Equal(1, result.HiddenFieldCount);

        var mixed = values.ToDictionary(k => k.Key, v => v.Value);
        mixed.Remove("unknown");
        mixed["material"] = J(Guid.Parse("22222222-2222-2222-2222-222222222222").ToString());
        var valid = PrescriptionValueValidator.Validate(schema, mixed, Snapshot(), null);
        Assert.True(valid.IsValid, string.Join("; ", valid.Errors.Select(e => e.Code + ":" + e.Message)));
        Assert.Equal("P-100", valid.PatientRef);
        Assert.Equal("16", valid.Teeth.Single());
        Assert.Equal("Zirconia Block", valid.MaterialName);
        Assert.Equal("VITA_CLASSICAL:A2", valid.Shade);
        var line = Assert.Single(valid.CaseLines);
        Assert.Equal("16", line.Tooth);
        Assert.Equal("A2".Length > 0 ? "VITA_CLASSICAL:A2" : "", valid.Shade);
        Assert.Equal("Zirconia Block", line.Material);
    }

    [Fact]
    public void Invalid_teeth_options_catalog_material_and_attachments_are_rejected()
    {
        var schema = BaseSchema();
        schema.Sections[0].Fields.RemoveAll(f => f.Binding == PrescriptionBindings.ShadeSystem);
        schema.Sections[0].Fields.First(f => f.Key == "shade").ShadeSystemFieldKey = null;
        schema.Sections[0].Fields.Add(new PrescriptionFieldSchema
        {
            Key = "scan", Type = PrescriptionFieldTypes.Attachment, Labels = L("Scan"),
            Attachment = new PrescriptionAttachmentConfigSchema
            {
                AllowedContentTypes = ["model/stl"], MaxFiles = 1, MaxFileSizeBytes = 1000
            }
        });
        var values = new Dictionary<string, JsonElement>
        {
            ["patient_ref"] = J("P-100"),
            ["product"] = J(Guid.NewGuid().ToString()),
            ["teeth"] = J(new[] { "99" }),
            ["shade"] = J("UNKNOWN"),
            ["scan"] = J(new[] { Guid.NewGuid().ToString() })
        };
        var result = PrescriptionValueValidator.Validate(schema, values, Snapshot(), null);
        Assert.False(result.IsValid);
        var codes = result.Errors.Select(e => e.Code).ToHashSet();
        Assert.Contains("option_invalid", codes);
        Assert.Contains("tooth_invalid", codes);
        Assert.Contains("attachment_unavailable", codes);
    }

    [Fact]
    public void Conditional_operators_and_cross_field_rules_are_safe_and_deterministic()
    {
        var schema = BaseSchema();
        schema.Sections[0].Fields.Add(new PrescriptionFieldSchema
        {
            Key = "rush_reason", Type = PrescriptionFieldTypes.Text, Labels = L("Rush reason"),
            RequiredWhen = new PrescriptionCondition
            {
                Combinator = "and",
                Children =
                [
                    new PrescriptionCondition { Field = "teeth", Operator = PrescriptionOperators.Exists },
                    new PrescriptionCondition { Field = "patient_ref", Operator = PrescriptionOperators.EqualsOp, Value = "P-RUSH" }
                ]
            }
        });
        schema.Rules.Add(new PrescriptionFieldRuleSchema
        {
            Key = "shade_requires_note", When = new PrescriptionCondition { Field = "shade", Operator = PrescriptionOperators.Exists },
            RequiredFields = ["notes"], Message = L("Notes are required when a shade is selected.")
        });
        var item = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var values = new Dictionary<string, JsonElement>
        {
            ["patient_ref"] = J("P-RUSH"), ["product"] = J(item.ToString()),
            ["teeth"] = J(new[] { "16" }), ["shade"] = J("VITA_CLASSICAL:A2")
        };
        var result = PrescriptionValueValidator.Validate(schema, values, Snapshot(), null);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.FieldKey == "rush_reason" && e.Code == "field_required");
        Assert.Contains(result.Errors, e => e.FieldKey == "notes" && e.Code == "rule_required");
    }

    [Fact]
    public void Schema_diff_reports_field_type_required_and_removal_compatibility()
    {
        var from = BaseSchema();
        var to = BaseSchema();
        to.Sections[0].Fields.RemoveAll(f => f.Binding == PrescriptionBindings.Material);
        to.Sections[0].Fields.First(f => f.Key == "notes").Type = PrescriptionFieldTypes.Text;
        to.Sections[0].Fields.First(f => f.Key == "patient_ref").Required = false;
        var diff = PrescriptionSchemaDiff.Compare(from, to, 1, 2);
        Assert.Contains("material", diff.RemovedFields);
        Assert.Contains(diff.ChangedFields, c => c.FieldKey == "notes" && c.Kind == "type_changed");
        Assert.Contains(diff.Compatibility, c => c.Code == "historical_values_unmapped" && c.FieldKey == "material");
        Assert.Contains(diff.Compatibility, c => c.Code == "type_changed" && c.FieldKey == "notes");
    }
}
