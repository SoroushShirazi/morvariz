// M04: identity/org/audit mappings. Schemas: `identity` (credentials + membership truth),
// `org` (tenant tree), `audit` (sink). No cross-schema FKs (ADR-0008): links are Guid references
// checked by services (ref-check pattern), keeping module extraction possible.

using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;using DentalLab.Infrastructure.Persistence.Entities;
using DentalLab.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class MembershipConfiguration : IEntityTypeConfiguration<Membership>
{
    public void Configure(EntityTypeBuilder<Membership> b)
    {
        b.ToTable("Memberships", "identity");
        b.HasKey(x => x.MembershipId);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.RowVersion).IsRowVersion();
        // One ACTIVE membership per user×org; history rows (suspended/removed) may repeat.
        b.HasIndex(x => new { x.OrgId, x.UserId })
            .IsUnique()
            .HasFilter("[Status] = 'Active'")
            .HasDatabaseName("UX_Membership_Active_User_Org");
        b.HasIndex(x => x.OrgId).HasDatabaseName("IX_Membership_Org");
        b.HasIndex(x => x.UserId).HasDatabaseName("IX_Membership_User");
    }
}

public sealed class MemberHomeLayoutConfiguration : IEntityTypeConfiguration<MemberHomeLayout>
{
    public void Configure(EntityTypeBuilder<MemberHomeLayout> b)
    {
        b.ToTable("MemberHomeLayouts", "identity");
        b.HasKey(x => x.MembershipId);
        b.Property(x => x.ShortcutIds).HasMaxLength(256).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => x.OrgId).HasDatabaseName("IX_HomeLayout_Org");
    }
}

public sealed class LeaveRequestConfiguration : IEntityTypeConfiguration<LeaveRequest>
{
    public void Configure(EntityTypeBuilder<LeaveRequest> b)
    {
        b.ToTable("LeaveRequests", "identity");
        b.HasKey(x => x.RequestId);
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Reason).HasMaxLength(500);
        b.Property(x => x.ReviewNote).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => x.OrgId).HasDatabaseName("IX_Leave_Org");
        b.HasIndex(x => new { x.OrgId, x.MembershipId }).HasDatabaseName("IX_Leave_Org_Member");
    }
}

public sealed class SkillConfiguration : IEntityTypeConfiguration<Skill>
{
    public void Configure(EntityTypeBuilder<Skill> b)
    {
        b.ToTable("Skills", "identity");
        b.HasKey(x => x.SkillId);
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Name }).IsUnique().HasDatabaseName("UX_Skill_Org_Name");
    }
}

public sealed class MemberSkillConfiguration : IEntityTypeConfiguration<MemberSkill>
{
    public void Configure(EntityTypeBuilder<MemberSkill> b)
    {
        b.ToTable("MemberSkills", "identity");
        b.HasKey(x => new { x.MembershipId, x.SkillId });
        b.Property(x => x.Level).HasMaxLength(50);
        b.Property(x => x.Status).HasMaxLength(32).IsRequired();
        b.Property(x => x.VerificationSource).HasMaxLength(32);
        b.Property(x => x.EvidenceNote).HasMaxLength(1000);
        b.Property(x => x.Restrictions).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => x.SkillId).HasDatabaseName("IX_MemberSkill_Skill");
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_MemberSkill_Org_Status");
    }
}

public sealed class MemberCredentialConfiguration : IEntityTypeConfiguration<MemberCredential>
{
    public void Configure(EntityTypeBuilder<MemberCredential> b)
    {
        b.ToTable("MemberCredentials", "identity");
        b.HasKey(x => x.CredentialId);
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.MembershipId }).HasDatabaseName("IX_Credential_Org_Member");
    }
}

public sealed class OrgRoleConfiguration : IEntityTypeConfiguration<OrgRole>
{
    public void Configure(EntityTypeBuilder<OrgRole> b)
    {
        b.ToTable("OrgRoles", "identity");
        b.HasKey(x => x.RoleId);
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Name }).IsUnique().HasDatabaseName("UX_OrgRole_Org_Name");
    }
}

