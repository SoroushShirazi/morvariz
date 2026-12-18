// Module 07: pure engine tests for typed template validation, controlled
// measurement units/exact decimal comparisons, safe conditional rules and
// deterministic plan applicability.

using System.Text.Json;
using DentalLab.Application.Quality;
using DentalLab.Domain.Quality;

namespace DentalLab.UnitTests;

public sealed class AdvancedQualityEngineTests
{
    private static JsonElement Json(object value) =>
        JsonSerializer.SerializeToElement(value);

    private static QualityTemplateField Field(string code, string type, bool required = true,
        string criticality = "Major", string? unit = null, decimal? min = null, decimal? max = null,
        decimal? target = null, decimal? tolerance = null, bool? minInclusive = null,
        bool? maxInclusive = null, string? evidenceRule = null, string? failureCategory = null,
        bool allowConditional = false, bool allowNa = false, QualityConditionGroup? condition = null,
        IReadOnlyList<string>? options = null, int? precision = null) =>
        new("id-" + code, code, "Label " + code, type, required, Options: options, Unit: unit,
            Min: min, Max: max, Target: target, Tolerance: tolerance,
            MinInclusive: minInclusive, MaxInclusive: maxInclusive, Precision: precision,
            Criticality: criticality, FailureCategory: failureCategory, EvidenceRule: evidenceRule,
            AllowNa: allowNa, AllowConditional: allowConditional, Condition: condition);

    private static QualityTemplateSchema Schema(params QualityTemplateField[] fields) =>
        new([new QualityTemplateSection("sec", "Section", null, 0, fields)]);

    [Fact]
    public void Schema_validator_accepts_typed_fields_and_normalizes_codes()
    {
        var schema = Schema(
            Field("length", QualityFieldTypes.NumericMeasurement, unit: "mm", min: 9.5m, max: 10.5m,
                failureCategory: "DimensionalDeviation", precision: 3),
            Field("shade", QualityFieldTypes.SingleSelect, options: ["A1", "A2"]),
            Field("notes", QualityFieldTypes.LongText, required: false));
        var result = QualityTemplateSchemaValidator.ValidateAndNormalize(schema);
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal("mm", result.Value.Sections[0].Fields[0].Unit);
        Assert.Equal(QualityFieldTypes.NumericMeasurement, result.Value.Sections[0].Fields[0].Type);
    }

    [Fact]
    public void Schema_validator_rejects_duplicate_codes_unknown_conditions_and_invalid_measurements()
    {
        var duplicate = Schema(
            Field("same", QualityFieldTypes.ShortText),
            Field("same", QualityFieldTypes.LongText));
        var dupResult = QualityTemplateSchemaValidator.ValidateAndNormalize(duplicate);
        Assert.True(dupResult.IsFailure);
        Assert.Contains("Duplicate field code", dupResult.Error!.Message);

        var badCondition = Schema(
            Field("flag", QualityFieldTypes.Boolean),
            Field("detail", QualityFieldTypes.ShortText, condition: new QualityConditionGroup(
                "All", [new QualityConditionRule("missing", QualityRuleOperators.Equals, "true")])));
        Assert.True(QualityTemplateSchemaValidator.ValidateAndNormalize(badCondition).IsFailure);

        var selfCondition = Schema(Field("self", QualityFieldTypes.ShortText,
            condition: new QualityConditionGroup("Any",
                [new QualityConditionRule("self", QualityRuleOperators.IsNotEmpty)])));
        Assert.True(QualityTemplateSchemaValidator.ValidateAndNormalize(selfCondition).IsFailure);

        var noUnit = Schema(Field("m", QualityFieldTypes.NumericMeasurement, min: 1, max: 2));
        Assert.True(QualityTemplateSchemaValidator.ValidateAndNormalize(noUnit).IsFailure);

        var unknownUnit = Schema(Field("m", QualityFieldTypes.NumericMeasurement, unit: "banana", min: 1, max: 2));
        Assert.True(QualityTemplateSchemaValidator.ValidateAndNormalize(unknownUnit).IsFailure);

        var unknownSelectOptionDuplicate = Schema(
            Field("s", QualityFieldTypes.SingleSelect, options: ["A", "a"]));
        Assert.True(QualityTemplateSchemaValidator.ValidateAndNormalize(unknownSelectOptionDuplicate).IsFailure);

        var badEvidence = Schema(Field("x", QualityFieldTypes.File, evidenceRule: "OnSelectedResult"));
        Assert.True(QualityTemplateSchemaValidator.ValidateAndNormalize(badEvidence).IsFailure);
    }

