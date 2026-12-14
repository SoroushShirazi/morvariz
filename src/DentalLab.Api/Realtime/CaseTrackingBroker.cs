// Feature 37: in-process real-time fan-out for authorized Case tracking.
// Signals are opaque change hints (kind/time only); the client refetches the
// authorized tracking projection, so a message can never carry cross-tenant
// data or bypass the normal API projection. Single-instance by design; the
// limitation is documented and reconciliation always uses the REST snapshot.

using System.Collections.Concurrent;
using System.Threading.Channels;
using DentalLab.Application.Portal;

namespace DentalLab.Api.Realtime;

public sealed record CaseTrackingSignal(
    string Kind, DateTimeOffset AtUtc, long Sequence);

public sealed class CaseTrackingBroker : ICaseTrackingRealtimePublisher
{
    private sealed record Key(Guid OrgId, Guid CaseId);

    private sealed record Subscriber(Channel<CaseTrackingSignal> Channel, Guid? MembershipId);

    private readonly ConcurrentDictionary<Key, ConcurrentDictionary<Guid, Subscriber>> _subs = new();
    private long _sequence;

    public sealed class Subscription : IDisposable
    {
        private readonly Action _dispose;
        public Guid Id { get; }
        public ChannelReader<CaseTrackingSignal> Reader { get; }
        internal Subscription(Guid id, ChannelReader<CaseTrackingSignal> reader, Action dispose)
        {
            Id = id;
            Reader = reader;
            _dispose = dispose;
        }
        public void Dispose() => _dispose();
    }

    public Subscription Subscribe(Guid orgId, Guid caseId, Guid? membershipId = null)
    {
        var key = new Key(orgId, caseId);
        var channel = Channel.CreateBounded<CaseTrackingSignal>(
            new BoundedChannelOptions(32)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = true,
                SingleWriter = false
            });
        var id = Guid.NewGuid();
        var subscribers = _subs.GetOrAdd(key,
            _ => new ConcurrentDictionary<Guid, Subscriber>());
        subscribers[id] = new Subscriber(channel, membershipId);
        return new Subscription(id, channel.Reader, () =>
        {
            if (subscribers.TryRemove(id, out _)) channel.Writer.TryComplete();
            if (subscribers.IsEmpty) _subs.TryRemove(key, out _);
        });
    }

    public void Publish(Guid orgId, Guid clinicId, Guid caseId, string kind, Guid? sourceId = null)
        => PublishToRecipients(orgId, caseId, kind, recipientMembershipIds: null);

    /// <summary>Feature 39: targeted delivery. A null/empty recipient list
    /// keeps the Feature 37 broadcast behavior; otherwise only connections
    /// whose membership is listed (or legacy connections without membership)
    /// receive the hint. Payloads stay opaque; REST reconciliation enforces
    /// authorization either way.</summary>
    public void PublishToRecipients(
        Guid orgId, Guid caseId, string kind, IReadOnlyList<Guid>? recipientMembershipIds)
    {
        if (!_subs.TryGetValue(new Key(orgId, caseId), out var subscribers)) return;
        var signal = new CaseTrackingSignal(kind, DateTimeOffset.UtcNow,
            Interlocked.Increment(ref _sequence));
        var targeted = recipientMembershipIds is { Count: > 0 };
        var recipients = targeted
            ? new HashSet<Guid>(recipientMembershipIds!)
            : null;
        foreach (var sub in subscribers.Values)
        {
            if (targeted && (sub.MembershipId is null || !recipients!.Contains(sub.MembershipId.Value)))
                continue;
            sub.Channel.Writer.TryWrite(signal);
        }
    }

    public int SubscriberCount(Guid orgId, Guid caseId) =>
        _subs.TryGetValue(new Key(orgId, caseId), out var subscribers) ? subscribers.Count : 0;
}
