// G09-S3 acceptance: requests anchor to exact versions, lifecycle is
// Open → Resolved | Rejected and terminal (no reopen), new versions never
// auto-close requests, and cross-org/cross-case ids stay blind.
// Fresh scope per step (no EF tracker leakage between steps).

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Organization;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class DesignRevisionTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";

    private static readonly byte[] PngBytes =
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
        0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
        0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4,
        0x89, 0x00, 0x00, 0x00, 0x0A, 0x49, 0x44, 0x41,
        0x54, 0x78, 0x9C, 0x63, 0x00, 0x01, 0x00, 0x00,
        0x05, 0x00, 0x01, 0x0D, 0x0A, 0x2D, 0xB4, 0x00,
        0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE,
        0x42, 0x60, 0x82
    ];

    private static (ServiceProvider Root, TestMailBox Mail) New()
    {
        var root = TestServices.Build(new TestOptions());
        return (root, root.GetRequiredService<TestMailBox>());
    }

    private static async Task<Guid> SignupAsync(ServiceProvider root, TestMailBox mail, string user, string email)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var auth = sp.GetRequiredService<AuthService>();
        var created = await auth.RegisterAsync(user, email, Pw);
        Assert.True(created.IsSuccess);
        await auth.RequestEmailConfirmationAsync(email,
            (id, token) => mail.SendEmailConfirmAsync(email, id, token));
        Assert.True((await auth.ConfirmEmailAsync(created.Value, mail.GetToken("confirm", email))).IsSuccess);
        return created.Value;
    }

    private static async Task<Guid> CreateOrgAsync(ServiceProvider root, Guid userId, string name)
    {
        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<OrganizationService>().CreateAsync(userId, name, "UTC");
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    private static async Task<MembershipContext> CtxAsync(ServiceProvider root, Guid userId, Guid orgId)
    {
        using var scope = root.CreateScope();
        var ms = scope.ServiceProvider.GetRequiredService<IMembershipStore>();
        var m = await ms.FindActiveAsync(userId, orgId);
        Assert.NotNull(m);
        return new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
            await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
    }

    private static async Task<Guid> CreateCaseAsync(ServiceProvider root, MembershipContext ctx, string suffix)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var crm = sp.GetRequiredService<CrmService>();
        var catalog = sp.GetRequiredService<CatalogService>();
        var cases = sp.GetRequiredService<CaseService>();
        var clinic = await crm.CreateClinicAsync(ctx, $"Review Clinic {suffix}", null, null, null, null, null, true, null);
        var item = await catalog.CreateItemAsync(ctx, $"REV-{suffix}", "Crown", "Crown", "unit", 10m, "USD", null);
        var created = await cases.CreateAsync(ctx, clinic.Value, null, "P-1", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        return created.Value.CaseId;
    }

    private static byte[] Variant(byte xor)
    {
        var copy = (byte[])PngBytes.Clone();
        copy[^1] = (byte)(copy[^1] ^ xor);
        return copy;
    }

    private static async Task<Guid> UploadAsync(
        ServiceProvider root, MembershipContext ctx, Guid? caseId, byte[] bytes,
        Guid? supersedesAssetId = null)
    {
        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();
        using var content = new MemoryStream(bytes);
        var uploaded = await svc.UploadAsync(ctx, "review.png", "image/png", bytes.Length, content, caseId,
            supersedesAssetId: supersedesAssetId);
        Assert.True(uploaded.IsSuccess, uploaded.Error?.ToString());
        return uploaded.Value.AssetId;
    }

    [Fact]
    public async Task Requests_Anchor_Versions_And_Close_Terminally()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "revowner", "revowner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Review Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx, "s3a");
        var v1 = await UploadAsync(root, ctx, caseId, PngBytes);

        Guid req1, req2;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<DesignRevisionService>();
            var created = await svc.CreateAsync(ctx, caseId, v1, "Please re-check the margin on v1");
            Assert.True(created.IsSuccess, created.Error?.ToString());
            Assert.Equal(1, created.Value.AssetVersion);
            Assert.Equal("Open", created.Value.Status);
            req1 = created.Value.RequestId;
            var second = await svc.CreateAsync(ctx, caseId, v1, "Shade looks off as well");
            Assert.True(second.IsSuccess, second.Error?.ToString());
            req2 = second.Value.RequestId;

            Assert.True((await svc.ResolveAsync(ctx, caseId, req1, "Margin corrected and verified")).IsSuccess);
            // Terminal: no second close in either direction.
            Assert.Equal("conflict", (await svc.ResolveAsync(ctx, caseId, req1, "Again")).Error!.Code);
            Assert.Equal("conflict", (await svc.RejectAsync(ctx, caseId, req1, "Nope")).Error!.Code);
            Assert.True((await svc.RejectAsync(ctx, caseId, req2, "Shade is within tolerance")).IsSuccess);
            Assert.Equal("conflict", (await svc.ResolveAsync(ctx, caseId, req2, "Changed mind")).Error!.Code);
        }

        // A resubmitted version never auto-closes the resolved request history,
        // and open requests survive it unchanged.
        var v2 = await UploadAsync(root, ctx, caseId, Variant(0xFF), supersedesAssetId: v1);
        Guid req3;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<DesignRevisionService>();
            var created = await svc.CreateAsync(ctx, caseId, v2, "Confirm the new version");
            Assert.True(created.IsSuccess, created.Error?.ToString());
            Assert.Equal(2, created.Value.AssetVersion);
            req3 = created.Value.RequestId;
            var listed = await svc.ListAsync(ctx, caseId);
            Assert.Equal(3, listed.Value.Count);
            Assert.Equal("Resolved", listed.Value.Single(r => r.RequestId == req1).Status);
            Assert.Equal("Rejected", listed.Value.Single(r => r.RequestId == req2).Status);
            Assert.Equal("Open", listed.Value.Single(r => r.RequestId == req3).Status);
            Assert.NotNull(listed.Value.Single(r => r.RequestId == req1).ResolvedAtUtc);
        }

        using (var scope = root.CreateScope())
        {
            var events = await scope.ServiceProvider.GetRequiredService<CaseService>().ListEventsAsync(ctx, caseId);
            Assert.Contains(events.Value, e => e.Action == "case.review-requested");
            Assert.Contains(events.Value, e => e.Action == "case.review-resolved");
            Assert.Contains(events.Value, e => e.Action == "case.review-rejected");
        }
    }

    [Fact]
    public async Task Vague_Unlinked_And_Foreign_Requests_Are_Rejected()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "revneg", "revneg@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Review Neg Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx, "s3b");
        var otherCase = await CreateCaseAsync(root, ctx, "s3c");
        var linked = await UploadAsync(root, ctx, caseId, PngBytes);
        var loose = await UploadAsync(root, ctx, null, Variant(0xFF));

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<DesignRevisionService>();
            Assert.Equal("validation", (await svc.CreateAsync(ctx, caseId, Guid.Empty, "Fix it")).Error!.Code);
            Assert.Equal("validation", (await svc.CreateAsync(ctx, caseId, linked, "  ")).Error!.Code);
            Assert.Equal("validation", (await svc.CreateAsync(ctx, caseId, loose, "Fix it")).Error!.Code);
            Assert.Equal("not-found", (await svc.CreateAsync(ctx, Guid.NewGuid(), linked, "Fix it")).Error!.Code);
            Assert.Equal("not-found", (await svc.ResolveAsync(ctx, caseId, Guid.NewGuid(), "Done well")).Error!.Code);
            // Unknown request ids stay blind even with a short note (existence first).
            Assert.Equal("not-found", (await svc.ResolveAsync(ctx, caseId, Guid.NewGuid(), "ok")).Error!.Code);
        }

        Guid req;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<DesignRevisionService>();
            var created = await svc.CreateAsync(ctx, caseId, linked, "Please fix the margin");
            Assert.True(created.IsSuccess, created.Error?.ToString());
            req = created.Value.RequestId;
            // Another case's request id is blind here; closing needs a real note.
            Assert.Equal("not-found", (await svc.ResolveAsync(ctx, otherCase, req, "Done well")).Error!.Code);
            Assert.Equal("validation", (await svc.ResolveAsync(ctx, caseId, req, "ok")).Error!.Code);
            Assert.True((await svc.ResolveAsync(ctx, caseId, req, "Fixed and verified")).IsSuccess);
        }

        var userB = await SignupAsync(root, mail, "revnegb", "revnegb@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Review Neg B");
        var ctxB = await CtxAsync(root, userB, orgB);
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<DesignRevisionService>();
            Assert.Equal("not-found", (await svc.CreateAsync(ctxB, caseId, linked, "Fix it")).Error!.Code);
            Assert.Equal("not-found", (await svc.ListAsync(ctxB, caseId)).Error!.Code);
            Assert.Equal("not-found", (await svc.ResolveAsync(ctxB, caseId, req, "Done well")).Error!.Code);
        }

        var limited = ctx with { IsOwner = false, Permissions = ["cases.read"] };
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<DesignRevisionService>();
            Assert.True((await svc.ListAsync(limited, caseId)).IsSuccess);
            Assert.Equal("forbidden", (await svc.CreateAsync(limited, caseId, linked, "Fix it")).Error!.Code);
            Assert.Equal("forbidden", (await svc.ResolveAsync(limited, caseId, req, "Done well")).Error!.Code);
            Assert.Equal("forbidden", (await svc.RejectAsync(limited, caseId, req, "Nope nope")).Error!.Code);
        }
    }
}
