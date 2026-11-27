// M03: Result/Error semantics — the backbone of the error contract (ADR-0012).

using DentalLab.Domain.Common;

namespace DentalLab.UnitTests;

public sealed class ResultTests
{
    [Fact]
    public void Ok_carries_value_and_no_error()
    {
        var result = Result<int>.Ok(42);

        Assert.True(result.IsSuccess);
        Assert.False(result.IsFailure);
        Assert.Equal(42, result.Value);
        Assert.Null(result.Error);
    }

    [Fact]
    public void Fail_carries_error_and_no_value()
    {
        var result = Result<int>.Fail(Errors.Conflict("taken"));

        Assert.True(result.IsFailure);
        Assert.False(result.IsSuccess);
        Assert.Equal("conflict", result.Error.Code);
        var ex = Assert.Throws<InvalidOperationException>(() => result.Value);
        Assert.Contains("taken", ex.Message);
    }

    [Fact]
    public void Fail_rejects_null_error() =>
        Assert.Throws<ArgumentNullException>(() => Result<int>.Fail(null!));

    [Fact]
    public void NonGeneric_ok_and_fail()
    {
        Assert.True(Result.Ok().IsSuccess);
        var fail = Result.Fail(Errors.Unexpected());
        Assert.True(fail.IsFailure);
        Assert.Equal("unexpected", fail.Error.Code);
    }

    [Theory]
    [InlineData("validation")]
    [InlineData("not-found")]
    [InlineData("conflict")]
    [InlineData("dependency-unavailable")]
    [InlineData("unexpected")]
    public void Error_codes_are_stable_contract_strings(string code)
    {
        var error = code switch
        {
            "validation" => Errors.Validation("m"),
            "not-found" => Errors.NotFound("r", "1"),
            "conflict" => Errors.Conflict("m"),
            "dependency-unavailable" => Errors.DependencyUnavailable("d"),
            _ => Errors.Unexpected()
        };
        Assert.Equal(code, error.Code);
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
    }
}
