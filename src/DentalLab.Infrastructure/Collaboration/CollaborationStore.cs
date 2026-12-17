// Module 02: EF Core implementation of ICollaborationStore.
// Every query filters on OrgId explicitly (and uses IgnoreQueryFilters so
// non-HTTP callers/tests still get strict tenant scoping rather than relying
// on an ambient tenant scope). No entity is returned outside the service.

using DentalLab.Application.Collaboration.Ports;
using DentalLab.Domain.Collaboration;
using DentalLab.Domain.Identity;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Collaboration;

public sealed class CollaborationStore(OperationsDbContext db) : ICollaborationStore
{
    // ---- conversations ----
    public Task<CaseConversation?> GetConversationAsync(
        Guid orgId, Guid conversationId, CancellationToken ct = default) =>
        db.CaseConversations.IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.OrgId == orgId && c.ConversationId == conversationId, ct);

    public async Task AddConversationAsync(CaseConversation conversation, CancellationToken ct = default) =>
        await db.CaseConversations.AddAsync(conversation, ct);

    public async Task TouchConversationAsync(
        Guid orgId, Guid conversationId, DateTimeOffset atUtc, CancellationToken ct = default)
    {
        await db.CaseConversations.IgnoreQueryFilters()
            .Where(c => c.OrgId == orgId && c.ConversationId == conversationId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(c => c.LastMessageAtUtc, atUtc)
                .SetProperty(c => c.UpdatedAtUtc, atUtc), ct);
    }

    public async Task<CollabConversationListResult> ListConversationsAsync(
        CollabConversationListQuery query, CancellationToken ct = default)
    {
        if (query.AllowedVisibilities.Count == 0) return new CollabConversationListResult([], 0);
        var q = db.CaseConversations.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.OrgId == query.OrgId && c.CaseId == query.CaseId
                        && query.AllowedVisibilities.Contains(c.VisibilityScope));

        if (query.OnlyArchived)
            q = q.Where(c => c.Status == ConversationStatuses.Archived);
        else if (!query.IncludeArchived)
            q = q.Where(c => c.Status == ConversationStatuses.Open);

        if (!query.CanClinicVisible)
            q = q.Where(c => c.VisibilityScope != ConversationVisibilities.ClinicVisible);

        if (!query.IsLabSide)
        {
            q = q.Where(c => c.VisibilityScope == ConversationVisibilities.ClinicVisible);
        }
        else
        {
            // Internal conversations are participant-gated even for staff with
            // messages.internal; a non-participant never sees titles/counts.
            q = q.Where(c => c.VisibilityScope != ConversationVisibilities.Internal
                || db.CaseConversationParticipants.IgnoreQueryFilters().Any(p =>
                    p.OrgId == c.OrgId && p.ConversationId == c.ConversationId
                    && p.MembershipId == query.CurrentMembershipId
                    && p.Status == ConversationParticipantStatuses.Active));
        }

        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            var category = query.Category.Trim();
            q = q.Where(c => c.Category == category);
        }
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            q = q.Where(c => c.Title.Contains(term)
                || db.CaseMessages.IgnoreQueryFilters().Any(m =>
                    m.OrgId == c.OrgId && m.ConversationId == c.ConversationId
                    && m.Status == CaseMessageStatuses.Published && m.Body.Contains(term))
                || db.CaseMessageAttachments.IgnoreQueryFilters().Any(a =>
                    a.OrgId == c.OrgId && a.ConversationId == c.ConversationId
                    && a.FileName.Contains(term)));
        }

        var total = await q.CountAsync(ct);
        var page = Math.Max(1, query.Page);
        var size = Math.Clamp(query.PageSize, 1, CollaborationLimits.MaxPageSize);
        var items = await q
            .OrderByDescending(c => c.LastMessageAtUtc ?? c.CreatedAtUtc)
            .ThenByDescending(c => c.CreatedAtUtc)
            .ThenByDescending(c => c.ConversationId)
            .Skip((page - 1) * size).Take(size)
            .ToListAsync(ct);
        return new CollabConversationListResult(items, total);
    }

    public async Task<Dictionary<Guid, CaseMessage>> GetLastMessagesAsync(
        Guid orgId, IReadOnlyList<Guid> conversationIds, CancellationToken ct = default)
    {
        if (conversationIds.Count == 0) return new Dictionary<Guid, CaseMessage>();
        var maxRows = await db.CaseMessages.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && conversationIds.Contains(m.ConversationId)
                        && m.Status == CaseMessageStatuses.Published)
            .GroupBy(m => m.ConversationId)
            .Select(g => new { ConversationId = g.Key, Sequence = g.Max(x => x.Sequence) })
            .ToListAsync(ct);
        if (maxRows.Count == 0) return new Dictionary<Guid, CaseMessage>();
        var sequences = maxRows.Select(r => r.Sequence).ToList();
        var messages = await db.CaseMessages.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && conversationIds.Contains(m.ConversationId)
                        && m.Status == CaseMessageStatuses.Published && sequences.Contains(m.Sequence))
            .ToListAsync(ct);
        return messages.GroupBy(m => m.ConversationId).ToDictionary(g => g.Key, g => g.First());
    }

    public async Task<Dictionary<Guid, int>> CountMessagesAsync(
        Guid orgId, IReadOnlyList<Guid> conversationIds, CancellationToken ct = default)
    {
        if (conversationIds.Count == 0) return new Dictionary<Guid, int>();
        var rows = await db.CaseMessages.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && conversationIds.Contains(m.ConversationId))
            .GroupBy(m => m.ConversationId)
            .Select(g => new { ConversationId = g.Key, Count = g.Count() })
            .ToListAsync(ct);
        return rows.ToDictionary(r => r.ConversationId, r => r.Count);
    }

    public async Task<Dictionary<Guid, int>> CountUnreadAsync(
        Guid orgId, IReadOnlyList<Guid> conversationIds, Guid membershipId, CancellationToken ct = default)
    {
        if (conversationIds.Count == 0) return new Dictionary<Guid, int>();
        var rows = await (from m in db.CaseMessages.IgnoreQueryFilters().AsNoTracking()
                          join p in db.CaseConversationParticipants.IgnoreQueryFilters().AsNoTracking()
                              on new { m.OrgId, m.ConversationId, MembershipId = membershipId }
                              equals new { p.OrgId, p.ConversationId, p.MembershipId } into pj
                          from p in pj.DefaultIfEmpty()
                          where m.OrgId == orgId && conversationIds.Contains(m.ConversationId)
                                && m.Status == CaseMessageStatuses.Published
                                && m.AuthorMembershipId != membershipId
                                && m.Sequence > (p == null ? 0L : p.LastReadSequence)
                          group m by m.ConversationId into g
                          select new { ConversationId = g.Key, Count = g.Count() }).ToListAsync(ct);
        return rows.ToDictionary(r => r.ConversationId, r => r.Count);
    }

    public async Task<Dictionary<Guid, int>> CountActiveParticipantsAsync(
        Guid orgId, IReadOnlyList<Guid> conversationIds, CancellationToken ct = default)
    {
        if (conversationIds.Count == 0) return new Dictionary<Guid, int>();
        var rows = await db.CaseConversationParticipants.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.OrgId == orgId && conversationIds.Contains(p.ConversationId)
                        && p.Status == ConversationParticipantStatuses.Active)
            .GroupBy(p => p.ConversationId)
            .Select(g => new { ConversationId = g.Key, Count = g.Count() })
            .ToListAsync(ct);
        return rows.ToDictionary(r => r.ConversationId, r => r.Count);
    }

    public async Task<CollabMessageSearchResult> SearchMessagesAsync(
        CollabMessageSearchQuery query, CancellationToken ct = default)
    {
        if (query.AllowedVisibilities.Count == 0) return new CollabMessageSearchResult([], 0);
        var q = from m in db.CaseMessages.IgnoreQueryFilters().AsNoTracking()
                join c in db.CaseConversations.IgnoreQueryFilters().AsNoTracking()
                    on m.ConversationId equals c.ConversationId
                where m.OrgId == query.OrgId && c.OrgId == query.OrgId
                      && m.CaseId == query.CaseId && c.CaseId == query.CaseId
                      && query.AllowedVisibilities.Contains(c.VisibilityScope)
                      && m.VisibilityScope == c.VisibilityScope
                select new { m, c };

        if (!query.IsLabSide)
        {
            q = q.Where(x => x.c.VisibilityScope == ConversationVisibilities.ClinicVisible);
        }
        else
        {
            if (!query.CanInternal)
                q = q.Where(x => x.c.VisibilityScope != ConversationVisibilities.Internal);
            q = q.Where(x => x.c.VisibilityScope != ConversationVisibilities.Internal
                || db.CaseConversationParticipants.IgnoreQueryFilters().Any(p =>
                    p.OrgId == x.m.OrgId && p.ConversationId == x.c.ConversationId
                    && p.MembershipId == query.CurrentMembershipId
                    && p.Status == ConversationParticipantStatuses.Active));
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            q = q.Where(x => x.m.Body.Contains(term) || x.c.Title.Contains(term)
                || db.CaseMessageAttachments.IgnoreQueryFilters().Any(a =>
                    a.MessageId == x.m.MessageId && a.FileName.Contains(term)));
        }
        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            var category = query.Category.Trim();
            q = q.Where(x => x.c.Category == category);
        }
        if (query.FromUtc.HasValue)
        {
            var from = query.FromUtc.Value;
            q = q.Where(x => x.m.CreatedAtUtc >= from);
        }
        if (query.ToUtc.HasValue)
        {
            var to = query.ToUtc.Value;
            q = q.Where(x => x.m.CreatedAtUtc <= to);
        }
        if (query.HasAttachment.HasValue)
        {
            if (query.HasAttachment.Value)
                q = q.Where(x => db.CaseMessageAttachments.IgnoreQueryFilters().Any(a => a.MessageId == x.m.MessageId));
            else
                q = q.Where(x => !db.CaseMessageAttachments.IgnoreQueryFilters().Any(a => a.MessageId == x.m.MessageId));
        }

        var total = await q.CountAsync(ct);
        var page = Math.Max(1, query.Page);
        var size = Math.Clamp(query.PageSize, 1, 50);
        var items = await q
            .OrderByDescending(x => x.m.CreatedAtUtc)
            .ThenByDescending(x => x.m.Sequence)
            .Skip((page - 1) * size).Take(size)
            .Select(x => x.m)
            .ToListAsync(ct);
        return new CollabMessageSearchResult(items, total);
    }

    // ---- participants ----
    public Task<CaseConversationParticipant?> GetParticipantAsync(
        Guid orgId, Guid conversationId, Guid membershipId, CancellationToken ct = default) =>
        db.CaseConversationParticipants.IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.OrgId == orgId && p.ConversationId == conversationId
                                      && p.MembershipId == membershipId, ct);

    public async Task<List<CaseConversationParticipant>> ListParticipantsAsync(
        Guid orgId, Guid conversationId, CancellationToken ct = default) =>
        await db.CaseConversationParticipants.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.OrgId == orgId && p.ConversationId == conversationId
                        && p.Status == ConversationParticipantStatuses.Active)
            .OrderBy(p => p.JoinedAtUtc)
            .ToListAsync(ct);

    public async Task<List<CaseConversationParticipant>> ListParticipantsForConversationsAsync(
        Guid orgId, IReadOnlyList<Guid> conversationIds, CancellationToken ct = default)
    {
        if (conversationIds.Count == 0) return [];
        return await db.CaseConversationParticipants.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.OrgId == orgId && conversationIds.Contains(p.ConversationId)
                        && p.Status == ConversationParticipantStatuses.Active)
            .ToListAsync(ct);
    }

    public async Task AddParticipantAsync(CaseConversationParticipant participant, CancellationToken ct = default) =>
        await db.CaseConversationParticipants.AddAsync(participant, ct);

    public async Task EnsureParticipantAsync(
        Guid orgId, Guid conversationId, Guid membershipId, Guid userId, string side,
        DateTimeOffset now, CancellationToken ct = default)
    {
        if (db.Database.IsSqlServer())
        {
            await db.Database.ExecuteSqlInterpolatedAsync($@"
IF NOT EXISTS (SELECT 1 FROM collab.ConversationParticipants
               WHERE ConversationId = {conversationId} AND MembershipId = {membershipId})
BEGIN
    INSERT INTO collab.ConversationParticipants
        (ConversationId, MembershipId, OrgId, UserId, Side, Role, Status, Muted, LastReadSequence, JoinedAtUtc)
    VALUES ({conversationId}, {membershipId}, {orgId}, {userId}, {side}, 'Member', 'Active', CAST(0 AS bit), 0, {now})
END", ct);
            return;
        }
        var existing = await GetParticipantAsync(orgId, conversationId, membershipId, ct);
        if (existing is null)
            await AddParticipantAsync(new CaseConversationParticipant
            {
                ConversationId = conversationId,
                MembershipId = membershipId,
                OrgId = orgId,
                UserId = userId,
                Side = side,
                Role = ConversationParticipantRoles.Member,
                Status = ConversationParticipantStatuses.Active,
                JoinedAtUtc = now
            }, ct);
    }

    // ---- messages ----
    public async Task<long> NextMessageSequenceAsync(CancellationToken ct = default)
    {
        if (db.Database.IsSqlServer())
        {
            // Execute directly on the connection: EF wraps scalar SqlQuery in a
            // derived table, and SQL Server rejects NEXT VALUE FOR in subqueries.
            var connection = db.Database.GetDbConnection();
            var openedHere = connection.State != System.Data.ConnectionState.Open;
            if (openedHere) await connection.OpenAsync(ct);
            try
            {
                await using var command = connection.CreateCommand();
                command.CommandText = "SELECT NEXT VALUE FOR collab.MessageSequence";
                var scalar = await command.ExecuteScalarAsync(ct);
                return Convert.ToInt64(scalar, System.Globalization.CultureInfo.InvariantCulture);
            }
            finally
            {
                if (openedHere) await connection.CloseAsync();
            }
        }
        return (await db.CaseMessages.IgnoreQueryFilters()
            .MaxAsync(m => (long?)m.Sequence, ct) ?? 0) + 1;
    }

    public Task<CaseMessage?> GetMessageAsync(
        Guid orgId, Guid messageId, CancellationToken ct = default) =>
        db.CaseMessages.IgnoreQueryFilters()
            .FirstOrDefaultAsync(m => m.OrgId == orgId && m.MessageId == messageId, ct);

    public Task<CaseMessage?> FindByClientMessageIdAsync(
        Guid orgId, Guid conversationId, Guid authorMembershipId, string clientMessageId,
        CancellationToken ct = default) =>
        db.CaseMessages.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(m => m.OrgId == orgId && m.ConversationId == conversationId
                                      && m.AuthorMembershipId == authorMembershipId
                                      && m.ClientMessageId == clientMessageId, ct);

    public async Task<CollabMessageQueryResult> ListMessagesAsync(
        Guid orgId, Guid conversationId, long? afterSequence, long? beforeSequence, int take,
        CancellationToken ct = default)
    {
        take = Math.Clamp(take, 1, CollaborationLimits.MaxPageSize);
        var max = await db.CaseMessages.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && m.ConversationId == conversationId)
            .MaxAsync(m => (long?)m.Sequence, ct) ?? 0;
        if (max == 0) return new CollabMessageQueryResult([], false, false, 0);

        var q = db.CaseMessages.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && m.ConversationId == conversationId);

        if (afterSequence.HasValue)
        {
            var newer = await q.Where(m => m.Sequence > afterSequence.Value)
                .OrderBy(m => m.Sequence).Take(take + 1).ToListAsync(ct);
            var hasMoreNewer = newer.Count > take;
            if (hasMoreNewer) newer.RemoveAt(take);
            return new CollabMessageQueryResult(newer, false, hasMoreNewer, max);
        }

        var olderQuery = beforeSequence.HasValue
            ? q.Where(m => m.Sequence < beforeSequence.Value)
            : q;
        var rows = await olderQuery.OrderByDescending(m => m.Sequence).Take(take + 1).ToListAsync(ct);
        var hasMoreOlder = rows.Count > take;
        if (hasMoreOlder) rows.RemoveAt(take);
        rows.Reverse();
        return new CollabMessageQueryResult(rows, hasMoreOlder, false, max);
    }

    public async Task<List<CaseMessage>> GetMessagesAsync(
        Guid orgId, IReadOnlyList<Guid> messageIds, CancellationToken ct = default)
    {
        if (messageIds.Count == 0) return [];
        return await db.CaseMessages.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && messageIds.Contains(m.MessageId))
            .ToListAsync(ct);
    }

    public async Task<long> GetMaxSequenceAsync(Guid orgId, Guid conversationId, CancellationToken ct = default) =>
        await db.CaseMessages.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && m.ConversationId == conversationId)
            .MaxAsync(m => (long?)m.Sequence, ct) ?? 0;

    public async Task AddMessageAsync(CaseMessage message, CancellationToken ct = default) =>
        await db.CaseMessages.AddAsync(message, ct);

    // ---- revisions ----
    public async Task<int> GetMaxRevisionNumberAsync(Guid orgId, Guid messageId, CancellationToken ct = default) =>
        await db.CaseMessageRevisions.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId && r.MessageId == messageId)
            .MaxAsync(r => (int?)r.RevisionNumber, ct) ?? 0;

    public async Task AddRevisionAsync(CaseMessageRevision revision, CancellationToken ct = default) =>
        await db.CaseMessageRevisions.AddAsync(revision, ct);

    public async Task<List<CaseMessageRevision>> ListRevisionsAsync(
        Guid orgId, Guid messageId, CancellationToken ct = default) =>
        await db.CaseMessageRevisions.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId && r.MessageId == messageId)
            .OrderByDescending(r => r.RevisionNumber)
            .ToListAsync(ct);

    // ---- attachments ----
    public async Task AddAttachmentsAsync(
        IReadOnlyList<CaseMessageAttachment> attachments, CancellationToken ct = default)
    {
        if (attachments.Count == 0) return;
        await db.CaseMessageAttachments.AddRangeAsync(attachments, ct);
    }

    public async Task<List<CaseMessageAttachment>> ListAttachmentsAsync(
        Guid orgId, IReadOnlyList<Guid> messageIds, CancellationToken ct = default)
    {
        if (messageIds.Count == 0) return [];
        return await db.CaseMessageAttachments.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.OrgId == orgId && messageIds.Contains(a.MessageId))
            .OrderBy(a => a.CreatedAtUtc)
            .ToListAsync(ct);
    }

    public Task<CaseMessageAttachment?> GetAttachmentAsync(
        Guid orgId, Guid attachmentId, CancellationToken ct = default) =>
        db.CaseMessageAttachments.IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.OrgId == orgId && a.AttachmentId == attachmentId, ct);

    public Task RemoveAttachmentAsync(CaseMessageAttachment attachment, CancellationToken ct = default)
    {
        db.CaseMessageAttachments.Remove(attachment);
        return Task.CompletedTask;
    }

    // ---- mentions ----
    public async Task AddMentionsAsync(
        IReadOnlyList<CaseMessageMention> mentions, CancellationToken ct = default)
    {
        if (mentions.Count == 0) return;
        await db.CaseMessageMentions.AddRangeAsync(mentions, ct);
    }

    public async Task<List<CaseMessageMention>> ListMentionsAsync(
        Guid orgId, IReadOnlyList<Guid> messageIds, CancellationToken ct = default)
    {
        if (messageIds.Count == 0) return [];
        return await db.CaseMessageMentions.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && messageIds.Contains(m.MessageId))
            .OrderBy(m => m.CreatedAtUtc)
            .ToListAsync(ct);
    }

    // ---- identities ----
    public async Task<Dictionary<Guid, CollabMemberIdentity>> GetMembershipIdentitiesAsync(
        Guid orgId, IReadOnlyList<Guid> membershipIds, CancellationToken ct = default)
    {
        if (membershipIds.Count == 0) return new Dictionary<Guid, CollabMemberIdentity>();
        var rows = await (from m in db.Memberships.IgnoreQueryFilters().AsNoTracking()
                          join u in db.Users.AsNoTracking() on m.UserId equals u.Id into uj
                          from u in uj.DefaultIfEmpty()
                          join s in db.DentistPortalScopes.IgnoreQueryFilters().AsNoTracking()
                              on m.MembershipId equals s.MembershipId into sj
                          from s in sj.DefaultIfEmpty()
                          where m.OrgId == orgId && membershipIds.Contains(m.MembershipId)
                                && (s == null || s.OrgId == orgId)
                          select new
                          {
                              m.MembershipId,
                              m.UserId,
                              m.Status,
                              m.TokenVersion,
                              DisplayName = u != null
                                  ? (!string.IsNullOrWhiteSpace(u.DisplayName) ? u.DisplayName : u.UserName)
                                  : null,
                              IsPortal = s != null,
                              ClinicId = s != null ? (Guid?)s.ClinicId : null
                          }).ToListAsync(ct);
        return rows.ToDictionary(r => r.MembershipId, r => new CollabMemberIdentity(
            r.MembershipId, r.UserId,
            string.IsNullOrWhiteSpace(r.DisplayName) ? "Member" : r.DisplayName!,
            r.IsPortal, r.ClinicId, r.Status, r.TokenVersion));
    }

    public async Task<List<CollabMemberIdentity>> ListEligibleLabMembersAsync(
        Guid orgId, IReadOnlyList<string> requiredPermissions, CancellationToken ct = default)
    {
        var org = await db.Organizations.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(o => o.OrgId == orgId, ct);
        if (org is null) return [];
        var members = await db.Memberships.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && m.Status == MembershipStatus.Active)
            .Select(m => new { m.MembershipId, m.UserId })
            .ToListAsync(ct);
        if (members.Count == 0) return [];
        var memberIds = members.Select(m => m.MembershipId).ToList();
        var portalIds = (await db.DentistPortalScopes.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.OrgId == orgId)
            .Select(s => s.MembershipId).ToListAsync(ct)).ToHashSet();
        var roleIds = await db.OrgRoles.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId).Select(r => r.RoleId).ToListAsync(ct);
        var permByRole = (await db.RolePermissions.AsNoTracking()
            .Where(p => roleIds.Contains(p.RoleId))
            .Select(p => new { p.RoleId, p.Permission })
            .ToListAsync(ct))
            .GroupBy(p => p.RoleId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Permission).ToHashSet(StringComparer.Ordinal));
        var grantsByMember = (await db.MembershipRoleGrants.AsNoTracking()
            .Where(g => memberIds.Contains(g.MembershipId) && roleIds.Contains(g.RoleId))
            .Select(g => new { g.MembershipId, g.RoleId })
            .ToListAsync(ct))
            .GroupBy(g => g.MembershipId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.RoleId).ToList());

        var eligible = new List<Guid>();
        foreach (var member in members)
        {
            if (portalIds.Contains(member.MembershipId)) continue;
            if (member.MembershipId == org.OwnerMembershipId)
            {
                eligible.Add(member.MembershipId);
                continue;
            }
            if (!grantsByMember.TryGetValue(member.MembershipId, out var memberRoleIds)) continue;
            var permissions = new HashSet<string>(StringComparer.Ordinal);
            foreach (var roleId in memberRoleIds)
                if (permByRole.TryGetValue(roleId, out var rolePerms)) permissions.UnionWith(rolePerms);
            if (requiredPermissions.Count == 0 || requiredPermissions.All(permissions.Contains))
                eligible.Add(member.MembershipId);
        }

        var identities = await GetMembershipIdentitiesAsync(orgId, eligible, ct);
        return identities.Values
            .Where(i => !i.IsPortal && i.Status == MembershipStatus.Active)
            .OrderBy(i => i.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<List<CollabMemberIdentity>> ListClinicPortalMembersAsync(
        Guid orgId, Guid clinicId, CancellationToken ct = default)
    {
        var scoped = await (from s in db.DentistPortalScopes.IgnoreQueryFilters().AsNoTracking()
                            join m in db.Memberships.IgnoreQueryFilters().AsNoTracking()
                                on s.MembershipId equals m.MembershipId
                            where s.OrgId == orgId && m.OrgId == orgId && s.ClinicId == clinicId
                                  && m.Status == MembershipStatus.Active
                            select new { s.MembershipId }).ToListAsync(ct);
        var ids = scoped.Select(x => x.MembershipId).Distinct().ToList();
        if (ids.Count == 0) return [];

        // Portal ceiling requires portal.read for every portal role; defensively
        // require the effective permission before treating a membership as a
        // notification/mention recipient.
        var roleIds = await db.OrgRoles.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId).Select(r => r.RoleId).ToListAsync(ct);
        var roleWithPortalRead = (await db.RolePermissions.AsNoTracking()
            .Where(p => roleIds.Contains(p.RoleId) && p.Permission == "portal.read")
            .Select(p => p.RoleId).ToListAsync(ct)).ToHashSet();
        var grants = await db.MembershipRoleGrants.AsNoTracking()
            .Where(g => ids.Contains(g.MembershipId) && roleWithPortalRead.Contains(g.RoleId))
            .Select(g => g.MembershipId).Distinct().ToListAsync(ct);
        var allowed = ids.Where(grants.Contains).ToList();
        if (allowed.Count == 0) return [];
        var identities = await GetMembershipIdentitiesAsync(orgId, allowed, ct);
        return identities.Values
            .Where(i => i.IsPortal && i.ClinicId == clinicId && i.Status == MembershipStatus.Active)
            .OrderBy(i => i.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
