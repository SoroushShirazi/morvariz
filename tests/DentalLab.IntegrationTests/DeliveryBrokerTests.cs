// Delivery broker acceptance: the REAL durable path (DbDeliveryQueue +
// JobRunner + handlers), never the inline test shortcut.
// - enqueue → runner → provider capture → Done + redacted payload + Sent log
// - priority: Critical drains before Bulk (BatchSize=1 runner)
// - expired intents never reach a provider; status reads Expired
// - poison payloads retry, then dead-letter; status reads Failed
// - status endpoint exposes the state machine without PII
// - in-app delivery fans out to a Notification row (idempotent by DedupeKey)

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Application.Delivery;
using DentalLab.Application.Queue;
using DentalLab.Domain.Common;
using DentalLab.Infrastructure.Delivery;
using DentalLab.Infrastructure.Outbox;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Persistence.Entities;
using DentalLab.Infrastructure.Processing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class DeliveryBrokerTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private readonly ApiFactory _factory;

    public DeliveryBrokerTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private sealed class TestClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = now;
    }

    private static DbDeliveryQueue RealQueue(OperationsDbContext db, IClock clock) =>
        new(new DbJobQueue(db, clock, Options.Create(new JobQueueOptions())),
            db,
            new EfDeliveryMessageStore(db, clock),
            new EfDeliverySuppressionStore(db, clock),
            clock);

    /// <summary>Real durable enqueue in tests: the queue only stages the row
    /// (CommitImmediately=false by broker contract); the test commits it like
    /// the production services do through their unit of work.</summary>
    private static async Task<Guid> RealEnqueueAsync(
        OperationsDbContext db, IClock clock, DeliveryRequest request, Guid tenantId)
    {
        var queued = await RealQueue(db, clock).EnqueueAsync(
            request, tenantId, request.MessageId.ToString("N"));
        Assert.True(queued.IsSuccess);
        await db.SaveChangesAsync();
        return queued.Value;
    }

    private static JobRunner CustomRunner(ApiFactory factory, IClock clock, int maxAttempts, int batchSize = 50) =>
        new(factory.Services.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new JobQueueOptions
            {
                PollIntervalSeconds = 60,
                BatchSize = batchSize,
                MaxAttempts = maxAttempts,
                MaxDelayMinutes = 1
            }),
            clock,
            NullLogger<JobRunner>.Instance);

    private static DeliveryRequest OtpSms(Guid messageId, string mobile, DateTimeOffset? expiresAt = null) =>
        new(messageId, DeliveryChannel.Sms, DeliveryPriority.Critical, DeliveryTemplate.OtpSms, "fa",
            mobile, JsonSerializer.Serialize(new { to = mobile, code = "123456" }), expiresAt);

    private async Task DriveAsync()
    {
        var runner = _factory.Services.GetRequiredService<JobRunner>();
        await runner.RunDueBatchAsync(CancellationToken.None);
    }

    private async Task<DeliveryStatusView?> FreshStatusAsync(Guid messageId)
    {
        // Status must be read from a fresh scope: the arranging scope tracks
        // the pre-dispatch row and would shadow the runner's newer state.
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IDeliveryStatusReader>()
            .GetByMessageIdAsync(messageId);
    }

    [Fact]
    public async Task SmsOtp_FullLoop_CapturesCode_RedactsPayload_LogsSent()
    {
        await TestDatabaseSetup.ResetAsync();
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<OperationsDbContext>();
        var clock = sp.GetRequiredService<IClock>();
        var messageId = Guid.NewGuid();
        const string mobile = "+989120000010";

        var queued = await RealEnqueueAsync(db, clock,
            OtpSms(messageId, mobile, clock.UtcNow.AddMinutes(5)),
            Guid.Empty);

        // Secret present while queued (needed for the send itself).
        var before = await db.JobQueueItems.IgnoreQueryFilters().SingleAsync(j => j.Id == queued);
        Assert.Contains("123456", before.PayloadJson);

        await DriveAsync();

        // Provider got the code through the real worker.
        Assert.Equal("123456", _factory.Sms.LastCodeFor(mobile));
        // Terminal row: Done + redacted (no secret at rest anymore). AsNoTracking:
        // this scope already tracked the row pre-dispatch; the runner (own
        // scope) moved it since.
        var after = await db.JobQueueItems.IgnoreQueryFilters().AsNoTracking().SingleAsync(j => j.Id == queued);
        Assert.Equal(JobState.Done, after.State);
        Assert.Equal("{}", after.PayloadJson);
        // Status: Sent, and the response carries no address or code.
        var status = await FreshStatusAsync(messageId);
        Assert.NotNull(status);
        Assert.Equal(DeliveryState.Sent, status.State);
        Assert.Equal(DeliveryChannel.Sms, status.Channel);
        Assert.Equal("file", status.Provider);
        Assert.NotNull(status.UpdatedAtUtc);
    }

    [Fact]
    public async Task Priority_Critical_Drains_Before_Bulk()
    {
        await TestDatabaseSetup.ResetAsync();
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<OperationsDbContext>();
        var clock = sp.GetRequiredService<IClock>();
        // Enqueue bulk FIRST so creation order cannot explain the outcome.
        var bulkId = Guid.NewGuid();
        var criticalId = Guid.NewGuid();
        await RealEnqueueAsync(db, clock, new DeliveryRequest(bulkId, DeliveryChannel.Sms, DeliveryPriority.Bulk,
                DeliveryTemplate.OtpSms, "fa", "+989120000011",
                JsonSerializer.Serialize(new { to = "+989120000011", code = "111111" }), null),
            Guid.Empty);
        await RealEnqueueAsync(db, clock,
            OtpSms(criticalId, "+989120000012", null),
            Guid.Empty);

        var runner = CustomRunner(_factory, clock, maxAttempts: 3, batchSize: 1);
        Assert.Equal(1, await runner.RunDueBatchAsync(CancellationToken.None));
        // Exactly one delivery happened: the critical one.
        Assert.Equal("123456", _factory.Sms.LastCodeFor("+989120000012"));
        Assert.Null(_factory.Sms.LastCodeFor("+989120000011"));
        Assert.Equal(1, await runner.RunDueBatchAsync(CancellationToken.None));
        Assert.Equal("111111", _factory.Sms.LastCodeFor("+989120000011"));
    }

    [Fact]
    public async Task Expired_Intent_Never_Reaches_Provider_Status_Expired()
    {
        await TestDatabaseSetup.ResetAsync();
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<OperationsDbContext>();
        var clock = sp.GetRequiredService<IClock>();
        var messageId = Guid.NewGuid();
        const string mobile = "+989120000013";
        var queued = await RealEnqueueAsync(db, clock,
            OtpSms(messageId, mobile, clock.UtcNow.AddMinutes(-1)),
            Guid.Empty);

        await DriveAsync();

        Assert.Null(_factory.Sms.LastCodeFor(mobile));
        var status = await FreshStatusAsync(messageId);
        Assert.NotNull(status);
        Assert.Equal(DeliveryState.Expired, status.State);
        Assert.Equal("expired", status.FailureCode);
        var row = await db.JobQueueItems.IgnoreQueryFilters().AsNoTracking().SingleAsync(j => j.Id == queued);
        Assert.Equal(JobState.Done, row.State);
        Assert.Equal("{}", row.PayloadJson);
    }

    [Fact]
    public async Task Poison_Payload_Retries_Then_DeadLetters_Status_Failed()
    {
        await TestDatabaseSetup.ResetAsync();
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<OperationsDbContext>();
        var clock = new TestClock(DateTimeOffset.UtcNow);
        // Unknown template: dispatcher fails → handler throws → retry path.
        var messageId = Guid.NewGuid();
        var queued = await RealEnqueueAsync(db, clock, new DeliveryRequest(
            messageId, DeliveryChannel.Email, DeliveryPriority.Normal, "no-such-template", "fa",
            "poison@lab.test", JsonSerializer.Serialize(new { to = "poison@lab.test" }), null),
            Guid.Empty);
        // Dead-letter after 2 attempts: MaxAttempts lives on the ROW (set at
        // enqueue from queue options), so pin it here white-box.
        var pinned = await db.JobQueueItems.IgnoreQueryFilters().SingleAsync(j => j.Id == queued);
        pinned.MaxAttempts = 2;
        await db.SaveChangesAsync();

        var runner = CustomRunner(_factory, clock, maxAttempts: 2);
        Assert.Equal(0, await runner.RunDueBatchAsync(CancellationToken.None)); // attempt 1 fails
        clock.UtcNow = clock.UtcNow.AddMinutes(2); // pass the backoff window
        Assert.Equal(0, await runner.RunDueBatchAsync(CancellationToken.None)); // attempt 2 → dead letter

        var row = await db.JobQueueItems.IgnoreQueryFilters().AsNoTracking().SingleAsync(j => j.Id == queued);
        Assert.Equal(JobState.DeadLetter, row.State);
        Assert.Equal(2, row.Attempts);
        Assert.Equal("{}", row.PayloadJson); // redacted even on the poison path
        var status = await FreshStatusAsync(messageId);
        Assert.NotNull(status);
        Assert.Equal(DeliveryState.Failed, status.State);
        Assert.False(string.IsNullOrWhiteSpace(status.FailureCode));
        Assert.DoesNotContain("poison", status.FailureCode!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("no-such-template", status.FailureCode!, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(status.FailureCode, row.LastError); // stable code, not raw text
    }

    [Fact]
    public async Task StatusEndpoint_UnknownId_404_KnownId_NoPii()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = _factory.CreateClient();
        var missing = await client.GetAsync($"/api/v1/deliveries/{Guid.NewGuid():N}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<OperationsDbContext>();
        var clock = sp.GetRequiredService<IClock>();
        var messageId = Guid.NewGuid();
        const string email = "status-probe@lab.test";
        var queued = await RealEnqueueAsync(db, clock, new DeliveryRequest(
            messageId, DeliveryChannel.Email, DeliveryPriority.Normal, DeliveryTemplate.OtpEmail, "fa",
            email, JsonSerializer.Serialize(new { to = email, code = "654321" }),
            clock.UtcNow.AddMinutes(5)), Guid.Empty);
        await DriveAsync();

        var res = await client.GetAsync($"/api/v1/deliveries/{messageId:N}");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("sent", body.GetProperty("state").GetString());
        Assert.Equal("email", body.GetProperty("channel").GetString());
        var raw = body.GetRawText();
        Assert.DoesNotContain("654321", raw);
        Assert.DoesNotContain(email, raw);
    }

    [Fact]
    public async Task InApp_Fans_Out_To_Notification_Inbox_Idempotently()
    {
        await TestDatabaseSetup.ResetAsync();
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<OperationsDbContext>();
        var clock = sp.GetRequiredService<IClock>();
        var orgId = Guid.NewGuid();
        var recipient = Guid.NewGuid();
        var actor = Guid.NewGuid();
        var membershipId = Guid.NewGuid();
        db.Memberships.Add(new DentalLab.Domain.Identity.Membership
        {
            MembershipId = membershipId,
            UserId = recipient,
            OrgId = orgId,
            Status = DentalLab.Domain.Identity.MembershipStatus.Active,
            CreatedAtUtc = clock.UtcNow
        });
        await db.SaveChangesAsync();
        var messageId = Guid.NewGuid();
        var resourceId = Guid.NewGuid();
        var queued = await RealEnqueueAsync(db, clock, new DeliveryRequest(
            messageId, DeliveryChannel.InApp, DeliveryPriority.Normal, DeliveryTemplate.InAppNotice, "fa",
            $"{orgId:N}:{recipient:N}",
            JsonSerializer.Serialize(new
            {
                inapp = new
                {
                    orgId,
                    recipientUserId = recipient,
                    eventType = "member-joined",
                    category = "workforce",
                    resourceType = "membership",
                    resourceId,
                    caseId = (Guid?)null,
                    actorMembershipId = actor,
                    dedupeKey = $"member-joined:membership:{resourceId:N}:{recipient:N}"
                }
            }), null), orgId);

        await DriveAsync();
        await DriveAsync(); // duplicate execution must not duplicate the inbox row

        // Fresh scope: the arranging scope tracked the pre-dispatch row.
        using var verify = _factory.Services.CreateScope();
        var verifyDb = verify.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var rows = await verifyDb.Notifications.IgnoreQueryFilters()
            .Where(n => n.OrgId == orgId && n.RecipientUserId == recipient)
            .ToListAsync();
        var single = Assert.Single(rows);
        Assert.Equal("member-joined", single.EventType);
    }
}
