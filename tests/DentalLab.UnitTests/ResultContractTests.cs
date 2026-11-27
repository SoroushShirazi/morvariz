// Regression lock for Result<T>.OkOrNull: optional lookups (e.g. "clear the
// case branch") must succeed with no value instead of throwing. The previous
// code called Ok(null), which threw and surfaced as a 500 from the API.

using DentalLab.Domain.Common;

namespace DentalLab.UnitTests;

public sealed class ResultContractTests
{
    [Fact]
    public void Ok_rejects_null_because_a_value_is_required()
    {
        Assert.Throws<ArgumentNullException>(() => Result<string>.Ok(null!));
    }

    [Fact]
    public void OkOrNull_allows_an_absent_optional_value()
    {
        var result = Result<string?>.OkOrNull(null);

        Assert.True(result.IsSuccess);
        Assert.False(result.IsFailure);
        Assert.Null(result.Value);
    }

    [Fact]
    public void OkOrNull_still_carries_a_present_value()
    {
        var result = Result<string?>.OkOrNull("11");

        Assert.True(result.IsSuccess);
        Assert.Equal("11", result.Value);
    }

    [Fact]
    public void Fail_is_never_success_even_when_the_payload_type_is_nullable()
    {
        var result = Result<string?>.Fail(new Error("E_TEST", "boom"));

        Assert.True(result.IsFailure);
        Assert.Equal("E_TEST", result.Error!.Code);
    }
}
