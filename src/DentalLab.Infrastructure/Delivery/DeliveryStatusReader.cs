// Delivery status reader: the first-class DeliveryMessages row wins (it
// survives secret-payload redaction); legacy rows without a state row fall
// back to the terminal log + live job merge. Unknown MessageId → null → 404.

using System.Text.Json;
using DentalLab.Application.Delivery;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using DentalLab.Application.Delivery.Ports;

namespace DentalLab.Infrastructure.Delivery;

public sealed class DeliveryStatusReader(
    OperationsDbContext db,
    IDeliveryLogStore logs,
    IDeliveryMessageStore messages) : IDeliveryStatusReader
{
    public async Task<DeliveryStatusView?> GetByMessageIdAsync(
        Guid messageId, CancellationToken ct = default)
    {
        var current = await messages.GetAsync(messageId, ct);
        if (current is not null && current.State != DeliveryState.Unknown)
            return new DeliveryStatusView(
                current.MessageId, current.Channel, current.TemplateKey, current.State,
                current.Attempts, current.CreatedAtUtc, current.SentAtUtc,
                current.UpdatedAtUtc, current.ExpiresAtUtc, current.FailureCode,
                current.Provider);

        var key = messageId.ToString("N");
        // Allowlisted system read: status identity is the unguessable MessageId.
        var job = await db.JobQueueItems.IgnoreQueryFilters()
            .Where(j => j.IdempotencyKey == key && j.JobType.StartsWith("delivery."))
            .OrderByDescending(j => j.CreatedAtUtc)
            .FirstOrDefaultAsync(ct);
        var logged = await logs.FindByMessageIdAsync(messageId, ct);

        if (job is null)
            return logged;

        var channel = job.JobType switch
        {
            DeliveryJobTypes.Email => DeliveryChannel.Email,
            DeliveryJobTypes.Sms => DeliveryChannel.Sms,
            _ => DeliveryChannel.InApp
        };
        var template = TemplateFromPayload(job.PayloadJson) ?? channel switch
        {
            DeliveryChannel.Email => DeliveryTemplate.OtpEmail,
            DeliveryChannel.Sms => DeliveryTemplate.OtpSms,
            _ => DeliveryTemplate.InAppNotice
        };
        var state = job.State switch
        {
            JobState.Queued => DeliveryState.Queued,
            JobState.Running => DeliveryState.Sending,
            JobState.Done => logged?.State ?? DeliveryState.Sent,
            _ => DeliveryState.Failed
        };
        DateTimeOffset? sentAt = job.State == JobState.Done ? job.CompletedAtUtc : null;
        var updatedAt = job.CompletedAtUtc ?? job.CreatedAtUtc;
        var expiresAt = ExpiresFromPayload(job.PayloadJson);
        var provider = job.State == JobState.Done ? ProviderFromJobType(job.JobType) : null;
        return new DeliveryStatusView(
            messageId, channel, template, state, job.Attempts, job.CreatedAtUtc,
            sentAt ?? logged?.SentAtUtc, updatedAt, expiresAt,
            job.State == JobState.DeadLetter ? "delivery_failed" : null,
            provider);
    }

    private static string? TemplateFromPayload(string payloadJson)
    {
        if (string.IsNullOrWhiteSpace(payloadJson) || payloadJson == "{}") return null;
        try
        {
            using var doc = JsonDocument.Parse(payloadJson);
            return doc.RootElement.TryGetProperty("template", out var t)
                && t.ValueKind == JsonValueKind.String ? t.GetString() : null;
        }
        catch (JsonException) { return null; }
    }

    private static DateTimeOffset? ExpiresFromPayload(string payloadJson)
    {
        if (string.IsNullOrWhiteSpace(payloadJson) || payloadJson == "{}") return null;
        try
        {
            using var doc = JsonDocument.Parse(payloadJson);
            return doc.RootElement.TryGetProperty("expiresAtUtc", out var e)
                && e.ValueKind != JsonValueKind.Null
                && e.TryGetDateTimeOffset(out var parsed) ? parsed : null;
        }
        catch (JsonException) { return null; }
    }

    private static string? ProviderFromJobType(string jobType) => jobType switch
    {
        DeliveryJobTypes.Email => "file",
        DeliveryJobTypes.Sms => "file",
        DeliveryJobTypes.InApp => "inapp",
        _ => null
    };
}
