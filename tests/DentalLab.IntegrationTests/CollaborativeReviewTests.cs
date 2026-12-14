// MP17 acceptance: exact-version pinning, surface anchors, threads, assignment,
// lifecycle, presence, newer-version detection, and tenant/participant isolation.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Comparison;
using DentalLab.Application.Crm;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Reviews;
using DentalLab.Application.Studio;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Studio;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class CollaborativeReviewTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";

    private static (ServiceProvider Root, TestMailBox Mail) New()
    {
        var root = TestServices.Build(new TestOptions());
        return (root, root.GetRequiredService<TestMailBox>());
    }

    private static async Task<Guid> SignupAsync(ServiceProvider root, TestMailBox mail, string user)
    {
        using var scope = root.CreateScope();
        var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
        var created = await auth.RegisterAsync(user, $"{user}@lab.test", Pw);
        Assert.True(created.IsSuccess);
        await auth.RequestEmailConfirmationAsync($"{user}@lab.test",
            (id, token) => mail.SendEmailConfirmAsync($"{user}@lab.test", id, token));
        Assert.True((await auth.ConfirmEmailAsync(created.Value, mail.GetToken("confirm", $"{user}@lab.test"))).IsSuccess);
        return created.Value;
    }

    private static async Task<MembershipContext> CtxAsync(ServiceProvider root, Guid userId, Guid orgId)
    {
        using var scope = root.CreateScope();
        var ms = scope.ServiceProvider.GetRequiredService<IMembershipStore>();
        var m = (await ms.FindActiveAsync(userId, orgId))!;
        return new MembershipContext(m.UserId, m.MembershipId, m.OrgId, m.BranchId,
            await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
    }

    private static async Task<(Guid OrgId, Guid CaseId, Guid AssetId, MembershipContext Owner, MembershipContext Member)>
        SeedAsync(ServiceProvider root, TestMailBox mail, string tag)
    {
        var ownerId = await SignupAsync(root, mail, $"rv{tag}owner");
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var orgId = (await sp.GetRequiredService<OrganizationService>().CreateAsync(ownerId, $"Review {tag}", "UTC")).Value;
        var owner = await CtxAsync(root, ownerId, orgId);
        var roles = sp.GetRequiredService<RoleService>();
        var reviewerRole = await roles.CreateAsync(owner, $"Reviewer-{tag}",
            ["users.read", "notifications.read", "cases.read", "design.review", "assets.read", "assets.download"]);
        Assert.True(reviewerRole.IsSuccess, reviewerRole.Error?.ToString());
        Assert.True((await sp.GetRequiredService<MembershipService>().InviteAsync(owner,
            $"rv{tag}member@lab.test", [reviewerRole.Value])).IsSuccess);
        Assert.True((await sp.GetRequiredService<MembershipService>().AcceptAsync(
            mail.GetToken("invite", $"rv{tag}member@lab.test"), $"rv{tag}member", Pw)).IsSuccess);
        var memberUserId = (await sp.GetRequiredService<IUserAccounts>().FindByNameAsync($"rv{tag}member"))!.UserId;
        var member = await CtxAsync(root, memberUserId, orgId);

        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(owner, $"Review Clinic {tag}", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(owner, $"RV-{tag}", "Crown", "Crown", "unit", 10m, "USD", null);
        var kase = await sp.GetRequiredService<CaseService>().CreateAsync(owner, clinic.Value, null,
            $"RV-{tag}", "Normal", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(kase.IsSuccess, kase.Error?.ToString());
        var bytes = System.Text.Encoding.UTF8.GetBytes(Quad(0));
        using var stream = new MemoryStream(bytes);
        var asset = await sp.GetRequiredService<DigitalAssetService>().UploadAsync(
            owner, "review.stl", "model/stl", bytes.Length, stream, kase.Value.CaseId);
        Assert.True(asset.IsSuccess, asset.Error?.ToString());
        return (orgId, kase.Value.CaseId, asset.Value.AssetId, owner, member);
    }

    private static string Quad(double z) => $"""
        solid quad
        facet normal 0 0 1
        outer loop
        vertex 0 0 {z}
        vertex 10 0 {z}
        vertex 10 10 {z}
        endloop
        endfacet
        facet normal 0 0 1
        outer loop
        vertex 0 0 {z}
        vertex 10 10 {z}
        vertex 0 10 {z}
        endloop
        endfacet
        endsolid quad
        """;

    private static ReviewAnchorInput Anchor(Guid assetId, double x, double y, double z) =>
        new(assetId, 1, string.Empty, x, y, z);

    private static ReviewAnchorInput SurfaceAnchor(Guid assetId) =>
        new(assetId, 1, string.Empty, 2, 2, 0);

    [Fact]
    public async Task Session_pins_version_and_full_thread_lifecycle_persists()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var seed = await SeedAsync(root, mail, "a");
        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<ReviewService>();

        var created = await svc.CreateSessionAsync(seed.Owner, seed.CaseId,
            new CreateReviewSessionInput(seed.AssetId, "Occlusal review", "Check contacts", null,
                [seed.Member.MembershipId]));
        Assert.True(created.IsSuccess, created.Error?.ToString());
        var sessionId = created.Value.SessionId;
        Assert.Equal(1, created.Value.AssetVersion);

        var notifications = await scope.ServiceProvider.GetRequiredService<NotificationService>()
            .ListAsync(seed.Member, "design", null, null, null, 1, 50);
        Assert.True(notifications.IsSuccess, notifications.Error?.ToString());
        Assert.Contains(notifications.Value.Items,
            n => n.EventType == NotificationEvents.ReviewSessionInvited && n.CaseId == seed.CaseId);

        var joined = await svc.JoinSessionAsync(seed.Member, sessionId);
        Assert.True(joined.IsSuccess, joined.Error?.ToString());
        Assert.Equal("Joined", joined.Value.Participants.Single(p => p.MembershipId == seed.Member.MembershipId).Status);

        var asset = (await scope.ServiceProvider.GetRequiredService<DentalLab.Application.Files.Ports.IAssetStore>()
            .GetAsync(seed.AssetId))!;
        var anchor = SurfaceAnchor(seed.AssetId) with { Sha256 = asset.Sha256 };
        var item = await svc.CreateItemAsync(seed.Member, sessionId, new CreateReviewItemInput(
            "Concern", "Contact looks tight", "Please inspect the mesial contact.", "11",
            anchor, null, null, null, null, seed.Owner.MembershipId));
        Assert.True(item.IsSuccess, item.Error?.ToString());
        var itemId = item.Value.Item.ItemId;
        Assert.NotNull(item.Value.Item.Anchor);
        Assert.Equal(0d, item.Value.Item.Anchor!.SurfaceDistance, 6);
        Assert.Equal(seed.Owner.MembershipId, item.Value.Item.AssigneeMembershipId);

        var comment = await svc.AddCommentAsync(seed.Owner, sessionId, itemId,
            new CreateReviewCommentInput("Agreed, I will adjust the contact.", null));
        Assert.True(comment.IsSuccess, comment.Error?.ToString());
        var reply = await svc.AddCommentAsync(seed.Member, sessionId, itemId,
            new CreateReviewCommentInput("Thanks, please re-check after the change.", comment.Value.CommentId));
        Assert.True(reply.IsSuccess, reply.Error?.ToString());

        var reopened = await svc.AssignAsync(seed.Owner, sessionId, itemId,
            new AssignReviewItemInput(seed.Member.MembershipId, "Second look"));
        Assert.True(reopened.IsSuccess, reopened.Error?.ToString());
        Assert.Equal(seed.Member.MembershipId, reopened.Value.AssignedToMembershipId);

        var resolveMissingNote = await svc.ChangeStatusAsync(seed.Owner, sessionId, itemId,
            new ChangeReviewItemStatusInput("Resolved", null));
        Assert.Equal("validation", resolveMissingNote.Error!.Code);

        var resolved = await svc.ChangeStatusAsync(seed.Owner, sessionId, itemId,
            new ChangeReviewItemStatusInput("Resolved", "Contact corrected in the revised design."));
        Assert.True(resolved.IsSuccess, resolved.Error?.ToString());
        Assert.Equal("Resolved", resolved.Value.Item.Status);

        var closed = await svc.CloseSessionAsync(seed.Owner, sessionId);
        Assert.True(closed.IsSuccess, closed.Error?.ToString());
        Assert.Equal("Closed", closed.Value.Status);

        var reopenedSession = await svc.ReopenSessionAsync(seed.Owner, sessionId);
        Assert.True(reopenedSession.IsSuccess, reopenedSession.Error?.ToString());
        Assert.Equal("Open", reopenedSession.Value.Status);

        var loaded = await svc.GetItemAsync(seed.Member, sessionId, itemId);
        Assert.True(loaded.IsSuccess, loaded.Error?.ToString());
        Assert.Equal(2, loaded.Value.Comments.Count);
        Assert.True(loaded.Value.Assignments.Count >= 2);
    }

    [Fact]
    public async Task Suspended_org_blocks_review_writes_but_keeps_reads()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var seed = await SeedAsync(root, mail, "sus");
        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<ReviewService>();
        var created = await svc.CreateSessionAsync(seed.Owner, seed.CaseId,
            new CreateReviewSessionInput(seed.AssetId, "Suspended check", null, null, null));
        Assert.True(created.IsSuccess, created.Error?.ToString());

        using (var suspendScope = root.CreateScope())
        {
            var db = suspendScope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var org = await db.Organizations.IgnoreQueryFilters()
                .FirstAsync(o => o.OrgId == seed.OrgId);
            org.Status = OrgStatus.Suspended;
            await db.SaveChangesAsync();
        }

        using var after = root.CreateScope();
        var afterSvc = after.ServiceProvider.GetRequiredService<ReviewService>();
        var reads = await afterSvc.ListSessionsAsync(seed.Owner, seed.CaseId, null);
        Assert.True(reads.IsSuccess, reads.Error?.ToString());
        Assert.Contains(reads.Value, s => s.SessionId == created.Value.SessionId);

        var blocked = await afterSvc.CreateSessionAsync(seed.Owner, seed.CaseId,
            new CreateReviewSessionInput(seed.AssetId, "Blocked by suspension", null, null, null));
        Assert.Equal("forbidden", blocked.Error!.Code);
    }

    [Fact]
    public async Task Evidence_links_require_the_exact_pinned_measurement_and_comparison()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var seed = await SeedAsync(root, mail, "ev");
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;

        var v2Bytes = System.Text.Encoding.UTF8.GetBytes(Quad(1));
        using var v2Stream = new MemoryStream(v2Bytes);
        var v2 = await sp.GetRequiredService<DigitalAssetService>().UploadAsync(
            seed.Owner, "review-v2.stl", "model/stl", v2Bytes.Length, v2Stream,
            seed.CaseId, default, seed.AssetId);
        Assert.True(v2.IsSuccess, v2.Error?.ToString());

        var measurement = await sp.GetRequiredService<PrecisionMeasurementService>().CreateAsync(
            seed.Owner, seed.CaseId, new PrecisionMeasurementInput(
                MeasurementTypes.Distance, seed.AssetId, "Evidence span", null, "evidence-span", null,
                [new(0, 0, 0), new(10, 0, 0)]));
        Assert.True(measurement.IsSuccess, measurement.Error?.ToString());
        var wrongVersionMeasurement = await sp.GetRequiredService<PrecisionMeasurementService>().CreateAsync(
            seed.Owner, seed.CaseId, new PrecisionMeasurementInput(
                MeasurementTypes.Distance, v2.Value.AssetId, "Wrong version span", null, null, null,
                [new(0, 0, 1), new(10, 0, 1)]));
        Assert.True(wrongVersionMeasurement.IsSuccess, wrongVersionMeasurement.Error?.ToString());

        var comparison = await sp.GetRequiredService<ModelComparisonService>()
            .RunAsync(seed.Owner, v2.Value.AssetId, seed.AssetId);
        Assert.True(comparison.IsSuccess, comparison.Error?.ToString());

        var svc = sp.GetRequiredService<ReviewService>();
        var session = await svc.CreateSessionAsync(seed.Owner, seed.CaseId,
            new CreateReviewSessionInput(seed.AssetId, "Evidence review", null, null, null));
        Assert.True(session.IsSuccess, session.Error?.ToString());

        var item = await svc.CreateItemAsync(seed.Owner, session.Value.SessionId,
            new CreateReviewItemInput("Observation", "Linked evidence", "Check both records.",
                null, null, measurement.Value.MeasurementId, null, null,
                comparison.Value.ComparisonId, null));
        Assert.True(item.IsSuccess, item.Error?.ToString());
        Assert.Contains(item.Value.Evidence, e => e.Kind == "measurement" && e.Id == measurement.Value.MeasurementId);
        Assert.Contains(item.Value.Evidence, e => e.Kind == "comparison" && e.Id == comparison.Value.ComparisonId);

        var wrong = await svc.CreateItemAsync(seed.Owner, session.Value.SessionId,
            new CreateReviewItemInput("Observation", "Wrong version evidence", "Must be rejected.",
                null, null, wrongVersionMeasurement.Value.MeasurementId, null, null, null, null));
        Assert.Equal("validation", wrong.Error!.Code);

        var missing = await svc.CreateItemAsync(seed.Owner, session.Value.SessionId,
            new CreateReviewItemInput("Observation", "Missing evidence", "Must be rejected.",
                null, null, Guid.NewGuid(), null, null, null, null));
        Assert.Equal("validation", missing.Error!.Code);
    }

    [Fact]
    public async Task Off_surface_anchor_and_wrong_version_are_rejected()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var seed = await SeedAsync(root, mail, "b");
        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<ReviewService>();
        var asset = (await scope.ServiceProvider.GetRequiredService<DentalLab.Application.Files.Ports.IAssetStore>()
            .GetAsync(seed.AssetId))!;
        var session = await svc.CreateSessionAsync(seed.Owner, seed.CaseId,
            new CreateReviewSessionInput(seed.AssetId, "Anchor validation", null, null, null));
        Assert.True(session.IsSuccess);

        var off = await svc.CreateItemAsync(seed.Owner, session.Value.SessionId, new CreateReviewItemInput(
            "Observation", "Off-surface", null, null,
            new ReviewAnchorInput(seed.AssetId, 1, asset.Sha256, 5, 5, 5), null, null, null, null, null));
        Assert.Equal("validation", off.Error!.Code);

        var wrong = await svc.CreateItemAsync(seed.Owner, session.Value.SessionId, new CreateReviewItemInput(
            "Observation", "Wrong version", null, null,
            new ReviewAnchorInput(seed.AssetId, 2, asset.Sha256, 2, 2, 0), null, null, null, null, null));
        Assert.Equal("conflict", wrong.Error!.Code);
    }

    [Fact]
    public async Task Non_participant_removed_member_and_cross_org_are_denied()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var seed = await SeedAsync(root, mail, "c");
        var other = await SeedAsync(root, mail, "d");
        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<ReviewService>();
        var session = await svc.CreateSessionAsync(seed.Owner, seed.CaseId,
            new CreateReviewSessionInput(seed.AssetId, "Private review", null, null, [seed.Member.MembershipId]));
        Assert.True(session.IsSuccess);

        Assert.Equal("not-found", (await svc.GetSessionAsync(other.Owner, session.Value.SessionId)).Error!.Code);
        Assert.True((await svc.GetSessionAsync(seed.Owner, session.Value.SessionId)).IsSuccess);
        var removed = await svc.RemoveParticipantAsync(seed.Owner, session.Value.SessionId, seed.Member.MembershipId);
        Assert.True(removed.IsSuccess, removed.Error?.ToString());
        Assert.Equal("not-found", (await svc.GetSessionAsync(seed.Member, session.Value.SessionId)).Error!.Code);
    }

    [Fact]
    public async Task Presence_counts_multiple_tabs_and_newer_version_is_reported_without_unpinning()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var seed = await SeedAsync(root, mail, "e");
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var svc = sp.GetRequiredService<ReviewService>();
        var session = await svc.CreateSessionAsync(seed.Owner, seed.CaseId,
            new CreateReviewSessionInput(seed.AssetId, "Presence review", null, null, [seed.Member.MembershipId]));
        Assert.True(session.IsSuccess);
        Assert.True((await svc.JoinSessionAsync(seed.Member, session.Value.SessionId)).IsSuccess);

        var tabA = Guid.NewGuid();
        var tabB = Guid.NewGuid();
        var hbA = await svc.HeartbeatAsync(seed.Member, session.Value.SessionId, tabA);
        Assert.True(hbA.IsSuccess, hbA.Error?.ToString());
        var hbB = await svc.HeartbeatAsync(seed.Member, session.Value.SessionId, tabB);
        Assert.True(hbB.IsSuccess);
        var memberPresence = hbB.Value.Participants.Single(p => p.MembershipId == seed.Member.MembershipId);
        Assert.Equal(2, memberPresence.ConnectionCount);
        Assert.True(memberPresence.Online);

        Assert.True((await svc.LeavePresenceAsync(seed.Member, session.Value.SessionId, tabA)).IsSuccess);
        var afterOne = await svc.HeartbeatAsync(seed.Member, session.Value.SessionId, tabB);
        Assert.Equal(1, afterOne.Value.Participants.Single(p => p.MembershipId == seed.Member.MembershipId).ConnectionCount);

        var bytes = System.Text.Encoding.UTF8.GetBytes(Quad(2));
        using var stream = new MemoryStream(bytes);
        var v2 = await sp.GetRequiredService<DigitalAssetService>().UploadAsync(
            seed.Owner, "review-v2.stl", "model/stl", bytes.Length, stream, seed.CaseId, default, seed.AssetId);
        Assert.True(v2.IsSuccess, v2.Error?.ToString());

        var loaded = await svc.GetSessionAsync(seed.Owner, session.Value.SessionId);
        Assert.True(loaded.IsSuccess, loaded.Error?.ToString());
        Assert.Equal(seed.AssetId, loaded.Value.AssetId);
        Assert.Equal(1, loaded.Value.AssetVersion);
        Assert.NotNull(loaded.Value.NewerVersion);
        Assert.Equal(2, loaded.Value.NewerVersion!.Version);
        Assert.NotEqual(seed.AssetId, loaded.Value.NewerVersion.AssetId);
    }
}
