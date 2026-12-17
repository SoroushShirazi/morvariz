// M04: identity/org ports (Clean Architecture — Application owns the seams, Infrastructure implements).
// Every mutation port participates in the caller's unit of work (single DbContext, ADR-0008 M04 amendment).

using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Identity.Ports;

public sealed record UserRef(Guid UserId, string UserName, string Email, bool EmailConfirmed, bool LockedOut, bool MobileVerified = false);

public interface IUserAccounts
{
    Task<UserRef?> FindByNameAsync(string userName, CancellationToken ct = default);
    Task<UserRef?> FindByEmailAsync(string email, CancellationToken ct = default);
    Task<UserRef?> FindByIdAsync(Guid userId, CancellationToken ct = default);
    Task<Domain.Common.Result<Guid>> CreateAsync(string userName, string email, string password, bool emailConfirmed, CancellationToken ct = default);
    Task<bool> CheckPasswordAsync(Guid userId, string password, CancellationToken ct = default);
    Task RecordFailedLoginAsync(Guid userId, CancellationToken ct = default);
    Task ResetFailedLoginAsync(Guid userId, CancellationToken ct = default);
    Task<bool> IsLockedOutAsync(Guid userId, CancellationToken ct = default);
    Task<Domain.Common.Result> ResetPasswordAsync(Guid userId, string newPassword, CancellationToken ct = default);
    Task<Domain.Common.Result> ChangePasswordAsync(Guid userId, string current, string next, CancellationToken ct = default);
    /// <summary>Phase 10 Identity Center: replace the login/recovery email after a
    /// verified ownership challenge. Fails when the address belongs to another account.</summary>
    Task<Domain.Common.Result> SetEmailAsync(Guid userId, string newEmail, CancellationToken ct = default);
    Task SetEmailConfirmedAsync(Guid userId, CancellationToken ct = default);
    Task<string> IssueSecurityTokenAsync(Guid userId, string purpose, TimeSpan ttl, CancellationToken ct = default);
    Task<bool> RedeemSecurityTokenAsync(Guid userId, string purpose, string token, CancellationToken ct = default);

    /// <summary>M36: account-level OTP identity. Mobile lookup only matches VERIFIED
    /// bindings (link flow sets them); hashes never leave the store as plaintext.</summary>
    Task<UserRef?> FindByMobileAsync(string mobileE164, CancellationToken ct = default);
    Task<string?> GetNationalCodeHashAsync(Guid userId, CancellationToken ct = default);
    Task<Domain.Common.Result> SetIdentityBindingAsync(
        Guid userId, string mobileE164, string nationalCodeHash, DateTimeOffset verifiedAt,
        CancellationToken ct = default);
}

public interface IMembershipStore
{
    Task<Membership?> GetAsync(Guid membershipId, CancellationToken ct = default);
    Task<List<Membership>> ListByOrgAsync(Guid orgId, CancellationToken ct = default);
    Task<List<Membership>> ListActiveByUserAsync(Guid userId, CancellationToken ct = default);
    Task<Membership?> FindActiveAsync(Guid userId, Guid orgId, CancellationToken ct = default);
    /// <summary>B72: org-scoped search by member name/email (joins identity users)
    /// with optional status filter. Bounded by the org's roster.</summary>
    Task<List<Membership>> SearchAsync(Guid orgId, string? query, MembershipStatus? status, CancellationToken ct = default);
    Task AddAsync(Membership membership, CancellationToken ct = default);
    Task UpdateAsync(Membership membership, CancellationToken ct = default);
    Task<int> CountActiveOwnersAsync(Guid orgId, Guid excludeMembershipId, CancellationToken ct = default);
    Task<List<string>> GetPermissionsAsync(Guid membershipId, CancellationToken ct = default);
    Task<bool> IsOwnerAsync(Guid membershipId, CancellationToken ct = default);
}

public interface IHomeLayoutStore
{
    Task<MemberHomeLayout?> GetAsync(Guid membershipId, CancellationToken ct = default);
    Task AddAsync(MemberHomeLayout layout, CancellationToken ct = default);
    Task UpdateAsync(MemberHomeLayout layout, CancellationToken ct = default);
}

public interface ILeaveRequestStore
{
    Task<LeaveRequest?> GetAsync(Guid requestId, CancellationToken ct = default);
    Task<List<LeaveRequest>> ListByOrgAsync(Guid orgId, CancellationToken ct = default);
    Task<List<LeaveRequest>> ListByMemberAsync(Guid orgId, Guid membershipId, CancellationToken ct = default);
    Task AddAsync(LeaveRequest request, CancellationToken ct = default);
    Task UpdateAsync(LeaveRequest request, CancellationToken ct = default);
}

public interface ISkillStore
{
    Task<Skill?> GetAsync(Guid skillId, CancellationToken ct = default);
    Task<List<Skill>> ListByOrgAsync(Guid orgId, CancellationToken ct = default);
    Task<bool> NameExistsAsync(Guid orgId, string name, CancellationToken ct = default);
    Task AddAsync(Skill skill, CancellationToken ct = default);
    Task<List<MemberSkill>> ListMemberSkillsAsync(Guid orgId, Guid membershipId, CancellationToken ct = default);
    Task AddMemberSkillAsync(MemberSkill grant, CancellationToken ct = default);
    Task RemoveMemberSkillAsync(MemberSkill grant, CancellationToken ct = default);
    Task<List<MemberCredential>> ListCredentialsAsync(Guid orgId, Guid membershipId, CancellationToken ct = default);
    Task AddCredentialAsync(MemberCredential credential, CancellationToken ct = default);
    Task RemoveCredentialAsync(MemberCredential credential, CancellationToken ct = default);
    Task<MemberCredential?> GetCredentialAsync(Guid credentialId, CancellationToken ct = default);
}

