// Module 02: case collaboration persistence configuration (schema "collab").
// Tenant-bound root rows carry fail-closed query filters in OperationsDbContext.
// FKs stay inside the schema; OrgId/CaseId/AssetId references are validated by
// the application service (ADR-0008 no cross-schema FKs).

using DentalLab.Domain.Collaboration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class CaseConversationConfiguration : IEntityTypeConfiguration<CaseConversation>
{
    public void Configure(EntityTypeBuilder<CaseConversation> b)
    {
        b.ToTable("Conversations", "collab");
        b.HasKey(x => x.ConversationId);
        b.Property(x => x.Category).HasMaxLength(48).IsRequired();
        b.Property(x => x.Title).HasMaxLength(CollaborationLimits.MaxTitleLength).IsRequired();
        b.Property(x => x.VisibilityScope).HasMaxLength(24).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.CreatedBySide).HasMaxLength(16).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.VisibilityScope, x.Status })
            .HasDatabaseName("IX_CollabConversation_Org_Case_Vis_Status");
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.LastMessageAtUtc })
            .HasDatabaseName("IX_CollabConversation_Org_Case_LastMessage");
    }
}

public sealed class CaseConversationParticipantConfiguration : IEntityTypeConfiguration<CaseConversationParticipant>
{
    public void Configure(EntityTypeBuilder<CaseConversationParticipant> b)
    {
        b.ToTable("ConversationParticipants", "collab");
        b.HasKey(x => new { x.ConversationId, x.MembershipId });
        b.Property(x => x.Side).HasMaxLength(16).IsRequired();
        b.Property(x => x.Role).HasMaxLength(16).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.MembershipId, x.Status })
            .HasDatabaseName("IX_CollabParticipant_Org_Member_Status");
        b.HasOne<CaseConversation>()
            .WithMany()
            .HasForeignKey(x => x.ConversationId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class CaseMessageConfiguration : IEntityTypeConfiguration<CaseMessage>
{
    public void Configure(EntityTypeBuilder<CaseMessage> b)
    {
        b.ToTable("Messages", "collab");
        b.HasKey(x => x.MessageId);
        b.Property(x => x.Body).HasMaxLength(CollaborationLimits.MaxMessageLength).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(32).IsRequired();
        b.Property(x => x.VisibilityScope).HasMaxLength(24).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.AuthorSide).HasMaxLength(16).IsRequired();
        b.Property(x => x.ClientMessageId).HasMaxLength(CollaborationLimits.MaxClientMessageIdLength);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.ConversationId, x.Sequence }).IsUnique()
            .HasDatabaseName("UX_CollabMessage_Conversation_Sequence");
        b.HasIndex(x => new { x.ConversationId, x.AuthorMembershipId, x.ClientMessageId })
            .IsUnique()
            .HasFilter("[ClientMessageId] IS NOT NULL")
            .HasDatabaseName("UX_CollabMessage_Idempotency");
        b.HasIndex(x => new { x.ConversationId, x.CreatedAtUtc })
            .HasDatabaseName("IX_CollabMessage_Conversation_Time");
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.CreatedAtUtc })
            .HasDatabaseName("IX_CollabMessage_Org_Case_Time");
        b.HasOne<CaseConversation>()
            .WithMany()
            .HasForeignKey(x => x.ConversationId)
            .OnDelete(DeleteBehavior.Cascade);
        b.HasOne<CaseMessage>()
            .WithMany()
            .HasForeignKey(x => x.ParentMessageId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CaseMessageRevisionConfiguration : IEntityTypeConfiguration<CaseMessageRevision>
{
    public void Configure(EntityTypeBuilder<CaseMessageRevision> b)
    {
        b.ToTable("MessageRevisions", "collab");
        b.HasKey(x => x.RevisionId);
        b.Property(x => x.PreviousBody).HasMaxLength(CollaborationLimits.MaxMessageLength).IsRequired();
        b.HasIndex(x => new { x.MessageId, x.RevisionNumber }).IsUnique()
            .HasDatabaseName("UX_CollabRevision_Message_Number");
        b.HasOne<CaseMessage>()
            .WithMany()
            .HasForeignKey(x => x.MessageId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class CaseMessageAttachmentConfiguration : IEntityTypeConfiguration<CaseMessageAttachment>
{
    public void Configure(EntityTypeBuilder<CaseMessageAttachment> b)
    {
        b.ToTable("MessageAttachments", "collab");
        b.HasKey(x => x.AttachmentId);
        b.Property(x => x.FileName).HasMaxLength(260).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(128).IsRequired();
        b.HasIndex(x => x.MessageId).HasDatabaseName("IX_CollabAttachment_Message");
        b.HasIndex(x => new { x.OrgId, x.AssetId }).HasDatabaseName("IX_CollabAttachment_Org_Asset");
        b.HasOne<CaseMessage>()
            .WithMany()
            .HasForeignKey(x => x.MessageId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class CaseMessageMentionConfiguration : IEntityTypeConfiguration<CaseMessageMention>
{
    public void Configure(EntityTypeBuilder<CaseMessageMention> b)
    {
        b.ToTable("MessageMentions", "collab");
        b.HasKey(x => x.MentionId);
        b.Property(x => x.MentionedSide).HasMaxLength(16).IsRequired();
        b.HasIndex(x => new { x.MessageId, x.MentionedMembershipId }).IsUnique()
            .HasDatabaseName("UX_CollabMention_Message_Member");
        b.HasIndex(x => new { x.OrgId, x.MentionedMembershipId })
            .HasDatabaseName("IX_CollabMention_Org_Member");
        b.HasOne<CaseMessage>()
            .WithMany()
            .HasForeignKey(x => x.MessageId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