    [Fact]
    public void Measurement_units_convert_exactly_and_reject_incompatible_dimensions()
    {
        Assert.True(QualityMeasurementUnits.TryParseDecimal("12.3456789012", out var exact, out _, out var error));
        Assert.Null(error);
        Assert.Equal(12.3456789012m, exact);

        Assert.False(QualityMeasurementUnits.TryParseDecimal("12.34567890123", out _, out _, out var tooPrecise));
        Assert.NotNull(tooPrecise);

        Assert.True(QualityMeasurementUnits.TryParseDecimal("1,5", out var commaDecimal, out _, out var commaError));
        Assert.Null(commaError);
        Assert.Equal(1.5m, commaDecimal);
        Assert.False(QualityMeasurementUnits.TryParseDecimal("1,234.56", out _, out _, out var groupedError));
        Assert.NotNull(groupedError);

        Assert.True(QualityMeasurementUnits.TryConvert(1.25m, "cm", "mm", out var mm, out var convError));
        Assert.Null(convError);
        Assert.Equal(12.5m, mm);

        Assert.True(QualityMeasurementUnits.TryConvert(1000m, "um", "mm", out var convertedUm, out _));
        Assert.Equal(1m, convertedUm);

        Assert.False(QualityMeasurementUnits.TryConvert(10m, "deg", "mm", out _, out var incompatible));
        Assert.Contains("Incompatible units", incompatible);
    }

    [Fact]
    public void Decision_engine_evaluates_measurement_with_unit_conversion_and_exact_bounds()
    {
        var schema = Schema(Field("margin", QualityFieldTypes.NumericMeasurement, unit: "mm",
            target: 10m, tolerance: 0.05m, minInclusive: true, maxInclusive: true,
            failureCategory: "DimensionalDeviation"));
        var pass = QualityDecisionEngine.Evaluate(schema,
            new Dictionary<string, JsonElement>
            {
                ["margin"] = Json(new { value = "1.005", unit = "cm" })
            }, null, false, false, false);
        Assert.Equal(QualityInspectionDecisions.Pass, pass.Outcome);
        var field = Assert.Single(pass.Fields);
        Assert.Equal(10.05m, field.NormalizedValue);
        Assert.Equal("mm", field.NormalizedUnit);

        var fail = QualityDecisionEngine.Evaluate(schema,
            new Dictionary<string, JsonElement>
            {
                ["margin"] = Json(new { value = "1.006", unit = "cm" })
            }, null, false, false, false);
        Assert.Equal(QualityInspectionDecisions.Fail, fail.Outcome);
        Assert.Contains("margin", fail.FailedFields);
    }

    [Fact]
    public void Decision_engine_respects_exclusive_bounds()
    {
        var schema = Schema(Field("length", QualityFieldTypes.Decimal,
            min: 10m, max: 20m, minInclusive: false, maxInclusive: false));
        var atMin = QualityDecisionEngine.Evaluate(schema,
            new Dictionary<string, JsonElement> { ["length"] = Json("10") }, null, false, false, false);
        Assert.Equal(QualityInspectionDecisions.Fail, atMin.Outcome);

        var inside = QualityDecisionEngine.Evaluate(schema,
            new Dictionary<string, JsonElement> { ["length"] = Json("10.0001") }, null, false, false, false);
        Assert.Equal(QualityInspectionDecisions.Pass, inside.Outcome);

        var atMax = QualityDecisionEngine.Evaluate(schema,
            new Dictionary<string, JsonElement> { ["length"] = Json("20") }, null, false, false, false);
        Assert.Equal(QualityInspectionDecisions.Fail, atMax.Outcome);
    }

    [Fact]
    public void Decision_engine_treats_optional_noncritical_failure_as_warning_and_critical_failure_as_fail()
    {
        var optionalFailureSchema = Schema(
            Field("optional", QualityFieldTypes.PassFail, required: false, criticality: "Minor"),
            Field("required", QualityFieldTypes.PassFail, required: true, criticality: "Critical"));
        var optionalResult = QualityDecisionEngine.Evaluate(optionalFailureSchema,
            new Dictionary<string, JsonElement>
            {
                ["optional"] = Json("Fail"),
                ["required"] = Json("Pass")
            }, null, false, false, false);
        Assert.Equal(QualityInspectionDecisions.Pass, optionalResult.Outcome);
        Assert.Empty(optionalResult.FailedFields);
        Assert.NotEmpty(optionalResult.Warnings);

        var criticalResult = QualityDecisionEngine.Evaluate(optionalFailureSchema,
            new Dictionary<string, JsonElement>
            {
                ["optional"] = Json("Pass"),
                ["required"] = Json("Fail")
            }, null, false, false, true);
        Assert.Equal(QualityInspectionDecisions.Fail, criticalResult.Outcome);
        Assert.True(criticalResult.HasCriticalFailure);
    }

