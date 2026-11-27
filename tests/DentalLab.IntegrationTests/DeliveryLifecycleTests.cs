// Delivery lifecycle acceptance: first-class state, provider receipts,
// suppression, operator cancellation, and the security boundary around the
// HMAC webhook. Real API + real SQL; the inline HTTP queue is not used here.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using DentalLab.Application.Delivery;
using DentalLab.Domain.Common;
using DentalLab.Infrastructure.Outbox;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Persistence.Entities;
using DentalLab.Infrastructure.Processing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class DeliveryLifecycleTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private const string WebhookSecret = "integration-test-delivery-webhook-secret-0123456789abcdef";
    private readonly ApiFactory _factory;

    public DeliveryLifecycleTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private static DeliveryRequest Email(
        Guid messageId, string email, string template = DeliveryTemplate.OtpEmail,
        DateTimeOffset? expires = null) => new(
        messageId, DeliveryChannel.Email, DeliveryPriority.Normal, template, "fa",
        email, JsonSerializer.Serialize(new { to = email, code = "123456" }), expires);

    private async Task<Guid> EnqueueAsync(
        OperationsDbContext db, DeliveryRequest request, Guid tenantId = default)
    {
        var clock = _factory.Services.GetRequiredService<IClock>();
        var queue = new DentalLab.Infrastructure.Delivery.DbDeliveryQueue(
            new DbJobQueue(db, clock, Options.Create(new JobQueueOptions())),
            db,
            new DentalLab.Infrastructure.Delivery.EfDeliveryMessageStore(db, clock),
            new DentalLab.Infrastructure.Delivery.EfDeliverySuppressionStore(db, clock),
            clock);
        var queued = await queue.EnqueueAsync(request, tenantId, request.MessageId.ToString("N"));
        Assert.True(queued.IsSuccess, queued.Error?.Message);
        await db.SaveChangesAsync();
        return queued.Value;
    }

    private async Task DriveAsync()
    {
        var runner = _factory.Services.GetRequiredService<JobRunner>();
        await runner.RunDueBatchAsync(CancellationToken.None);
    }

    private async Task<DeliveryStatusView?> StatusAsync(Guid messageId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IDeliveryStatusReader>()
            .GetByMessageIdAsync(messageId);
    }

    private HttpClient Client => _factory.CreateClient();

    private async Task<HttpClient> LoginClientAsync(string userOrEmail, string password, Guid? orgId = null)
    {
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail, password, organizationId = orgId });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        var token = body.GetProperty("tokens").GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task<HttpClient> SeedOperatorAsync(string suffix)
    {
        var client = _factory.CreateClient();
        var email = $"{suffix}@lab.test";
        var user = $"op{suffix}";
        var reg = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = user, email, password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirmToken = _factory.MailBox.GetToken("confirm", email);
        var confirm = await client.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = confirmToken });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        var memberless = await LoginClientAsync(user, Pw);
        var created = await memberless.PostAsJsonAsync("/api/v1/orgs",
            new { legalName = $"Delivery Ops {suffix}", timeZone = "UTC" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var orgId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();
        return await LoginClientAsync(user, Pw, orgId);
    }

    private static async Task<HttpResponseMessage> PostWebhookAsync(
        HttpClient client, string provider, object payload, string? secret = null,
        long? timestamp = null)
    {
        var body = JsonSerializer.Serialize(payload);
        var unix = (timestamp ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds()).ToString();
        using var request = new HttpRequestMessage(
            HttpMethod.Post, $"/api/v1/deliveries/webhooks/{provider}");
        request.Headers.Add(DeliveryWebhookHeaders.Timestamp, unix);
        request.Headers.Add(DeliveryWebhookHeaders.Signature,
            DeliveryWebhookSignature.Compute(secret ?? WebhookSecret, unix, body));
        request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        return await client.SendAsync(request);
    }

    [Fact]
    public async Task Enqueue_Creates_Queued_State_And_Sent_Updates_It()
    {
        await TestDatabaseSetup.ResetAsync();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var messageId = Guid.NewGuid();
        await EnqueueAsync(db, Email(messageId, "lifecycle-sent@lab.test"));

        var queued = await StatusAsync(messageId);
        Assert.NotNull(queued);
        Assert.Equal(DeliveryState.Queued, queued.State);

        await DriveAsync();
        var sent = await StatusAsync(messageId);
        Assert.NotNull(sent);
        Assert.Equal(DeliveryState.Sent, sent.State);
        Assert.Equal("file", sent.Provider);
        Assert.NotNull(sent.SentAtUtc);
        Assert.NotNull(sent.UpdatedAtUtc);
    }

    [Fact]
    public async Task Webhook_Delivered_Is_Idempotent_And_Advances_State()
    {
        await TestDatabaseSetup.ResetAsync();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var messageId = Guid.NewGuid();
        await EnqueueAsync(db, Email(messageId, "receipt@lab.test"));
        await DriveAsync();

        var eventId = $"evt-{Guid.NewGuid():N}";
        var payload = new
        {
            eventId,
            messageId,
            status = "delivered",
            occurredAtUtc = DateTimeOffset.UtcNow,
            reasonCode = (string?)null
        };
        using (var first = await PostWebhookAsync(Client, "file", payload))
        {
            Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
            var ack = await first.Content.ReadFromJsonAsync<JsonElement>();
            Assert.False(ack.GetProperty("duplicate").GetBoolean());
        }

        Assert.Equal(DeliveryState.Delivered, (await StatusAsync(messageId))!.State);
        using (var duplicate = await PostWebhookAsync(Client, "file", payload))
        {
            Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);
            var ack = await duplicate.Content.ReadFromJsonAsync<JsonElement>();
            Assert.True(ack.GetProperty("duplicate").GetBoolean());
        }
        Assert.Equal(1, await db.DeliveryReceipts.IgnoreQueryFilters()
            .CountAsync(r => r.MessageId == messageId));
    }

    [Fact]
    public async Task Webhook_Bounce_Suppresses_Future_Sends_For_The_Hash()
    {
        await TestDatabaseSetup.ResetAsync();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        const string email = "bounce@lab.test";
        var firstId = Guid.NewGuid();
        await EnqueueAsync(db, Email(firstId, email));
        await DriveAsync();

        using (var bounce = await PostWebhookAsync(Client, "file", new
        {
            eventId = $"bounce-{Guid.NewGuid():N}",
            messageId = firstId,
            status = "bounced",
            reasonCode = "mailbox_full"
        }))
            Assert.Equal(HttpStatusCode.Accepted, bounce.StatusCode);

        Assert.Equal(DeliveryState.Failed, (await StatusAsync(firstId))!.State);
        Assert.Equal(1, await db.DeliverySuppressions.IgnoreQueryFilters()
            .CountAsync(s => s.Channel == DeliveryChannel.Email));

        var secondId = Guid.NewGuid();
        await EnqueueAsync(db, Email(secondId, email));
        Assert.Equal(DeliveryState.Suppressed, (await StatusAsync(secondId))!.State);
        // No job row is created for a suppressed intent.
        Assert.False(await db.JobQueueItems.IgnoreQueryFilters()
            .AnyAsync(j => j.IdempotencyKey == secondId.ToString("N")));
    }

    [Fact]
    public async Task Webhook_Rejects_Bad_Signature_Stale_Timestamp_And_Unknown_Message()
    {
        await TestDatabaseSetup.ResetAsync();
        var payload = new
        {
            eventId = $"evt-{Guid.NewGuid():N}",
            messageId = Guid.NewGuid(),
            status = "delivered"
        };

        using (var bad = await PostWebhookAsync(Client, "file", payload, secret: "wrong-secret"))
            Assert.Equal(HttpStatusCode.Unauthorized, bad.StatusCode);
        using (var stale = await PostWebhookAsync(Client, "file", payload,
            timestamp: DateTimeOffset.UtcNow.AddHours(-1).ToUnixTimeSeconds()))
            Assert.Equal(HttpStatusCode.Unauthorized, stale.StatusCode);
        using (var unknown = await PostWebhookAsync(Client, "file", payload))
            Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task Operator_Summary_Reports_State_Counts_And_Oldest_Queued()
    {
        await TestDatabaseSetup.ResetAsync();
        var operatorClient = await SeedOperatorAsync($"delivsum{Guid.NewGuid():N}"[..14]);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        await EnqueueAsync(db, Email(Guid.NewGuid(), "summary-sent@lab.test"));
        await DriveAsync();
        await EnqueueAsync(db, Email(Guid.NewGuid(), "summary-queued@lab.test"));

        using var summary = await operatorClient.GetAsync("/api/v1/platform/deliveries/summary");
        Assert.Equal(HttpStatusCode.OK, summary.StatusCode);
        var body = await summary.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("total").GetInt32() >= 2);
        Assert.True(body.GetProperty("queued").GetInt32() >= 1);
        Assert.True(body.GetProperty("sent").GetInt32() >= 1);
        Assert.NotEqual(JsonValueKind.Null, body.GetProperty("oldestQueuedAtUtc").ValueKind);
        Assert.True(body.GetProperty("byState").GetArrayLength() >= 2);
    }

    [Fact]
    public async Task Operator_List_Denies_An_Organization_Owner_Who_Is_Not_A_Platform_Operator()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = _factory.CreateClient();
        var email = $"owner-{Guid.NewGuid():N}@example.test";
        var user = $"own{Guid.NewGuid():N}"[..12];
        var reg = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = user, email, password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirmToken = _factory.MailBox.GetToken("confirm", email);
        await client.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = confirmToken });
        var memberless = await LoginClientAsync(user, Pw);
        var created = await memberless.PostAsJsonAsync("/api/v1/orgs",
            new { legalName = "Not A Platform Operator", timeZone = "UTC" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var orgId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();
        var authed = await LoginClientAsync(user, Pw, orgId);

        using var list = await authed.GetAsync("/api/v1/platform/deliveries");
        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
    }

    [Fact]
    public async Task Webhook_Rejects_Oversized_Body()
    {
        await TestDatabaseSetup.ResetAsync();
        using var content = new StringContent(new string('x', 70_000), Encoding.UTF8, "application/json");
        using var response = await Client.PostAsync("/api/v1/deliveries/webhooks/file", content);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("validation", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Operator_Cancel_Closes_Only_Queued_Delivery_And_Leaves_No_Secret()
    {
        await TestDatabaseSetup.ResetAsync();
        var operatorClient = await SeedOperatorAsync($"delivop{Guid.NewGuid():N}"[..14]);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var messageId = Guid.NewGuid();
        var jobId = await EnqueueAsync(db, Email(messageId, "cancel@lab.test"));

        using (var list = await operatorClient.GetAsync(
            $"/api/v1/platform/deliveries?state=queued&limit=50"))
        {
            Assert.Equal(HttpStatusCode.OK, list.StatusCode);
            var rows = await list.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Contains(rows.EnumerateArray(), r =>
                r.GetProperty("messageId").GetGuid() == messageId);
        }

        using (var cancel = await operatorClient.PostAsJsonAsync(
            $"/api/v1/platform/deliveries/{messageId:N}/cancel",
            new { reason = "test cancellation" }))
        {
            Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
            var body = await cancel.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("cancelled", body.GetProperty("state").GetString());
        }

        var status = await StatusAsync(messageId);
        Assert.Equal(DeliveryState.Cancelled, status!.State);
        var job = await db.JobQueueItems.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(j => j.Id == jobId);
        Assert.Equal(JobState.DeadLetter, job.State);
        Assert.Equal("{}", job.PayloadJson);

        // A second cancel is a conflict, not a silent success.
        using var again = await operatorClient.PostAsJsonAsync(
            $"/api/v1/platform/deliveries/{messageId:N}/cancel", new { reason = "again" });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }
}
