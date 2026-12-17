// Module 02: pure collaboration policy rules.

using DentalLab.Application.Collaboration;
using DentalLab.Domain.Collaboration;

namespace DentalLab.UnitTests;

public sealed class CollaborationPolicyTests
{
    [Fact]
    public void Clinic_side_can_never_use_internal_visibility()
    {
        Assert.True(CollaborationPolicy.CanUseVisibilities(true, true, true, ConversationVisibilities.Internal));
        Assert.False(CollaborationPolicy.CanUseVisibilities(false, true, true, ConversationVisibilities.Internal));
        Assert.True(CollaborationPolicy.CanUseVisibilities(false, false, true, ConversationVisibilities.ClinicVisible));
        Assert.False(CollaborationPolicy.CanUseVisibilities(false, true, false, ConversationVisibilities.ClinicVisible));
    }

    [Fact]
    public void Lab_visibility_requires_the_matching_message_permission()
    {
        Assert.True(CollaborationPolicy.CanUseVisibilities(true, true, false, ConversationVisibilities.Internal));
        Assert.False(CollaborationPolicy.CanUseVisibilities(true, true, false, ConversationVisibilities.ClinicVisible));
        Assert.True(CollaborationPolicy.CanUseVisibilities(true, false, true, ConversationVisibilities.ClinicVisible));
        Assert.False(CollaborationPolicy.CanUseVisibilities(true, false, true, ConversationVisibilities.Internal));
        Assert.False(CollaborationPolicy.CanUseVisibilities(true, true, true, "Unknown"));
    }

    [Fact]
    public void Clinic_can_write_only_with_portal_communicate()
    {
        Assert.False(CollaborationPolicy.CanWriteConversation(
            false, false, true, false, ConversationVisibilities.ClinicVisible, ConversationStatuses.Open));
        Assert.True(CollaborationPolicy.CanWriteConversation(
            false, false, true, true, ConversationVisibilities.ClinicVisible, ConversationStatuses.Open));
        Assert.False(CollaborationPolicy.CanWriteConversation(
            false, false, true, true, ConversationVisibilities.ClinicVisible, ConversationStatuses.Archived));
    }

    [Fact]
    public void Edit_window_and_withdraw_rules_are_author_scoped()
    {
        var created = new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);
        Assert.True(CollaborationPolicy.CanEditMessage(
            true, true, CaseMessageStatuses.Published, created, created.AddMinutes(15)));
        Assert.False(CollaborationPolicy.CanEditMessage(
            true, true, CaseMessageStatuses.Published, created, created.AddMinutes(15).AddSeconds(1)));
        Assert.False(CollaborationPolicy.CanEditMessage(
            false, true, CaseMessageStatuses.Published, created, created.AddMinutes(1)));
        Assert.False(CollaborationPolicy.CanEditMessage(
            true, false, CaseMessageStatuses.Published, created, created.AddMinutes(1)));
        Assert.False(CollaborationPolicy.CanEditMessage(
            true, true, CaseMessageStatuses.Withdrawn, created, created.AddMinutes(1)));

        Assert.True(CollaborationPolicy.CanWithdrawMessage(true, true, CaseMessageStatuses.Published));
        Assert.False(CollaborationPolicy.CanWithdrawMessage(false, true, CaseMessageStatuses.Published));
        Assert.False(CollaborationPolicy.CanWithdrawMessage(true, true, CaseMessageStatuses.Withdrawn));
    }

    [Fact]
    public void Withdrawn_messages_never_produce_previews()
    {
        Assert.Null(CollaborationPolicy.SafePreview("secret body", CaseMessageStatuses.Withdrawn));
        Assert.Null(CollaborationPolicy.SafePreview("   ", CaseMessageStatuses.Published));
        Assert.Equal("hello world", CollaborationPolicy.SafePreview("  hello\n\nworld  ", CaseMessageStatuses.Published));
        Assert.Equal(10, CollaborationPolicy.SafePreview(new string('a', 20), CaseMessageStatuses.Published, 10)!.Length);
    }

    [Fact]
    public void Message_body_is_trimmed_and_html_is_kept_inert()
    {
        const string payload = "<script>alert(1)</script>\n<b>text</b>";
        var normalized = CollaborationPolicy.NormalizeBody("  " + payload + "  ", out var error);
        Assert.Null(error);
        Assert.Equal(payload, normalized);
        Assert.Null(CollaborationPolicy.NormalizeBody("   ", out var emptyError));
        Assert.NotNull(emptyError);
        Assert.Null(CollaborationPolicy.NormalizeBody(new string('a', 4001), out var longError));
        Assert.NotNull(longError);
        Assert.Null(CollaborationPolicy.NormalizeBody("abc\u0000def", out var ctrlError));
        Assert.NotNull(ctrlError);
    }

    [Fact]
    public void Titles_and_idempotency_keys_are_bounded()
    {
        Assert.True(CollaborationPolicy.IsValidTitle("A valid title"));
        Assert.False(CollaborationPolicy.IsValidTitle("ab"));
        Assert.False(CollaborationPolicy.IsValidTitle(new string('a', 201)));
        Assert.True(CollaborationPolicy.IsValidClientMessageId("  c-123  ", out var normalized));
        Assert.Equal("c-123", normalized);
        Assert.False(CollaborationPolicy.IsValidClientMessageId(new string('x', 65), out _));
        Assert.True(CollaborationPolicy.IsValidClientMessageId(null, out var none));
        Assert.Null(none);
    }
}