public interface IOrganizationStore
{
    Task<Organization?> GetAsync(Guid orgId, CancellationToken ct = default);
    Task<bool> NameExistsAsync(string legalName, CancellationToken ct = default);
    Task AddAsync(Organization org, CancellationToken ct = default);
    Task UpdateAsync(Organization org, CancellationToken ct = default);
    Task<List<Branch>> ListBranchesAsync(Guid orgId, CancellationToken ct = default);
    Task<Branch?> GetBranchAsync(Guid branchId, CancellationToken ct = default);
    Task<bool> BranchNameExistsAsync(Guid orgId, string name, CancellationToken ct = default);
    Task<bool> BranchCodeExistsAsync(Guid orgId, string code, Guid? excludeId = null, CancellationToken ct = default);
    Task AddBranchAsync(Branch branch, CancellationToken ct = default);
    Task UpdateBranchAsync(Branch branch, CancellationToken ct = default);
}

public interface IRoleStore
{
    Task<OrgRole?> GetAsync(Guid roleId, CancellationToken ct = default);
    Task<List<OrgRole>> ListByOrgAsync(Guid orgId, CancellationToken ct = default);
    Task<bool> NameExistsAsync(Guid orgId, string name, CancellationToken ct = default);
    Task AddAsync(OrgRole role, CancellationToken ct = default);
    Task UpdateAsync(OrgRole role, CancellationToken ct = default);
    Task DeleteAsync(OrgRole role, CancellationToken ct = default);
    Task<bool> HasGrantsAsync(Guid roleId, CancellationToken ct = default);
    Task<List<string>> GetPermissionsAsync(Guid roleId, CancellationToken ct = default);
    Task SetPermissionsAsync(Guid roleId, IEnumerable<string> permissions, CancellationToken ct = default);
    Task<List<Guid>> GetMemberRoleIdsAsync(Guid membershipId, CancellationToken ct = default);
    Task<List<Guid>> ListMembershipIdsByRoleAsync(Guid roleId, CancellationToken ct = default);
    // Phase 295: member counts per role for the permission-group directory.
    // Single grouped query, org-scoped via the role rows (no N+1 per role).
    Task<Dictionary<Guid, int>> CountGrantsByOrgAsync(Guid orgId, CancellationToken ct = default);
    Task SetMemberRolesAsync(Guid membershipId, IEnumerable<Guid> roleIds, CancellationToken ct = default);
}

public interface IInvitationStore
{
    Task AddAsync(Invitation invitation, CancellationToken ct = default);
    Task<Invitation?> GetByHashAsync(string tokenHash, CancellationToken ct = default);
    Task<Invitation?> GetAsync(Guid invitationId, CancellationToken ct = default);
    Task<List<Invitation>> ListPendingByOrgAsync(Guid orgId, CancellationToken ct = default);
    Task<List<Invitation>> ListByOrgAsync(Guid orgId, CancellationToken ct = default);
    Task UpdateAsync(Invitation invitation, CancellationToken ct = default);
}

/// <summary>G06-S1: clinic-scope records for dentist-portal memberships.
/// One row per membership; queried per request by the membership middleware.</summary>
public interface IDentistPortalScopeStore
{
    Task<DentistPortalScope?> GetByMembershipAsync(Guid membershipId, CancellationToken ct = default);
    /// <summary>Feature 37: active portal recipients for one clinic. Membership
    /// state is rechecked before any notification is written.</summary>
    Task<List<DentistPortalScope>> ListByClinicAsync(Guid orgId, Guid clinicId, CancellationToken ct = default);
    Task AddAsync(DentistPortalScope scope, CancellationToken ct = default);
}

public interface IPortalNotificationPreferenceStore
{
    Task<PortalNotificationPreference?> GetAsync(Guid membershipId, CancellationToken ct = default);
    Task AddAsync(PortalNotificationPreference preference, CancellationToken ct = default);
    Task UpdateAsync(PortalNotificationPreference preference, CancellationToken ct = default);
}

public interface IRefreshTokenStore
{
    Task AddAsync(RefreshToken token, CancellationToken ct = default);
    Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken ct = default);
    Task UpdateAsync(RefreshToken token, CancellationToken ct = default);
    /// <summary>Revoke every still-active token for the account. Idempotent bulk
    /// update: returns the number of rows revoked, and never races a rotation save.</summary>
    Task<int> RevokeAllForUserAsync(Guid userId, CancellationToken ct = default);
    /// <summary>Phase 10 Identity Center: list my sessions. Ordered newest-first by
    /// the service; the store returns the raw rows (hashes never leave the server).</summary>
    Task<List<RefreshToken>> ListByUserAsync(Guid userId, CancellationToken ct = default);
}

public interface IOtpChallengeStore
{
    Task AddAsync(DentalLab.Domain.Identity.OtpChallenge challenge, CancellationToken ct = default);
    Task<DentalLab.Domain.Identity.OtpChallenge?> FindLatestAsync(string mobileE164, string purpose, CancellationToken ct = default);
    Task<DentalLab.Domain.Identity.OtpChallenge?> FindLatestByEmailAsync(string email, string purpose, CancellationToken ct = default);
    Task UpdateAsync(DentalLab.Domain.Identity.OtpChallenge challenge, CancellationToken ct = default);
}
