// Delivery capability contract + the no-half-invitation rule.
// The installed production profile may have no email transport; the API must
// say so up front, and an invitation attempt must fail before any row is written.

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

/// <summary>Production flavor with no SMTP provider anywhere.</summary>
[Collection("database")]
public sealed class DeliveryCapabilityEndpointTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";

    private sealed class NoEmailFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = TestServices.TestConnectionString,
                ["Jwt:Issuer"] = "dentallab-test",
                ["Jwt:Audience"] = "dentallab-api-test",
                ["Jwt:SigningKey"] = "test-only-signing-key-min-32-chars-0123456789abcdef",
                ["Jwt:AccessMinutes"] = "15",
                ["Membership:InvitationTtlDays"] = "7",
                ["Otp:NationalCodePepper"] = "test-only-pepper-min-16-chars-0123456789abcdef",
                ["Otp:CodePepper"] = "test-only-otp-pepper-min-16-chars-0123456789",
            }));
        }
    }

    public DeliveryCapabilityEndpointTests(TestDatabase database)
    {
        _ = database;
    }

    [Fact]
    public async Task Capabilities_are_anonymous_and_report_missing_email_without_config()
    {
        await TestDatabaseSetup.ResetAsync();
        using var factory = new NoEmailFactory();
        using var client = factory.CreateClient();

        using var res = await client.GetAsync("/api/v1/delivery/capabilities");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        var email = body.GetProperty("email");
        Assert.False(email.GetProperty("available").GetBoolean());
        Assert.Equal("not-configured", email.GetProperty("reason").GetString());
        // SMS has its own capability block since the two channels are configured
        // independently; without a provider it must be unavailable too.
        var sms = body.GetProperty("sms");
        Assert.False(sms.GetProperty("available").GetBoolean());
        Assert.Equal("not-configured", sms.GetProperty("reason").GetString());
        // No host, credential or vendor key may ever be exposed.
        Assert.Equal(
            new[] { "email", "sms" },
            body.EnumerateObject().Select(p => p.Name).Order().ToArray());
        Assert.Equal(
            new[] { "available", "reason" },
            email.EnumerateObject().Select(p => p.Name).Order().ToArray());
    }

    [Fact]
    public async Task Invite_without_email_returns_typed_503_and_writes_no_invitation()
    {
        await TestDatabaseSetup.ResetAsync();
        var options = new TestOptions { DenyEmailDelivery = true };
        using var root = TestServices.Build(options);
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;

        var auth = sp.GetRequiredService<AuthService>();
        var created = await auth.RegisterAsync("denyowner", "denyowner@lab.test", Pw);
        Assert.True(created.IsSuccess, created.Error?.Code);

        var org = await sp.GetRequiredService<OrganizationService>()
            .CreateAsync(created.Value, "No Email Lab", "UTC");
        Assert.True(org.IsSuccess, org.Error?.Code);

        var stores = sp.GetRequiredService<IMembershipStore>();
        var member = await stores.FindActiveAsync(created.Value, org.Value);
        Assert.NotNull(member);
        var ctx = new MembershipContext(member!.UserId, member.MembershipId, member.OrgId,
            member.BranchId, await stores.IsOwnerAsync(member.MembershipId),
            await stores.GetPermissionsAsync(member.MembershipId), member.TokenVersion);

        var outcome = await sp.GetRequiredService<MembershipService>()
            .InviteAsync(ctx, "invitee@lab.test", []);

        Assert.True(outcome.IsFailure);
        Assert.Equal("dependency-unavailable", outcome.Error!.Code);
        // The gate runs before the invitation row and the delivery job: a retry
        // later (after SMTP is configured) is the first invitation ever written.
        Assert.Empty(await sp.GetRequiredService<IInvitationStore>()
            .ListPendingByOrgAsync(org.Value));
    }
}
