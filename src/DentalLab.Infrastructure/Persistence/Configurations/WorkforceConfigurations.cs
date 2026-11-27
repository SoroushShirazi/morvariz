// Batch91: workforce tables (identity schema, same tenant boundary).

using DentalLab.Domain.Workforce;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class SkillEvidenceConfiguration : IEntityTypeConfiguration<SkillEvidence>
{
    public void Configure(EntityTypeBuilder<SkillEvidence> b)
    {
        b.ToTable("SkillEvidence", "identity");
        b.HasKey(x => x.EvidenceId);
        b.Property(x => x.Kind).HasMaxLength(32).IsRequired();
        b.Property(x => x.Detail).HasMaxLength(1000);
        b.HasIndex(x => new { x.OrgId, x.MembershipId }).HasDatabaseName("IX_SkillEvidence_Org_Member");
    }
}

public sealed class TrainingCourseConfiguration : IEntityTypeConfiguration<TrainingCourse>
{
    public void Configure(EntityTypeBuilder<TrainingCourse> b)
    {
        b.ToTable("TrainingCourses", "identity");
        b.HasKey(x => x.CourseId);
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Description).HasMaxLength(2000);
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Title }).HasDatabaseName("IX_TrainingCourse_Org_Title");
    }
}

public sealed class TrainingCourseRevisionConfiguration : IEntityTypeConfiguration<TrainingCourseRevision>
{
    public void Configure(EntityTypeBuilder<TrainingCourseRevision> b)
    {
        b.ToTable("TrainingCourseRevisions", "identity");
        b.HasKey(x => x.RevisionId);
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Body).HasMaxLength(8000);
        b.HasIndex(x => new { x.OrgId, x.CourseId, x.RevisionNumber }).IsUnique()
            .HasDatabaseName("UX_CourseRevision_Org_Course_Number");
    }
}

public sealed class CourseEnrollmentConfiguration : IEntityTypeConfiguration<CourseEnrollment>
{
    public void Configure(EntityTypeBuilder<CourseEnrollment> b)
    {
        b.ToTable("CourseEnrollments", "identity");
        b.HasKey(x => x.EnrollmentId);
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.MembershipId }).HasDatabaseName("IX_Enrollment_Org_Member");
        b.HasIndex(x => new { x.OrgId, x.CourseId }).HasDatabaseName("IX_Enrollment_Org_Course");
    }
}

public sealed class AssessmentConfiguration : IEntityTypeConfiguration<Assessment>
{
    public void Configure(EntityTypeBuilder<Assessment> b)
    {
        b.ToTable("Assessments", "identity");
        b.HasKey(x => x.AssessmentId);
        b.Property(x => x.Kind).HasMaxLength(32).IsRequired();
        b.Property(x => x.Result).HasMaxLength(16).IsRequired();
        b.Property(x => x.Evidence).HasMaxLength(2000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.MembershipId }).HasDatabaseName("IX_Assessment_Org_Member");
    }
}

public sealed class EquipmentAuthorizationConfiguration : IEntityTypeConfiguration<EquipmentAuthorization>
{
    public void Configure(EntityTypeBuilder<EquipmentAuthorization> b)
    {
        b.ToTable("EquipmentAuthorizations", "identity");
        b.HasKey(x => x.AuthorizationId);
        b.Property(x => x.Operation).HasMaxLength(100).IsRequired();
        b.Property(x => x.Scope).HasMaxLength(200);
        b.Property(x => x.Evidence).HasMaxLength(1000);
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.MembershipId }).HasDatabaseName("IX_EquipAuth_Org_Member");
        b.HasIndex(x => new { x.OrgId, x.EquipmentId }).HasDatabaseName("IX_EquipAuth_Org_Equipment");
    }
}

public sealed class ProcedureAcknowledgmentConfiguration : IEntityTypeConfiguration<ProcedureAcknowledgment>
{
    public void Configure(EntityTypeBuilder<ProcedureAcknowledgment> b)
    {
        b.ToTable("ProcedureAcknowledgments", "identity");
        b.HasKey(x => x.AckId);
        b.HasIndex(x => new { x.OrgId, x.MembershipId, x.DocId, x.RevisionNumber }).IsUnique()
            .HasDatabaseName("UX_ProcAck_Org_Member_Doc_Rev");
    }
}

public sealed class TrainingRequirementConfiguration : IEntityTypeConfiguration<TrainingRequirement>
{
    public void Configure(EntityTypeBuilder<TrainingRequirement> b)
    {
        b.ToTable("TrainingRequirements", "identity");
        b.HasKey(x => x.RequirementId);
        b.Property(x => x.Source).HasMaxLength(32).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.IsActive }).HasDatabaseName("IX_TrainingReq_Org_Active");
    }
}
