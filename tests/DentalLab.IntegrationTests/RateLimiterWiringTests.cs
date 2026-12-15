// Rate-limit wiring contract: proves the named limiter policies are actually attached
// to the multipart-ingress and highest per-request-cost endpoints. Metadata is only
// visible to the middleware when UseRouting selects the endpoint first (Program.cs),
// so a missing RequireRateLimiting here silently disables the brake. This asserts the
// endpoint METADATA; the 429 behavior itself is proven over real HTTP by RateLimitTests
// and M36OtpRateLimitTests. Mirrors M36OtpLoginTests.RateLimit_Policies_Are_Wired_Per_Endpoint.

using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class RateLimiterWiringTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private readonly ApiFactory _factory;

    // TestDatabase is intentionally unused: its construction migrates + resets the shared DB (side effect).
    public RateLimiterWiringTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    [Fact]
    public void Policy_Constants_Keep_Their_Wire_Values()
    {
        Assert.Equal("uploads", DentalLab.Api.RateLimiting.RateLimitPolicies.Uploads);
        Assert.Equal("expensive", DentalLab.Api.RateLimiting.RateLimitPolicies.Expensive);
    }

    [Theory]
    // uploads — multipart ingress (200 MB Kestrel cap).
    [InlineData("UploadDocument", "/api/v1/orgs/{orgId:guid}/documents", "uploads")]
    [InlineData("UploadBrandingLogo", "/api/v1/orgs/{orgId:guid}/branding/logos", "uploads")]
    [InlineData("UploadCatalogImport", "/api/v1/orgs/{orgId:guid}/imports/catalog", "uploads")]
    [InlineData("UploadAsset", "/api/v1/orgs/{orgId:guid}/files", "uploads")]
    [InlineData("PortalUploadFile", "/api/v1/portal/cases/{caseId:guid}/files", "uploads")]
    // expensive — report/import execution, LLM-backed assistance, exchange-package work.
    [InlineData("ExecuteImportJob", "/api/v1/imports/{id:guid}/execute", "expensive")]
    [InlineData("ExecuteReport", "/api/v1/orgs/{orgId:guid}/analytics/reports/{reportId:guid}/execute", "expensive")]
    [InlineData("ExportReport", "/api/v1/orgs/{orgId:guid}/analytics/reports/{reportId:guid}/export", "expensive")]
    [InlineData("GetAiWorkloadSummary", "/api/v1/orgs/{orgId:guid}/ai/workload-summary", "expensive")]
    [InlineData("GetAiCaseExplanation", "/api/v1/orgs/{orgId:guid}/ai/cases/{caseId:guid}/explanation", "expensive")]
    [InlineData("GetAiFailureExplanation", "/api/v1/orgs/{orgId:guid}/ai/failures", "expensive")]
    [InlineData("GetAiDiscussionSummary", "/api/v1/orgs/{orgId:guid}/ai/cases/{caseId:guid}/discussion-summary", "expensive")]
    [InlineData("GetAiQcExplanation", "/api/v1/orgs/{orgId:guid}/ai/cases/{caseId:guid}/qc-explanation", "expensive")]
    [InlineData("PostAiAutomationAdvice", "/api/v1/orgs/{orgId:guid}/ai/automation-advice", "expensive")]
    [InlineData("AskCopilot", "/api/v1/orgs/{orgId:guid}/copilot/ask", "expensive")]
    [InlineData("SearchKnowledgeAssistant", "/api/v1/orgs/{orgId:guid}/knowledge-assistant/search", "expensive")]
    [InlineData("AskKnowledgeAssistant", "/api/v1/orgs/{orgId:guid}/knowledge-assistant/ask", "expensive")]
    [InlineData("CompareKnowledgeRevisions", "/api/v1/orgs/{orgId:guid}/knowledge-assistant/compare", "expensive")]
    [InlineData("GenerateAutomationDraft", "/api/v1/orgs/{orgId:guid}/automations/ai/draft", "expensive")]
    [InlineData("CreateExportPackage", "/api/v1/orgs/{orgId:guid}/integration/packages/export", "expensive")]
    [InlineData("ValidateImportPackage", "/api/v1/orgs/{orgId:guid}/integration/packages/validate-import", "expensive")]
    // Pre-existing opt-in, kept as a regression pin (intake analysis is LLM-backed).
    [InlineData("AnalyzeIntake", "/api/v1/orgs/{orgId:guid}/intake/{caseId:guid}/analyze", "expensive")]
    public void Endpoint_Carries_Expected_Rate_Limit_Policy(
        string endpointName, string expectedRoute, string expectedPolicy)
    {
        var endpoint = NamedEndpoint(endpointName);
        Assert.Equal(expectedRoute, endpoint.RoutePattern.RawText);
        Assert.Equal(expectedPolicy, PolicyName(endpoint));
    }

    [Fact]
    public void Ordinary_Business_Read_Has_No_Rate_Limit_Policy()
    {
        // Business reads stay unthrottled: the policies are an abuse brake, not a quota.
        var endpoint = NamedEndpoint("ListDocuments");
        Assert.Equal("/api/v1/orgs/{orgId:guid}/documents", endpoint.RoutePattern.RawText);
        Assert.Null(PolicyName(endpoint));
    }

    private RouteEndpoint NamedEndpoint(string endpointName)
    {
        var source = _factory.Services.GetRequiredService<EndpointDataSource>();
        var matches = source.Endpoints.OfType<RouteEndpoint>()
            .Where(e => string.Equals(
                e.Metadata.GetMetadata<EndpointNameMetadata>()?.EndpointName,
                endpointName, StringComparison.Ordinal))
            .ToList();
        Assert.True(matches.Count == 1,
            $"Expected exactly one endpoint named '{endpointName}'; found {matches.Count}.");
        return matches[0];
    }

    private static string? PolicyName(RouteEndpoint endpoint) =>
        endpoint.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName;
}
