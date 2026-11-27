// M03: problem+json status mapping proof — every catalogued code maps to its HTTP status
// by EXECUTING the real IResult (not by asserting on a helper's return value).

using DentalLab.Api.Errors;
using DentalLab.Domain.Common;
using Microsoft.AspNetCore.Http;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class ProblemFactoryTests : IClassFixture<TestDatabase>
{
    [Theory]
    [InlineData("validation", 422)]
    [InlineData("not-found", 404)]
    [InlineData("conflict", 409)]
    [InlineData("authentication.failed", 401)]
    [InlineData("forbidden", 403)]
    [InlineData("rate-limited", 429)]
    [InlineData("dependency-unavailable", 503)]
    [InlineData("unexpected", 500)]
    [InlineData("anything-unknown", 500)]
    public async Task Each_code_maps_to_its_status_with_problem_json(string code, int status)
    {
        var error = new Error(code, "message");
        var result = ProblemFactory.ToResult(error, Guid.NewGuid());

        var context = new DefaultHttpContext
        {
            RequestServices = TestServices.Build()
        };
        context.Response.Body = new MemoryStream();
        await result.ExecuteAsync(context);

        Assert.Equal(status, context.Response.StatusCode);
        Assert.Contains("application/problem+json", context.Response.ContentType ?? string.Empty);
    }
}
