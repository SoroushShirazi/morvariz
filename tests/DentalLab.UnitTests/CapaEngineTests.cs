using System.Text.Json;
using DentalLab.Application.Capa;
using DentalLab.Domain.Capa;

namespace DentalLab.UnitTests;

public sealed class CapaEngineTests
{
    private static CapaRiskModelConfigurationView MatrixConfig() => new(
        [
            new RiskDimensionView("severity", "Severity",
            [
                new("Minor", "Minor", 1), new("Moderate", "Moderate", 2),
                new("Major", "Major", 3), new("Critical", "Critical", 4)
            ]),
            new RiskDimensionView("likelihood", "Likelihood",
            [
                new("Rare", "Rare", 1), new("Unlikely", "Unlikely", 2),
                new("Possible", "Possible", 3), new("Likely", "Likely", 4)
            ])
        ],
        [new("Low", 1m, 4m), new("Moderate", 5m, 8m), new("High", 9m, 12m), new("Critical", 13m, 16m)]);

    [Fact]
    public void Qualitative_risk_uses_configured_category_without_numeric_score()
    {
        var config = new CapaRiskModelConfigurationView(
            [new RiskDimensionView("category", "Risk classification",
                [new("Low", "Low", 1), new("Moderate", "Moderate", 2), new("High", "High", 3), new("Critical", "Critical", 4)])],
            []);
        Assert.True(CapaRiskEngine.ValidateConfiguration(CapaRiskMethods.Qualitative, config).IsSuccess);
        var eval = CapaRiskEngine.Evaluate(CapaRiskMethods.Qualitative, config,
            new Dictionary<string, string> { ["category"] = "High" });
        Assert.True(eval.Valid);
        Assert.Null(eval.Score);
        Assert.Equal(CapaRiskCategories.High, eval.Category);
        Assert.Contains("no numeric score", eval.Explanation, StringComparison.OrdinalIgnoreCase);
        var invalid = CapaRiskEngine.Evaluate(CapaRiskMethods.Qualitative, config,
            new Dictionary<string, string> { ["category"] = "Extreme" });
        Assert.False(invalid.Valid);
    }

    [Fact]
    public void Risk_matrix_multiplies_configured_ordinals_and_maps_thresholds()
    {
        var config = MatrixConfig();
        Assert.True(CapaRiskEngine.ValidateConfiguration(CapaRiskMethods.RiskMatrix, config).IsSuccess);
        var eval = CapaRiskEngine.Evaluate(CapaRiskMethods.RiskMatrix, config,
            new Dictionary<string, string> { ["severity"] = "Major", ["likelihood"] = "Likely" });
        Assert.True(eval.Valid);
        Assert.Equal(12m, eval.Score);
        Assert.Equal(CapaRiskCategories.High, eval.Category);
        var critical = CapaRiskEngine.Evaluate(CapaRiskMethods.RiskMatrix, config,
            new Dictionary<string, string> { ["severity"] = "Critical", ["likelihood"] = "Likely" });
        Assert.Equal(16m, critical.Score);
        Assert.Equal(CapaRiskCategories.Critical, critical.Category);
    }

