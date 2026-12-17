namespace DentalLab.Application.Collaboration;

using DentalLab.Domain.Collaboration;

public static class CollaborationPolicy
{
    public static bool CanUseVisibilities(bool isLabSide, bool canInternal, bool canClinicVisible, string visibility)
    {
        if (!ConversationVisibilities.IsKnown(visibility)) return false;
        if (!isLabSide) return canClinicVisible && visibility == ConversationVisibilities.ClinicVisible;
        return visibility == ConversationVisibilities.Internal ? canInternal : canClinicVisible;
    }

    public static bool CanWriteConversation(bool isLabSide, bool canInternal, bool canClinicVisible,
        bool portalCanCommunicate, string visibility, string status)
    {
        if (status != ConversationStatuses.Open) return false;
        if (!CanUseVisibilities(isLabSide, canInternal, canClinicVisible, visibility)) return false;
        if (!isLabSide && !portalCanCommunicate) return false;
        return true;
    }

    /// <summary>Editing is author-only, published-only, open-conversation-only,
    /// and bounded by the edit window.</summary>
    public static bool CanEditMessage(bool isAuthor, bool conversationOpen, string messageStatus,
        DateTimeOffset createdAtUtc, DateTimeOffset nowUtc)
        => isAuthor && conversationOpen && messageStatus == CaseMessageStatuses.Published
           && nowUtc >= createdAtUtc && nowUtc - createdAtUtc <= CollaborationLimits.EditWindow;

    public static bool CanWithdrawMessage(bool isAuthor, bool conversationOpen, string messageStatus)
        => isAuthor && conversationOpen && messageStatus == CaseMessageStatuses.Published;

    /// <summary>Visible previews must never carry content from a withdrawn message.</summary>
    public static string? SafePreview(string? body, string status, int maxLength = 140)
    {
        if (status == CaseMessageStatuses.Withdrawn || string.IsNullOrWhiteSpace(body)) return null;
        var flat = body.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ').Trim();
        while (flat.Contains("  ", StringComparison.Ordinal)) flat = flat.Replace("  ", " ");
        return flat.Length <= maxLength ? flat : flat[..maxLength];
    }

    /// <summary>Message content is trimmed, newline-normalized, and must be
    /// 1..4000 chars with no NUL/control characters other than newline/tab.
    /// HTML is deliberately stored as inert text (never rendered as markup).</summary>
    public static string? NormalizeBody(string? body, out string? error)
    {
        error = null;
        var normalized = (body ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        if (normalized.Length == 0)
        {
            error = "Message body is required.";
            return null;
        }
        if (normalized.Length > CollaborationLimits.MaxMessageLength)
        {
            error = $"Message body must be {CollaborationLimits.MaxMessageLength} characters or fewer.";
            return null;
        }
        foreach (var ch in normalized)
        {
            if (ch == '\n' || ch == '\t') continue;
            if (char.IsControl(ch))
            {
                error = "Message contains disallowed control characters.";
                return null;
            }
        }
        return normalized;
    }

    public static bool IsValidTitle(string? title)
    {
        var trimmed = (title ?? string.Empty).Trim();
        return trimmed.Length >= CollaborationLimits.MinTitleLength
               && trimmed.Length <= CollaborationLimits.MaxTitleLength;
    }

    public static bool IsValidClientMessageId(string? clientMessageId, out string? normalized)
    {
        normalized = string.IsNullOrWhiteSpace(clientMessageId) ? null : clientMessageId.Trim();
        return normalized is null || normalized.Length <= CollaborationLimits.MaxClientMessageIdLength;
    }
}
