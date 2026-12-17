// Module 03: persistence configuration for the Smart Prescription Builder
// (schema "prescription"). Tenant filters are registered in OperationsDbContext.

using DentalLab.Domain.Prescriptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class PrescriptionTemplateConfiguration : IEntityTypeConfiguration<PrescriptionTemplate>
{
    public void Configure(EntityTypeBuilder<PrescriptionTemplate> b)
    {
        b.ToTable("Templates", "prescription");
        b.HasKey(x => x.TemplateId);
        b.Property(x => x.Code).HasMaxLength(40).IsRequired();
        b.Property(x => x.Name).HasMaxLength(PrescriptionLimits.MaxTitle).IsRequired();
        b.Property(x => x.Description).HasMaxLength(PrescriptionLimits.MaxDescription).IsRequired();
        b.Property(x => x.ProductCategory).HasMaxLength(64).IsRequired();
        b.Property(x => x.DefaultLanguage).HasMaxLength(8).IsRequired();
        b.Property(x => x.SupportedLanguagesCsv).HasMaxLength(32).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Code }).IsUnique().HasDatabaseName("UX_RxTemplate_Org_Code");
        b.HasIndex(x => new { x.OrgId, x.Status, x.ProductCategory })
            .HasDatabaseName("IX_RxTemplate_Org_Status_Category");
    }
}

public sealed class PrescriptionTemplateVersionConfiguration : IEntityTypeConfiguration<PrescriptionTemplateVersion>
{
    public void Configure(EntityTypeBuilder<PrescriptionTemplateVersion> b)
    {
        b.ToTable("TemplateVersions", "prescription");
        b.HasKey(x => x.VersionId);
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.SchemaJson).IsRequired();
        b.Property(x => x.SchemaHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.VersionNotes).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.TemplateId, x.VersionNumber }).IsUnique()
            .HasDatabaseName("UX_RxVersion_Org_Template_Number");
        b.HasIndex(x => new { x.OrgId, x.TemplateId, x.Status })
            .HasDatabaseName("IX_RxVersion_Org_Template_Status");
        // SQL Server filtered unique index: at most one Published version per template.
        b.HasIndex(x => new { x.OrgId, x.TemplateId }).IsUnique()
            .HasFilter("[Status] = 'Published'")
            .HasDatabaseName("UX_RxVersion_OnePublished");
        b.HasOne<PrescriptionTemplate>()
            .WithMany()
            .HasForeignKey(x => x.TemplateId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PrescriptionLookupOptionConfiguration : IEntityTypeConfiguration<PrescriptionLookupOption>
{
    public void Configure(EntityTypeBuilder<PrescriptionLookupOption> b)
    {
        b.ToTable("LookupOptions", "prescription");
        b.HasKey(x => x.OptionId);
        b.Property(x => x.Kind).HasMaxLength(24).IsRequired();
        b.Property(x => x.Code).HasMaxLength(64).IsRequired();
        b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.Property(x => x.ParentCode).HasMaxLength(64);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Kind, x.Code }).IsUnique()
            .HasDatabaseName("UX_RxLookup_Org_Kind_Code");
        b.HasIndex(x => new { x.OrgId, x.Kind, x.ParentCode, x.SortOrder })
            .HasDatabaseName("IX_RxLookup_Org_Kind_Parent");
    }
}

public sealed class PrescriptionDraftConfiguration : IEntityTypeConfiguration<PrescriptionDraft>
{
    public void Configure(EntityTypeBuilder<PrescriptionDraft> b)
    {
        b.ToTable("Drafts", "prescription");
        b.HasKey(x => x.DraftId);
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.PatientRef).HasMaxLength(100);
        b.Property(x => x.ValuesJson).IsRequired();
        b.Property(x => x.IdempotencyKey).HasMaxLength(100);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.ClinicId, x.CreatedByMembershipId, x.Status })
            .HasDatabaseName("IX_RxDraft_Org_Clinic_Creator_Status");
        b.HasIndex(x => new { x.OrgId, x.IdempotencyKey }).IsUnique()
            .HasFilter("[IdempotencyKey] IS NOT NULL")
            .HasDatabaseName("UX_RxDraft_Idempotency");
        b.HasIndex(x => new { x.OrgId, x.TemplateId, x.TemplateVersionId })
            .HasDatabaseName("IX_RxDraft_Org_Template");
    }
}

