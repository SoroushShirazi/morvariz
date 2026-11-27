// Phase 35: acceptance-criteria evaluation tests. Values are test fixtures only.

using DentalLab.Application.Quality;

namespace DentalLab.UnitTests;

public sealed class InspectionCriteriaPolicyTests
{
    private static TemplateItem Numeric(string code = "dim",
        decimal? min = 1m, decimal? max = 10m, string unit = "mm",
        bool required = true, bool evidence = false, string? source = "TEST FIXTURE") =>
        new(code, "Dimension", evidence, "numeric", unit, min, max, null, "Fixture method",
            source, required);

    private static ObservationSnapshot Obs(string item, string value, string? unit = "mm",
        string? result = null, bool evidence = false) =>
        new(item, value, unit, result, evidence);

    [Fact]
    public void Boundary_values_are_inclusive()
    {
        var min = InspectionCriteriaPolicy.Evaluate([Numeric()], [Obs("dim", "1")]);
        var max = InspectionCriteriaPolicy.Evaluate([Numeric()], [Obs("dim", "10")]);
        Assert.False(min.HasFailure);
        Assert.False(min.HasBlockingProblem);
        Assert.False(max.HasFailure);
        Assert.False(max.HasBlockingProblem);
    }

    [Fact]
    public void Out_of_range_is_a_failure_not_a_missing_result()
    {
        var result = InspectionCriteriaPolicy.Evaluate([Numeric()], [Obs("dim", "10.01")]);
        Assert.True(result.HasFailure);
        Assert.Equal(CriterionStatus.Fail, Assert.Single(result.Criteria).Status);
    }

    [Fact]
    public void Incompatible_unit_is_blocking()
    {
        var result = InspectionCriteriaPolicy.Evaluate([Numeric()], [Obs("dim", "5", "cm")]);
        Assert.True(result.HasBlockingProblem);
        Assert.Equal(CriterionStatus.Invalid, Assert.Single(result.Criteria).Status);
    }

    [Fact]
    public void Missing_required_result_is_blocking()
    {
        var result = InspectionCriteriaPolicy.Evaluate([Numeric()], []);
        Assert.True(result.HasBlockingProblem);
        Assert.Equal(CriterionStatus.Missing, Assert.Single(result.Criteria).Status);
    }

    [Fact]
    public void Missing_optional_result_is_not_blocking()
    {
        var result = InspectionCriteriaPolicy.Evaluate([Numeric(required: false)], []);
        Assert.False(result.HasBlockingProblem);
        Assert.Equal(CriterionStatus.Skipped, Assert.Single(result.Criteria).Status);
    }

    [Fact]
    public void Categorical_value_must_be_allowed()
    {
        var item = new TemplateItem("shade", "Shade", false, "categorical",
            AllowedValues: ["A1", "A2"], Source: "TEST FIXTURE");
        var pass = InspectionCriteriaPolicy.Evaluate([item], [Obs("shade", "a2", null)]);
        var fail = InspectionCriteriaPolicy.Evaluate([item], [Obs("shade", "B3", null)]);
        Assert.False(pass.HasFailure);
        Assert.True(fail.HasFailure);
    }

    [Fact]
    public void Required_evidence_is_blocking()
    {
        var result = InspectionCriteriaPolicy.Evaluate(
            [Numeric(evidence: true)], [Obs("dim", "5")]);
        Assert.True(result.HasBlockingProblem);
        Assert.Contains(result.Blockers, b => b.Contains("requires evidence", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Persian_digits_are_normalized_for_numeric_evaluation()
    {
        var result = InspectionCriteriaPolicy.Evaluate(
            [Numeric()], [Obs("dim", "۵")]);
        Assert.False(result.HasBlockingProblem);
        Assert.False(result.HasFailure);
        Assert.Equal("۵", Assert.Single(result.Criteria).ObservedValue);
    }

    [Fact]
    public void Recorded_result_contradicting_a_numeric_value_is_blocking()
    {
        var result = InspectionCriteriaPolicy.Evaluate(
            [Numeric()], [Obs("dim", "5", result: "Fail")]);
        Assert.True(result.HasBlockingProblem);
        Assert.Equal(CriterionStatus.Invalid, Assert.Single(result.Criteria).Status);
    }
}