    [Fact]
    public void Decision_engine_marks_missing_required_result_and_missing_evidence_incomplete()
    {
        var schema = Schema(
            Field("check", QualityFieldTypes.PassFailNA, evidenceRule: QualityEvidenceRules.Always,
                failureCategory: "MissingEvidence", allowNa: true));
        var missing = QualityDecisionEngine.Evaluate(schema,
            new Dictionary<string, JsonElement>(), null, false, false, false);
        Assert.Equal(QualityInspectionDecisions.Incomplete, missing.Outcome);
        Assert.Contains("check", missing.MissingFields);

        var noEvidence = QualityDecisionEngine.Evaluate(schema,
            new Dictionary<string, JsonElement> { ["check"] = Json("Pass") },
            new Dictionary<string, int>(), false, false, false);
        Assert.Equal(QualityInspectionDecisions.Incomplete, noEvidence.Outcome);
        Assert.Contains("check", noEvidence.MissingEvidenceFields);

        var withEvidence = QualityDecisionEngine.Evaluate(schema,
            new Dictionary<string, JsonElement> { ["check"] = Json("NA") },
            new Dictionary<string, int> { ["check"] = 1 }, false, false, false);
        Assert.Equal(QualityInspectionDecisions.Pass, withEvidence.Outcome);
        Assert.Contains(withEvidence.Fields, f => f.Status == QualityDecisionEngine.FieldNotApplicable);
    }

    [Fact]
    public void Safe_conditional_fields_are_skipped_or_required_deterministically()
    {
        var schema = Schema(
            Field("hasDefect", QualityFieldTypes.PassFail),
            Field("defectDetail", QualityFieldTypes.ShortText, condition: new QualityConditionGroup(
                "All", [new QualityConditionRule("hasDefect", QualityRuleOperators.In, Values: ["Fail"])])));

        var notActive = QualityDecisionEngine.Evaluate(schema,
            new Dictionary<string, JsonElement> { ["hasDefect"] = Json("Pass") }, null, false, false, false);
        Assert.Equal(QualityInspectionDecisions.Pass, notActive.Outcome);
        Assert.Contains(notActive.Fields, f => f.FieldCode == "defectDetail" && f.Status == QualityDecisionEngine.FieldSkipped);

        var activeMissing = QualityDecisionEngine.Evaluate(schema,
            new Dictionary<string, JsonElement> { ["hasDefect"] = Json("Fail") }, null, false, false, false);
        Assert.Equal(QualityInspectionDecisions.Incomplete, activeMissing.Outcome);
        Assert.Contains("defectDetail", activeMissing.MissingFields);
        Assert.Contains("hasDefect", activeMissing.FailedFields);
    }

    [Fact]
    public void Decision_engine_requires_independent_review_when_configured()
    {
        var schema = Schema(Field("shape", QualityFieldTypes.PassFail));
        var result = QualityDecisionEngine.Evaluate(schema,
            new Dictionary<string, JsonElement> { ["shape"] = Json("Pass") }, null, true, false, false);
        Assert.Equal(QualityInspectionDecisions.RequiresReview, result.Outcome);
        Assert.True(result.ReviewRequired);
    }

    private static QualityPlanStageBindingView Stage(string code, Guid? templateVersionId = null,
        bool mandatory = true, bool requiresReview = false,
        string gate = QualityStageGateBehaviors.BeforeRelease) =>
        new(code, code, Guid.NewGuid(), Guid.NewGuid(), "T-" + code, "Template " + code,
            templateVersionId ?? Guid.NewGuid(), 1, mandatory, requiresReview, gate, false, null);

    private static QualityPlanRuleView Rule(string kind, string? value = null, Guid? id = null) =>
        new(Guid.NewGuid(), kind, value, id);

    private static QualityCaseContextView CaseContext(params string[] categories) =>
        new(Guid.NewGuid(), "CASE-1", "Accepted", Guid.NewGuid(), categories, ["Crown"], ["Zirconia"],
            ["Implant"], ["milling"], [Guid.NewGuid()], ["Mill"], DateTimeOffset.UtcNow);