public sealed class MembershipRoleGrantConfiguration : IEntityTypeConfiguration<MembershipRoleGrant>
{
    public void Configure(EntityTypeBuilder<MembershipRoleGrant> b)
    {
        b.ToTable("MembershipRoleGrants", "identity");
        b.HasKey(x => new { x.MembershipId, x.RoleId });
    }
}

public sealed class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> b)
    {
        b.ToTable("RolePermissions", "identity");
        b.HasKey(x => new { x.RoleId, x.Permission });
        b.Property(x => x.Permission).HasMaxLength(100);
    }
}

public sealed class InvitationConfiguration : IEntityTypeConfiguration<Invitation>
{
    public void Configure(EntityTypeBuilder<Invitation> b)
    {
        b.ToTable("Invitations", "identity");
        b.HasKey(x => x.InvitationId);
        b.Property(x => x.Email).HasMaxLength(320).IsRequired();
        b.Property(x => x.TokenHash).HasMaxLength(100).IsRequired();
        b.Property(x => x.State).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.InvitedRoleIds).HasColumnType("nvarchar(max)");
        b.Property(x => x.ClinicId);
        b.HasIndex(x => x.TokenHash).IsUnique().HasDatabaseName("UX_Invitation_Token");
        b.HasIndex(x => new { x.OrgId, x.State }).HasDatabaseName("IX_Invitation_Org_State");
    }
}

public sealed class DentistPortalScopeConfiguration : IEntityTypeConfiguration<DentistPortalScope>
{
    public void Configure(EntityTypeBuilder<DentistPortalScope> b)
    {
        b.ToTable("DentistPortalScopes", "identity");
        b.HasKey(x => x.MembershipId);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.ClinicId }).HasDatabaseName("IX_PortalScope_Org_Clinic");
    }
}

public sealed class PortalNotificationPreferenceConfiguration : IEntityTypeConfiguration<PortalNotificationPreference>
{
    public void Configure(EntityTypeBuilder<PortalNotificationPreference> b)
    {
        b.ToTable("PortalNotificationPreferences", "identity");
        b.HasKey(x => x.MembershipId);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.MembershipId }).HasDatabaseName("IX_PortalNotifPref_Org_Member");
    }
}

public sealed class OrganizationConfiguration : IEntityTypeConfiguration<Organization>
{
    public void Configure(EntityTypeBuilder<Organization> b)
    {
        b.ToTable("Organizations", "org");
        b.HasKey(x => x.OrgId);
        b.Property(x => x.LegalName).HasMaxLength(200).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.TimeZone).HasMaxLength(100).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => x.LegalName).IsUnique().HasDatabaseName("UX_Organization_Name");
    }
}

public sealed class BranchConfiguration : IEntityTypeConfiguration<Branch>
{
    public void Configure(EntityTypeBuilder<Branch> b)
    {
        b.ToTable("Branches", "org");
        b.HasKey(x => x.BranchId);
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Code).HasMaxLength(32);
        b.Property(x => x.ContactName).HasMaxLength(200);
        b.Property(x => x.Phone).HasMaxLength(50);
        b.Property(x => x.Address).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Name }).IsUnique().HasDatabaseName("UX_Branch_Org_Name");
        b.HasIndex(x => new { x.OrgId, x.Code }).IsUnique().HasDatabaseName("UX_Branch_Org_Code").HasFilter("[Code] IS NOT NULL");
    }
}

public sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> b)
    {
        b.ToTable("RefreshTokens", "identity");
        b.HasKey(x => x.Id);
        b.Property(x => x.TokenHash).HasMaxLength(100).IsRequired();
        b.HasIndex(x => x.TokenHash).IsUnique().HasDatabaseName("UX_RefreshToken_Hash");
        b.HasIndex(x => x.UserId).HasDatabaseName("IX_RefreshToken_User");
        b.Property(x => x.RowVersion).IsRowVersion().IsRequired();
    }
}

public sealed class SecurityTokenConfiguration : IEntityTypeConfiguration<SecurityToken>
{
    public void Configure(EntityTypeBuilder<SecurityToken> b)
    {
        b.ToTable("SecurityTokens", "identity");
        b.HasKey(x => x.Id);
        b.Property(x => x.Purpose).HasMaxLength(50).IsRequired();
        b.Property(x => x.TokenHash).HasMaxLength(100).IsRequired();
        b.HasIndex(x => x.TokenHash).IsUnique().HasDatabaseName("UX_SecurityToken_Hash");
        b.HasIndex(x => new { x.UserId, x.Purpose }).HasDatabaseName("IX_SecurityToken_User_Purpose");
    }
}

