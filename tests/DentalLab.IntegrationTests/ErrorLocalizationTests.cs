// Error-localization proof: every problem+json title follows the documented precedence
// (explicit ?locale=/X-Locale > Accept-Language > en fallback), the stable `code` never
// changes, and validation failures carry structured per-field `errors`. Served by
// WebApplicationFactory against the real pipeline (no mocks).

using System.Net;
using System.Net.Http.Json;
using DentalLab.Api.Errors;
using DentalLab.Api.Localization;
using Microsoft.AspNetCore.Http;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class ErrorLocalizationTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private readonly ApiFactory _factory;

    public ErrorLocalizationTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private HttpClient Client => _factory.CreateClient();

    private static async Task<System.Text.Json.JsonElement> ProblemAsync(HttpResponseMessage response)
    {
        Assert.Contains("application/problem+json",
            response.Content.Headers.ContentType?.ToString() ?? string.Empty);
        return await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
    }

    [Theory]
    [InlineData("fa", "منبع یافت نشد.")]
    [InlineData("en", "Resource not found.")]
    [InlineData("ar", "المورد غير موجود.")]
    [InlineData("de", "Ressource nicht gefunden.")]
    public async Task Unknown_route_title_matches_accept_language(string lang, string expectedTitle)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/does-not-exist");
        request.Headers.Add("Accept-Language", lang);
        using var response = await Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await ProblemAsync(response);
        Assert.Equal("not-found", body.GetProperty("code").GetString());
        Assert.Equal(expectedTitle, body.GetProperty("title").GetString());
        Assert.Equal(lang, body.GetProperty("locale").GetString());
        Assert.True(body.TryGetProperty("correlationId", out _));
        // No internals ever leak into the contract.
        Assert.False(body.TryGetProperty("stackTrace", out _));
        Assert.False(body.TryGetProperty("exception", out _));
    }

    [Fact]
    public async Task Unsupported_locale_falls_back_to_english()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/does-not-exist");
        request.Headers.Add("Accept-Language", "xx-YY");
        using var response = await Client.SendAsync(request);

        var body = await ProblemAsync(response);
        Assert.Equal("Resource not found.", body.GetProperty("title").GetString());
        Assert.Equal("en", body.GetProperty("locale").GetString());
    }

    [Fact]
    public async Task Explicit_locale_wins_over_accept_language()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/does-not-exist?locale=de");
        request.Headers.Add("Accept-Language", "fa");
        using var response = await Client.SendAsync(request);

        var body = await ProblemAsync(response);
        Assert.Equal("Ressource nicht gefunden.", body.GetProperty("title").GetString());
        Assert.Equal("de", body.GetProperty("locale").GetString());
    }

    [Fact]
    public async Task Validation_failure_is_localized_with_field_errors()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/register");
        request.Headers.Add("Accept-Language", "fa-IR, fa;q=0.9");
        request.Content = JsonContent.Create(new { userName = "", email = "not-an-email", password = "x" });
        using var response = await Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var body = await ProblemAsync(response);
        Assert.Equal("validation", body.GetProperty("code").GetString());
        Assert.Equal("اعتبارسنجی ناموفق بود.", body.GetProperty("title").GetString());
        Assert.Equal("fa", body.GetProperty("locale").GetString());
        Assert.True(body.TryGetProperty("errors", out var errors));
        Assert.Equal(System.Text.Json.JsonValueKind.Object, errors.ValueKind);
    }

    [Theory]
    [InlineData("?locale=ar", "ar")]
    [InlineData("?locale=xx", "en")]
    [InlineData("", "en")]
    public void Locale_resolution_precedence_is_explicit(string query, string expected)
    {
        var context = new DefaultHttpContext();
        context.Request.QueryString = new QueryString(query);
        if (query == string.Empty)
            context.Request.Headers["Accept-Language"] = "fr-FR, fr;q=0.8";

        Assert.Equal(expected, ApiLocales.Resolve(context.Request));
    }

    [Fact]
    public void Unknown_code_shares_unexpected_title_in_requested_locale()
    {
        Assert.Equal("خطای غیرمنتظره‌ای رخ داد.", ErrorTitles.For("no-such-code", "fa"));
        Assert.Equal("Ein unerwarteter Fehler ist aufgetreten.", ErrorTitles.For("no-such-code", "de"));
    }

    private static readonly string[] AllCodes =
    [
        "validation", "not-found", "conflict", "authentication.failed", "authentication.locked",
        "auth.reset-token-invalid", "auth.confirm-token-invalid", "email-not-confirmed",
        "forbidden", "dependency-unavailable", "rate-limited", "unexpected"
    ];

    [Fact]
    public void Every_problem_code_has_a_title_in_every_supported_locale()
    {
        foreach (var code in AllCodes)
        {
            var english = ErrorTitles.For(code, "en");
            Assert.False(string.IsNullOrWhiteSpace(english), $"{code} en");
            foreach (var locale in ApiLocales.Supported)
            {
                var title = ErrorTitles.For(code, locale);
                Assert.False(string.IsNullOrWhiteSpace(title), $"{code} {locale}");
                Assert.NotEqual(code, title); // never the raw machine code alone
                if (locale != "en")
                    Assert.NotEqual(english, title); // truly translated, not an English leak
            }
        }
    }

    [Theory]
    [InlineData("validation", 422)]
    [InlineData("not-found", 404)]
    [InlineData("conflict", 409)]
    [InlineData("authentication.failed", 401)]
    [InlineData("authentication.locked", 423)]
    [InlineData("auth.reset-token-invalid", 422)]
    [InlineData("auth.confirm-token-invalid", 422)]
    [InlineData("email-not-confirmed", 403)]
    [InlineData("forbidden", 403)]
    [InlineData("dependency-unavailable", 503)]
    [InlineData("rate-limited", 429)]
    [InlineData("unexpected", 500)]
    public void Status_mapping_and_localized_titles_are_stable(string code, int expectedStatus)
    {
        Assert.Equal(expectedStatus, ProblemFactory.StatusOf(code));
        foreach (var locale in ApiLocales.Supported)
        {
            var (status, title) = ProblemFactory.Map(new DentalLab.Domain.Common.Error(code, "safe detail"), locale);
            Assert.Equal(expectedStatus, status);
            Assert.Equal(ErrorTitles.For(code, locale), title);
        }
    }

    [Theory]
    [InlineData("fa")]
    [InlineData("en")]
    [InlineData("ar")]
    [InlineData("de")]
    public async Task Invalid_credentials_title_matches_selected_language(string lang)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login");
        request.Headers.Add("Accept-Language", lang);
        request.Content = JsonContent.Create(new { userOrEmail = $"ghost-{Guid.NewGuid():N}@lab.test", password = "WrongPass1!" });
        using var response = await Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var body = await ProblemAsync(response);
        Assert.Equal("authentication.failed", body.GetProperty("code").GetString());
        Assert.Equal(ErrorTitles.For("authentication.failed", lang), body.GetProperty("title").GetString());
        Assert.Equal(lang, body.GetProperty("locale").GetString());
        // Detail is the authored safe diagnostic, never the localized title only.
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("detail").GetString()));
    }

    [Theory]
    [InlineData("fa")]
    [InlineData("en")]
    [InlineData("ar")]
    [InlineData("de")]
    public async Task Conflict_title_matches_selected_language(string lang)
    {
        var email = $"matrix-{Guid.NewGuid():N}@lab.test";
        var payload = new { userName = $"mx{Guid.NewGuid():N}"[..12], email, password = "Str0ngPassw0rd!" };
        using (var first = await Client.PostAsJsonAsync("/api/v1/auth/register", payload))
            Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/register");
        request.Headers.Add("Accept-Language", lang);
        request.Content = JsonContent.Create(new { userName = payload.userName + "x", email, password = payload.password });
        using var response = await Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await ProblemAsync(response);
        Assert.Equal("conflict", body.GetProperty("code").GetString());
        Assert.Equal(ErrorTitles.For("conflict", lang), body.GetProperty("title").GetString());
    }

    [Theory]
    [InlineData("fa")]
    [InlineData("en")]
    [InlineData("ar")]
    [InlineData("de")]
    public async Task Validation_title_and_fields_are_localized(string lang)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/register");
        request.Headers.Add("Accept-Language", lang);
        request.Content = JsonContent.Create(new { userName = "", email = "not-an-email", password = "x" });
        using var response = await Client.SendAsync(request);

        var body = await ProblemAsync(response);
        Assert.Equal("validation", body.GetProperty("code").GetString());
        Assert.Equal(ErrorTitles.For("validation", lang), body.GetProperty("title").GetString());
        Assert.True(body.TryGetProperty("errors", out var errors));
        Assert.Equal(System.Text.Json.JsonValueKind.Object, errors.ValueKind);
    }
}
