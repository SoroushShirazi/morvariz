// Feature 37: narrow integration seams used by owner-domain services. The
// tracking layer never receives command authority; these hooks only announce a
// committed source change or create customer-safe notifications.

using DentalLab.Application.Identity;
using DentalLab.Domain.Cases;

namespace DentalLab.Application.Portal;

public interface ICaseTrackingRealtimePublisher
{
    /// <summary>Publish an opaque change signal after the source transaction
    /// committed. Payloads never contain case data or internal identifiers
    /// beyond the authorized case scope.</summary>
    void Publish(Guid orgId, Guid clinicId, Guid caseId, string kind, Guid? sourceId = null);

    /// <summary>Feature 39: targeted delivery. When recipientMembershipIds is
    /// null or empty the broadcast behavior applies; otherwise only the listed
    /// memberships' connections receive the hint. Payloads stay opaque.</summary>
    void PublishToRecipients(Guid orgId, Guid caseId, string kind,
        IReadOnlyList<Guid>? recipientMembershipIds) => Publish(orgId, Guid.Empty, caseId, kind);
}

public sealed class NoopCaseTrackingRealtimePublisher : ICaseTrackingRealtimePublisher
{
    public void Publish(Guid orgId, Guid clinicId, Guid caseId, string kind, Guid? sourceId = null)
    {
    }
}

public interface ICaseTrackingNotifier
{
    /// <summary>Create an idempotent customer notification for a committed
    /// lifecycle event. Unknown/internal actions resolve to no notification.</summary>
    Task CaseEventAsync(Guid orgId, Guid clinicId, Guid caseId, Guid caseEventId,
        string action, CancellationToken ct = default);

    /// <summary>Notify authorized clinic users that the laboratory replied.</summary>
    Task LabReplyAsync(Guid orgId, Guid clinicId, Guid caseId, Guid noteId,
        CancellationToken ct = default);

    /// <summary>Notify the responsible internal member that a clinic wrote a
    /// case comment. Never sends the comment body in the notification row.</summary>
    Task CustomerCommentAsync(MembershipContext ctx, Case kase, Guid noteId,
        CancellationToken ct = default);
}