    [Fact]
    public void Applicability_rules_of_same_kind_are_or_and_different_kinds_are_and()
    {
        var ctx = CaseContext("Crown");
        var plan = new QualityPlanCandidate(Guid.NewGuid(), "P1", "Plan 1", Guid.NewGuid(), 1, 10, true, false,
            [Stage("STAGE_A")],
            [
                Rule(QualityPlanRuleKinds.ProductCategory, "Crown"),
                Rule(QualityPlanRuleKinds.ProductCategory, "Bridge"),
                Rule(QualityPlanRuleKinds.Material, "Zirconia")
            ], [], null, null);
        var match = QualityPlanApplicabilityEngine.Evaluate(ctx, [plan], false, DateTimeOffset.UtcNow);
        Assert.Equal(ApplicabilityDecisions.Applicable, match.Decision);

        var noMaterial = new QualityPlanCandidate(Guid.NewGuid(), "P2", "Plan 2", Guid.NewGuid(), 1, 10, true, false,
            [Stage("STAGE_A")],
            [
                Rule(QualityPlanRuleKinds.ProductCategory, "Crown"),
                Rule(QualityPlanRuleKinds.Material, "Titanium")
            ], [], null, null);
        var noMatch = QualityPlanApplicabilityEngine.Evaluate(ctx, [noMaterial], false, DateTimeOffset.UtcNow);
        Assert.Equal(ApplicabilityDecisions.None, noMatch.Decision);
    }

    [Fact]
    public void Applicability_combines_multiple_mandatory_plans_and_detects_conflicts()
    {
        var ctx = CaseContext("Crown");
        var sharedTemplateVersion = Guid.NewGuid();
        var p1 = new QualityPlanCandidate(Guid.NewGuid(), "P1", "Plan 1", Guid.NewGuid(), 1, 10, true, false,
            [Stage("STAGE_A", sharedTemplateVersion)], [Rule(QualityPlanRuleKinds.ProductCategory, "Crown")],
            [], null, null);
        var p2 = new QualityPlanCandidate(Guid.NewGuid(), "P2", "Plan 2", Guid.NewGuid(), 1, 5, true, false,
            [Stage("STAGE_B", sharedTemplateVersion)], [Rule(QualityPlanRuleKinds.Material, "Zirconia")],
            [], null, null);
        var combined = QualityPlanApplicabilityEngine.Evaluate(ctx, [p1, p2], false, DateTimeOffset.UtcNow);
        Assert.Equal(ApplicabilityDecisions.Applicable, combined.Decision);
        Assert.Equal(2, combined.Plans.Count);

        var conflicting = new QualityPlanCandidate(Guid.NewGuid(), "P3", "Plan 3", Guid.NewGuid(), 1, 1, true, false,
            [Stage("STAGE_A", Guid.NewGuid())], [Rule(QualityPlanRuleKinds.Material, "Zirconia")],
            [], null, null);
        var conflict = QualityPlanApplicabilityEngine.Evaluate(ctx, [p1, conflicting], false, DateTimeOffset.UtcNow);
        Assert.Equal(ApplicabilityDecisions.Conflict, conflict.Decision);
        Assert.Contains(conflict.Conflicts, c => c.Code == "template-binding-conflict");
    }

    [Fact]
    public void Applicability_is_deterministic_by_priority_specificity_and_code_and_honors_effective_window()
    {
        var now = DateTimeOffset.UtcNow;
        var ctx = CaseContext("Crown");
        var lowPriority = new QualityPlanCandidate(Guid.NewGuid(), "A", "Low", Guid.NewGuid(), 1, 1, false, false,
            [Stage("STAGE_A")], [Rule(QualityPlanRuleKinds.Material, "Zirconia")], [], null, null);
        var highPriority = new QualityPlanCandidate(Guid.NewGuid(), "B", "High", Guid.NewGuid(), 1, 20, false, false,
            [Stage("STAGE_B")], [Rule(QualityPlanRuleKinds.ProductCategory, "Crown")], [], null, null);
        var chosen = QualityPlanApplicabilityEngine.Evaluate(ctx, [lowPriority, highPriority], false, now);
        Assert.Equal(ApplicabilityDecisions.Applicable, chosen.Decision);
        Assert.Equal("B", Assert.Single(chosen.Plans).Code);

        var expired = new QualityPlanCandidate(Guid.NewGuid(), "EXP", "Expired", Guid.NewGuid(), 1, 99, true, false,
            [Stage("STAGE_C")], [], [], null, now.AddMinutes(-1));
        var expiredEval = QualityPlanApplicabilityEngine.Evaluate(ctx, [expired], false, now);
        Assert.Equal(ApplicabilityDecisions.None, expiredEval.Decision);
    }

    [Fact]
    public void Require_published_plan_returns_missing_plan_when_none_applies()
    {
        var ctx = CaseContext("Crown");
        var missing = QualityPlanApplicabilityEngine.Evaluate(ctx, [], true, DateTimeOffset.UtcNow);
        Assert.Equal(ApplicabilityDecisions.MissingPlan, missing.Decision);
        var none = QualityPlanApplicabilityEngine.Evaluate(ctx, [], false, DateTimeOffset.UtcNow);
        Assert.Equal(ApplicabilityDecisions.None, none.Decision);
    }
}