public sealed class PrescriptionSubmissionConfiguration : IEntityTypeConfiguration<PrescriptionSubmission>
{
    public void Configure(EntityTypeBuilder<PrescriptionSubmission> b)
    {
        b.ToTable("Submissions", "prescription");
        b.HasKey(x => x.SubmissionId);
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.PatientRef).HasMaxLength(100).IsRequired();
        b.Property(x => x.Priority).HasMaxLength(16).IsRequired();
        b.Property(x => x.ValuesJson).IsRequired();
        b.Property(x => x.DisplayValuesJson).IsRequired();
        b.Property(x => x.SchemaSnapshotJson).IsRequired();
        b.Property(x => x.ValidationSnapshotJson).IsRequired();
        b.Property(x => x.ValuesHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.RevisionReason).HasMaxLength(1000);
        b.Property(x => x.IdempotencyKey).HasMaxLength(100);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.RevisionNumber }).IsUnique()
            .HasDatabaseName("UX_RxSubmission_Org_Case_Revision");
        b.HasIndex(x => new { x.OrgId, x.IdempotencyKey }).IsUnique()
            .HasFilter("[IdempotencyKey] IS NOT NULL")
            .HasDatabaseName("UX_RxSubmission_Idempotency");
        b.HasIndex(x => new { x.OrgId, x.ClinicId, x.SubmittedAtUtc })
            .HasDatabaseName("IX_RxSubmission_Org_Clinic_Time");
        b.HasIndex(x => new { x.OrgId, x.TemplateId, x.TemplateVersionId })
            .HasDatabaseName("IX_RxSubmission_Org_Template");
    }
}

public sealed class PrescriptionSubmissionValueConfiguration : IEntityTypeConfiguration<PrescriptionSubmissionValue>
{
    public void Configure(EntityTypeBuilder<PrescriptionSubmissionValue> b)
    {
        b.ToTable("SubmissionValues", "prescription");
        b.HasKey(x => new { x.SubmissionId, x.FieldKey });
        b.Property(x => x.FieldKey).HasMaxLength(PrescriptionLimits.MaxKeyLength).IsRequired();
        b.Property(x => x.SectionKey).HasMaxLength(PrescriptionLimits.MaxKeyLength).IsRequired();
        b.Property(x => x.FieldType).HasMaxLength(32).IsRequired();
        b.Property(x => x.ValueJson).IsRequired();
        b.Property(x => x.DisplayText).HasMaxLength(1000);
        b.HasOne<PrescriptionSubmission>()
            .WithMany()
            .HasForeignKey(x => x.SubmissionId)
            .OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.OrgId, x.FieldKey }).HasDatabaseName("IX_RxValue_Org_Field");
    }
}

public sealed class PrescriptionSubmissionAttachmentConfiguration : IEntityTypeConfiguration<PrescriptionSubmissionAttachment>
{
    public void Configure(EntityTypeBuilder<PrescriptionSubmissionAttachment> b)
    {
        b.ToTable("SubmissionAttachments", "prescription");
        b.HasKey(x => new { x.SubmissionId, x.AssetId });
        b.Property(x => x.FieldKey).HasMaxLength(PrescriptionLimits.MaxKeyLength).IsRequired();
        b.Property(x => x.FileName).HasMaxLength(260).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(128).IsRequired();
        b.HasOne<PrescriptionSubmission>()
            .WithMany()
            .HasForeignKey(x => x.SubmissionId)
            .OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.OrgId, x.AssetId }).HasDatabaseName("IX_RxSubmissionAttachment_Org_Asset");
    }
}

public sealed class PrescriptionAmendmentRequestConfiguration : IEntityTypeConfiguration<PrescriptionAmendmentRequest>
{
    public void Configure(EntityTypeBuilder<PrescriptionAmendmentRequest> b)
    {
        b.ToTable("AmendmentRequests", "prescription");
        b.HasKey(x => x.AmendmentRequestId);
        b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.IdempotencyKey).HasMaxLength(100);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Status, x.ClinicId })
            .HasDatabaseName("IX_RxAmendment_Org_Status_Clinic");
        // At most one open amendment request per submission.
        b.HasIndex(x => new { x.OrgId, x.SubmissionId }).IsUnique()
            .HasFilter("[Status] = 'Open'")
            .HasDatabaseName("UX_RxAmendment_OneOpen");
        b.HasIndex(x => new { x.OrgId, x.IdempotencyKey }).IsUnique()
            .HasFilter("[IdempotencyKey] IS NOT NULL")
            .HasDatabaseName("UX_RxAmendment_Idempotency");
    }
}