    [Fact]
    public void Risk_model_validation_rejects_overlapping_thresholds_and_wrong_dimension_counts()
    {
        var overlapping = MatrixConfig() with
        {
            Thresholds = [new("Low", 1m, 6m), new("Moderate", 5m, 8m), new("High", 9m, 12m), new("Critical", 13m, 16m)]
        };
        Assert.True(CapaRiskEngine.ValidateConfiguration(CapaRiskMethods.RiskMatrix, overlapping).IsFailure);
        var wrongCount = MatrixConfig() with { Dimensions = [MatrixConfig().Dimensions[0]] };
        Assert.True(CapaRiskEngine.ValidateConfiguration(CapaRiskMethods.RiskMatrix, wrongCount).IsFailure);
        var gap = MatrixConfig() with { Thresholds = [new("Low", 1m, 2m)] };
        var eval = CapaRiskEngine.Evaluate(CapaRiskMethods.RiskMatrix, gap,
            new Dictionary<string, string> { ["severity"] = "Major", ["likelihood"] = "Likely" });
        Assert.False(eval.Valid);
        Assert.Contains("threshold", eval.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Three_factor_risk_model_validates_inputs_and_calculates()
    {
        var config = new CapaRiskModelConfigurationView(
            [
                new RiskDimensionView("severity", "Severity", [new("Low", "Low", 1), new("High", "High", 3)]),
                new RiskDimensionView("occurrence", "Occurrence", [new("Rare", "Rare", 1), new("Frequent", "Frequent", 4)]),
                new RiskDimensionView("detectability", "Detectability", [new("Easy", "Easy", 1), new("Hard", "Hard", 2)])
            ],
            [new("Low", 1m, 8m), new("Moderate", 9m, 24m), new("High", 25m, 40m), new("Critical", 41m, 64m)]);
        Assert.True(CapaRiskEngine.ValidateConfiguration(CapaRiskMethods.ThreeFactor, config).IsSuccess);
        var eval = CapaRiskEngine.Evaluate(CapaRiskMethods.ThreeFactor, config,
            new Dictionary<string, string> { ["severity"] = "High", ["occurrence"] = "Frequent", ["detectability"] = "Hard" });
        Assert.True(eval.Valid);
        Assert.Equal(24m, eval.Score);
        Assert.Equal(CapaRiskCategories.Moderate, eval.Category);
        var missing = CapaRiskEngine.Evaluate(CapaRiskMethods.ThreeFactor, config,
            new Dictionary<string, string> { ["severity"] = "High", ["occurrence"] = "Frequent" });
        Assert.False(missing.Valid);
    }

    private static CapaCriterionView Criterion(string code, decimal target, string comparison = "LessThanOrEqual", int? minSample = null) =>
        new(code, "Recurrence count", 3m, target, comparison, "count", "Quality NCR records", minSample);

    private static CapaEffectivenessEvaluation Evaluate(
        IReadOnlyList<CapaCriterionView> criteria, IReadOnlyList<CapaMeasurementInput> measurements,
        DateOnly start, DateOnly end, DateOnly checkStart, DateOnly checkEnd, int? sample = null,
        bool evidence = true, bool requireEvidence = true) =>
        CapaEffectivenessEngine.Evaluate(criteria, start, end, null, measurements, sample, evidence,
            requireEvidence, checkStart, checkEnd);

    [Fact]
    public void Effectiveness_requires_all_criteria_sample_observation_period_and_evidence()
    {
        var today = new DateOnly(2026, 12, 18);
        var criteria = new[] { Criterion("recurrence", 0m, "Equals", 2), Criterion("rework-rate", 5m, "LessThanOrEqual", 2) };
        var measurements = new[]
        {
            new CapaMeasurementInput("recurrence", 0m, 2, "Quality NCR records", null),
            new CapaMeasurementInput("rework-rate", 4m, 2, "Rework tasks", null)
        };
        var effective = Evaluate(criteria, measurements, today.AddDays(-10), today, today.AddDays(-10), today);
        Assert.True(effective.Valid);
        Assert.Equal(CapaEffectivenessResults.Effective, effective.Result);
        Assert.All(effective.Rows, r => Assert.True(r.Met));

        var shortPeriod = Evaluate(criteria, measurements, today.AddDays(-10), today, today.AddDays(-10), today.AddDays(-1));
        Assert.Equal(CapaEffectivenessResults.MonitoringIncomplete, shortPeriod.Result);

        var noEvidence = Evaluate(criteria, measurements, today.AddDays(-10), today, today.AddDays(-10), today, evidence: false);
        Assert.Equal(CapaEffectivenessResults.InsufficientEvidence, noEvidence.Result);

        var lowSample = Evaluate(criteria,
            [new CapaMeasurementInput("recurrence", 0m, 1, "Quality NCR records", null),
             new CapaMeasurementInput("rework-rate", 4m, 1, "Rework tasks", null)],
            today.AddDays(-10), today, today.AddDays(-10), today, sample: 1);
        Assert.Equal(CapaEffectivenessResults.InsufficientEvidence, lowSample.Result);

        var failed = Evaluate(criteria,
            [new CapaMeasurementInput("recurrence", 2m, 3, "Quality NCR records", null),
             new CapaMeasurementInput("rework-rate", 4m, 3, "Rework tasks", null)],
            today.AddDays(-10), today, today.AddDays(-10), today);
        Assert.Equal(CapaEffectivenessResults.PartiallyEffective, failed.Result);

        var notEffective = Evaluate(criteria,
            [new CapaMeasurementInput("recurrence", 2m, 3, "Quality NCR records", null),
             new CapaMeasurementInput("rework-rate", 9m, 3, "Rework tasks", null)],
            today.AddDays(-10), today, today.AddDays(-10), today);
        Assert.Equal(CapaEffectivenessResults.NotEffective, notEffective.Result);
    }

    [Fact]
    public void Effectiveness_handles_missing_measurements_missing_target_and_comparisons()
    {
        var today = new DateOnly(2026, 12, 18);
        var criteria = new[] { Criterion("a", 5m, "GreaterThanOrEqual") };
        var missing = Evaluate(criteria, [], today.AddDays(-5), today, today.AddDays(-5), today);
        Assert.Equal(CapaEffectivenessResults.InsufficientEvidence, missing.Result);
        var targetMissing = Evaluate(new[] { Criterion("a", 5m) with { TargetValue = null } },
            [new("a", 5m, 1, "src", null)], today.AddDays(-5), today, today.AddDays(-5), today);
        Assert.Equal(CapaEffectivenessResults.InsufficientEvidence, targetMissing.Result);
        Assert.True(CapaEffectivenessEngine.TryCompare(5m, "GreaterThanOrEqual", 5m));
        Assert.False(CapaEffectivenessEngine.TryCompare(5m, "GreaterThan", 5m));
        Assert.True(CapaEffectivenessEngine.TryCompare(4m, "LessThan", 5m));
        Assert.True(CapaEffectivenessEngine.TryCompare(5m, "Equals", 5m));
        var badPeriod = Evaluate(criteria, [new("a", 5m, 1, "src", null)], today, today.AddDays(1), today, today.AddDays(-1));
        Assert.False(badPeriod.Valid);
        var noCriteria = Evaluate([], [], today, today, today, today);
        Assert.Equal(CapaEffectivenessResults.RequiresAdditionalReview, noCriteria.Result);
    }

    private static JsonElement Json(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    [Fact]
    public void Five_whys_allows_branching_and_arbitrary_depth_but_validates_parent_order()
    {
        var evidence = Guid.NewGuid();
        var chain = Guid.NewGuid();
        var step1 = Guid.NewGuid();
        var step2 = Guid.NewGuid();
        var step3 = Guid.NewGuid();
        var valid = Json($$"""
        {"chains":[{"chainId":"{{chain}}","title":"Margin failure","steps":[
          {"stepId":"{{step1}}","question":"Why did margin fail?","answer":"Tool offset drifted","evidenceIds":["{{evidence}}"]},
          {"stepId":"{{step2}}","parentStepId":"{{step1}}","question":"Why did offset drift?","answer":"Calibration was overdue"},
          {"stepId":"{{step3}}","parentStepId":"{{step1}}","question":"Why was calibration overdue?","answer":"Interval not configured"}
        ]}]}
        """);
        Assert.True(CapaRcaValidation.Validate(CapaRcaMethods.FiveWhys, valid, new HashSet<Guid> { evidence }).IsSuccess);

        var outOfOrder = Json($$"""
        {"chains":[{"chainId":"{{chain}}","title":"Margin failure","steps":[
          {"stepId":"{{step2}}","parentStepId":"{{step1}}","question":"Why?","answer":"Because"},
          {"stepId":"{{step1}}","question":"Why?","answer":"Because"}
        ]}]}
        """);
        Assert.True(CapaRcaValidation.Validate(CapaRcaMethods.FiveWhys, outOfOrder, new HashSet<Guid>()).IsFailure);

        var unknownEvidence = Json($$"""
        {"chains":[{"chainId":"{{chain}}","title":"Margin failure","steps":[
          {"stepId":"{{step1}}","question":"Why?","answer":"Because","evidenceIds":["{{Guid.NewGuid()}}"]}
        ]}]}
        """);
        Assert.True(CapaRcaValidation.Validate(CapaRcaMethods.FiveWhys, unknownEvidence, new HashSet<Guid> { evidence }).IsFailure);
    }

    [Fact]
    public void Fishbone_accepts_custom_categories_and_rejects_unknown_validation_state()
    {
        var cat = Guid.NewGuid();
        var cause = Guid.NewGuid();
        var sub = Guid.NewGuid();
        var valid = Json($$"""
        {"categories":[{"categoryId":"{{cat}}","name":"Digital workflow","causes":[
          {"causeId":"{{cause}}","description":"CAM nesting library outdated","validationState":"Hypothesis",
           "subCauses":[{"subCauseId":"{{sub}}","description":"No change-control step for library","validationState":"Supported"}]}
        ]}]}
        """);
        Assert.True(CapaRcaValidation.Validate(CapaRcaMethods.Fishbone, valid, new HashSet<Guid>()).IsSuccess);
        var bad = Json($$"""
        {"categories":[{"categoryId":"{{cat}}","name":"Digital workflow","causes":[
          {"causeId":"{{cause}}","description":"Cause","validationState":"DefinitelyProven"}
        ]}]}
        """);
        Assert.True(CapaRcaValidation.Validate(CapaRcaMethods.Fishbone, bad, new HashSet<Guid>()).IsFailure);
    }

    [Fact]
    public void Fault_tree_rejects_cycles_unknown_edges_and_disconnected_nodes()
    {
        var top = Guid.NewGuid(); var mid = Guid.NewGuid(); var basic = Guid.NewGuid(); var stray = Guid.NewGuid();
        string Build(Guid t, Guid m, Guid b, string topGate, string midGate, string edges) => $$"""
        {"nodes":[
          {"nodeId":"{{t}}","label":"Top event","nodeType":"TopEvent","gate":"{{topGate}}"},
          {"nodeId":"{{m}}","label":"Intermediate","nodeType":"Intermediate","gate":"{{midGate}}"},
          {"nodeId":"{{b}}","label":"Basic event","nodeType":"BasicEvent","gate":"None"}
        ],"edges":{{edges}}}
        """;
        var valid = Json(Build(top, mid, basic, "None", "And",
            $$"""[{"fromNodeId":"{{mid}}","toNodeId":"{{top}}"},{"fromNodeId":"{{basic}}","toNodeId":"{{mid}}"}]"""));
        Assert.True(CapaRcaValidation.Validate(CapaRcaMethods.FaultTree, valid, new HashSet<Guid>()).IsSuccess);
        var cycle = Json(Build(top, mid, basic, "None", "And",
            $$"""[{"fromNodeId":"{{mid}}","toNodeId":"{{top}}"},{"fromNodeId":"{{basic}}","toNodeId":"{{mid}}"},{"fromNodeId":"{{top}}","toNodeId":"{{basic}}"}]"""));
        Assert.True(CapaRcaValidation.Validate(CapaRcaMethods.FaultTree, cycle, new HashSet<Guid>()).IsFailure);
        var unknownEdge = Json(Build(top, mid, basic, "None", "Or",
            $$"""[{"fromNodeId":"{{Guid.NewGuid()}}","toNodeId":"{{top}}"}]"""));
        Assert.True(CapaRcaValidation.Validate(CapaRcaMethods.FaultTree, unknownEdge, new HashSet<Guid>()).IsFailure);
        var disconnected = Json(Build(top, mid, stray, "None", "And",
            $$"""[{"fromNodeId":"{{mid}}","toNodeId":"{{top}}"}]"""));
        Assert.True(CapaRcaValidation.Validate(CapaRcaMethods.FaultTree, disconnected, new HashSet<Guid>()).IsFailure);
        var badTopGate = Json(Build(top, mid, basic, "And", "And",
            $$"""[{"fromNodeId":"{{mid}}","toNodeId":"{{top}}"}]"""));
        Assert.True(CapaRcaValidation.Validate(CapaRcaMethods.FaultTree, badTopGate, new HashSet<Guid>()).IsFailure);
    }

    [Fact]
    public void Cause_effect_mapping_validates_kinds_relationships_and_evidence()
    {
        var link = Guid.NewGuid(); var ev = Guid.NewGuid();
        var valid = Json($$"""
        {"links":[{"linkId":"{{link}}","fromKind":"ProcessDeviation","fromRef":"Zirconia sinter hold time",
          "toKind":"Defect","toRef":"Margin chipping","relationship":"ContributesTo","evidenceIds":["{{ev}}"],"notes":"Observed on three cases"}]}
        """);
        Assert.True(CapaRcaValidation.Validate(CapaRcaMethods.CauseEffectMapping, valid, new HashSet<Guid> { ev }).IsSuccess);
        var invalid = Json($$"""
        {"links":[{"linkId":"{{link}}","fromKind":"RandomOpinion","fromRef":"A","toKind":"Defect","toRef":"B","relationship":"Proves"}]}
        """);
        Assert.True(CapaRcaValidation.Validate(CapaRcaMethods.CauseEffectMapping, invalid, new HashSet<Guid>()).IsFailure);
    }
}
