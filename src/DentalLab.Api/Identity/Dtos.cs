// M04: request contracts (DTOs are NOT domain entities — mass assignment is allowlisted
// per endpoint by binding exactly these shapes).

namespace DentalLab.Api.Identity;

public sealed record RegisterRequest(string UserName, string Email, string Password);
public sealed record LoginRequest(string UserOrEmail, string Password, Guid? OrganizationId);
public sealed record PasswordResetRequest(string Email);
public sealed record PasswordResetConfirm(string Email, string Token, string NewPassword);
public sealed record EmailConfirmRequest(string Email);
public sealed record EmailConfirm(string UserId, string Token);
public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);
// M36: OTP login (mobile + national code + one-time code). Purpose is server-allowlisted;
// OrganizationId mirrors LoginRequest selection semantics.
public sealed record OtpRequestRequest(string Mobile, string NationalCode, string Purpose);
public sealed record OtpVerifyRequest(string Mobile, string NationalCode, string Code, Guid? OrganizationId);
public sealed record OtpLinkRequest(string Mobile, string NationalCode, string Code);
// M37: email OTP login (address + one-time code). Purpose is server-allowlisted;
// OrganizationId mirrors LoginRequest selection semantics.
public sealed record EmailOtpRequestRequest(string Email, string Purpose);
public sealed record EmailOtpVerifyRequest(string Email, string Code, Guid? OrganizationId);
public sealed record EmailChangeRequestRequest(string NewEmail);
public sealed record EmailChangeVerifyRequest(string NewEmail, string Code);
public sealed record CreateOrganizationRequest(string LegalName, string TimeZone);
public sealed record CreateBranchRequest(string Name, string? Code = null);

public sealed record UpdateBranchRequest(string Name, string? Code, string? ContactName, string? Phone, string? Address);
public sealed record TransferOwnershipRequest(Guid TargetMembershipId);
public sealed record InviteRequest(string Email, List<Guid> RoleIds, Guid? ClinicId = null);
public sealed record AcceptInviteRequest(string Token, string UserName, string Password);
public sealed record SuspendRequest(string Reason);
public sealed record SetRolesRequest(List<Guid> RoleIds);
public sealed record SetBranchRequest(Guid? BranchId);
public sealed record UpdateHomeLayoutRequest(List<string>? ShortcutIds);
public sealed record CreateSkillRequest(string Name);
public sealed record GrantSkillRequest(Guid SkillId, string? Level);
public sealed record AddCredentialRequest(string Name, DateOnly? ExpiresAt);
public sealed record CreateLeaveRequest(string Kind, DateOnly FromDate, DateOnly ToDate, string? Reason);
public sealed record ReviewLeaveRequest(string? Note);
public sealed record RoleUpsertRequest(string Name);
public sealed record SetPermissionsRequest(List<string> Permissions);
public sealed record AuditQuery(Guid? OrgId, string? Action, DateTimeOffset? From, DateTimeOffset? To, int Page, int PageSize, string? Actor = null, string? ResourceKind = null, string? ResourceId = null);