public sealed class OtpChallengeConfiguration : IEntityTypeConfiguration<OtpChallenge>
{
    public void Configure(EntityTypeBuilder<OtpChallenge> b)
    {
        b.ToTable("OtpChallenges", "identity");
        b.HasKey(x => x.Id);
        b.Property(x => x.MobileE164).HasMaxLength(16).IsRequired();
        b.Property(x => x.Email).HasMaxLength(320);
        b.Property(x => x.Purpose).HasMaxLength(50).IsRequired();
        b.Property(x => x.CodeSalt).HasMaxLength(64).IsRequired();
        b.Property(x => x.CodeHash).HasMaxLength(100).IsRequired();
        b.HasIndex(x => new { x.MobileE164, x.Purpose, x.CreatedAtUtc }).HasDatabaseName("IX_OtpChallenge_Mobile_Purpose");
        b.HasIndex(x => new { x.Email, x.Purpose, x.CreatedAtUtc }).HasDatabaseName("IX_OtpChallenge_Email_Purpose");
        b.Property(x => x.RowVersion).IsRowVersion().IsRequired();
    }
}

public sealed class LabUserIdentityConfiguration : IEntityTypeConfiguration<LabUser>
{
    public void Configure(EntityTypeBuilder<LabUser> b)
    {
        // M36 account-level identity binding: E.164 mobile + HMAC national-code token.
        // Both unique WHEN SET (filtered): one mobile/code belongs to one account,
        // which is what makes anonymous OTP login unambiguous (no duplicate accounts).
        b.Property(x => x.MobileE164).HasMaxLength(16);
        b.Property(x => x.NationalCodeHash).HasMaxLength(64);
        b.HasIndex(x => x.MobileE164).IsUnique()
            .HasDatabaseName("UX_Users_MobileE164").HasFilter("[MobileE164] IS NOT NULL");
        b.HasIndex(x => x.NationalCodeHash).IsUnique()
            .HasDatabaseName("UX_Users_NationalCodeHash").HasFilter("[NationalCodeHash] IS NOT NULL");
        // Identity's default EmailIndex is non-unique. Invitation acceptance can race
        // two creates for the same email; the application-level UserManager check is
        // not atomic. This filtered unique index is the database backstop.
        b.HasIndex(x => x.NormalizedEmail).IsUnique()
            .HasDatabaseName("UX_Users_NormalizedEmail").HasFilter("[NormalizedEmail] IS NOT NULL");
    }
}

public sealed class AuditEventConfiguration : IEntityTypeConfiguration<AuditEvent>{
    public void Configure(EntityTypeBuilder<AuditEvent> b)
    {
        b.ToTable("AuditEvents", "audit");
        b.HasKey(x => x.Id);
        b.Property(x => x.ActorKind).HasMaxLength(50).IsRequired();
        b.Property(x => x.ActorId).HasMaxLength(200).IsRequired();
        b.Property(x => x.Action).HasMaxLength(200).IsRequired();
        b.Property(x => x.ResourceKind).HasMaxLength(100).IsRequired();
        b.Property(x => x.ResourceId).HasMaxLength(200).IsRequired();
        b.Property(x => x.Outcome).HasMaxLength(20).IsRequired();
        b.Property(x => x.Detail).HasMaxLength(2000);
        b.Property(x => x.Reason).HasMaxLength(1000);
        b.HasIndex(x => x.EventId).IsUnique().HasDatabaseName("UX_Audit_Event");
        b.HasIndex(x => new { x.TenantId, x.OccurredAtUtc }).HasDatabaseName("IX_Audit_Tenant_Time");
        b.HasIndex(x => new { x.TenantId, x.Action }).HasDatabaseName("IX_Audit_Tenant_Action");
        // M130: Phase 14 — user-scoped history (/me/activity filters ActorId-only
        // across tenants). Equality on ActorId + recency ordering; additive index.
        b.HasIndex(x => new { x.ActorId, x.OccurredAtUtc }).HasDatabaseName("IX_Audit_Actor_Time");
    }
}
