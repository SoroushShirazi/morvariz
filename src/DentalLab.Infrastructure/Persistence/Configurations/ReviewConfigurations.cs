// MP17: collaborative review mappings. Schema `reviews`; Guid references only.

using DentalLab.Domain.Reviews;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class ReviewSessionConfiguration : IEntityTypeConfiguration<ReviewSession>
{
    public void Configure(EntityTypeBuilder<ReviewSession> b)
    {
        b.ToTable("ReviewSessions", "reviews");
        b.HasKey(x => x.SessionId);
        b.Property(x => x.AssetSha256).HasMaxLength(64).IsRequired();
        b.Property(x => x.AssetFileName).HasMaxLength(260).IsRequired();
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Scope).HasMaxLength(2000).IsRequired();
        b.Property(x => x.Status).HasMaxLength(20).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.CreatedAtUtc })
            .HasDatabaseName("IX_ReviewSession_Org_Case_Time");
        b.HasIndex(x => new { x.OrgId, x.AssetId, x.AssetVersion })
            .HasDatabaseName("IX_ReviewSession_Org_Asset_Version");
    }
}

public sealed class ReviewParticipantConfiguration : IEntityTypeConfiguration<ReviewParticipant>
{
    public void Configure(EntityTypeBuilder<ReviewParticipant> b)
    {
        b.ToTable("ReviewParticipants", "reviews");
        b.HasKey(x => x.ParticipantId);
        b.Property(x => x.Role).HasMaxLength(20).IsRequired();
        b.Property(x => x.Status).HasMaxLength(20).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.SessionId, x.MembershipId })
            .IsUnique().HasDatabaseName("UX_ReviewParticipant_Session_Member");
        b.HasIndex(x => new { x.OrgId, x.MembershipId, x.Status })
            .HasDatabaseName("IX_ReviewParticipant_Org_Member_Status");
    }
}

public sealed class ReviewItemConfiguration : IEntityTypeConfiguration<ReviewItem>
{
    public void Configure(EntityTypeBuilder<ReviewItem> b)
    {
        b.ToTable("ReviewItems", "reviews");
        b.HasKey(x => x.ItemId);
        b.Property(x => x.Category).HasMaxLength(20).IsRequired();
        b.Property(x => x.Title).HasMaxLength(300).IsRequired();
        b.Property(x => x.Body).HasMaxLength(4000).IsRequired();
        b.Property(x => x.Status).HasMaxLength(20).IsRequired();
        b.Property(x => x.Tooth).HasMaxLength(10);
        b.Property(x => x.AnchorJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.ResolutionNote).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.SessionId, x.UpdatedAtUtc })
            .HasDatabaseName("IX_ReviewItem_Org_Session_Time");
        b.HasIndex(x => new { x.OrgId, x.SessionId, x.Status })
            .HasDatabaseName("IX_ReviewItem_Org_Session_Status");
    }
}

public sealed class ReviewCommentConfiguration : IEntityTypeConfiguration<ReviewComment>
{
    public void Configure(EntityTypeBuilder<ReviewComment> b)
    {
        b.ToTable("ReviewComments", "reviews");
        b.HasKey(x => x.CommentId);
        b.Property(x => x.Body).HasMaxLength(4000).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.SessionId, x.ItemId, x.CreatedAtUtc })
            .HasDatabaseName("IX_ReviewComment_Org_Item_Time");
    }
}

public sealed class ReviewAssignmentConfiguration : IEntityTypeConfiguration<ReviewAssignment>
{
    public void Configure(EntityTypeBuilder<ReviewAssignment> b)
    {
        b.ToTable("ReviewAssignments", "reviews");
        b.HasKey(x => x.AssignmentId);
        b.Property(x => x.Note).HasMaxLength(500);
        b.HasIndex(x => new { x.OrgId, x.SessionId, x.ItemId, x.EndedAtUtc })
            .HasDatabaseName("IX_ReviewAssignment_Org_Item_Active");
    }
}

public sealed class ReviewActivityConfiguration : IEntityTypeConfiguration<ReviewActivity>
{
    public void Configure(EntityTypeBuilder<ReviewActivity> b)
    {
        b.ToTable("ReviewActivity", "reviews");
        b.HasKey(x => x.ActivityId);
        b.Property(x => x.Action).HasMaxLength(40).IsRequired();
        b.Property(x => x.Detail).HasMaxLength(2000).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.SessionId, x.CreatedAtUtc })
            .HasDatabaseName("IX_ReviewActivity_Org_Session_Time");
    }
}

public sealed class ReviewPresenceConfiguration : IEntityTypeConfiguration<ReviewPresenceConnection>
{
    public void Configure(EntityTypeBuilder<ReviewPresenceConnection> b)
    {
        b.ToTable("ReviewPresence", "reviews");
        b.HasKey(x => x.ConnectionId);
        b.HasIndex(x => new { x.OrgId, x.SessionId, x.LastSeenAtUtc })
            .HasDatabaseName("IX_ReviewPresence_Org_Session_Seen");
    }
}

// Feature 39 (M116): clinic collaboration annotations (recovered 2026-11-11).
public sealed class CollaborationAnnotationConfiguration : IEntityTypeConfiguration<CollaborationAnnotation>
{
    public void Configure(EntityTypeBuilder<CollaborationAnnotation> b)
    {
        b.ToTable("CollaborationAnnotations", "reviews");
        b.HasKey(x => x.AnnotationId);
        b.Property(x => x.Body).HasMaxLength(2000).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.ResolutionNote).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.SessionId, x.CreatedAtUtc })
            .HasDatabaseName("IX_CollabAnnotation_Org_Session_Time");
        b.HasIndex(x => new { x.OrgId, x.AssetId, x.AssetVersion })
            .HasDatabaseName("IX_CollabAnnotation_Org_Asset_Version");
    }
}
