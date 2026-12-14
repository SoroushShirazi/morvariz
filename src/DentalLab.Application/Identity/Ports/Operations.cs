// M04: shared operation ports (unit of work + sender seams + JWT).

using DentalLab.Domain.Identity;

namespace DentalLab.Application.Identity.Ports;

public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken ct = default);

    /// <summary>Opens an explicit transaction (INV-1: serializable allocation paths).
    /// Rollback on dispose unless committed. Implementations must not widen ambient scope.</summary>
    Task<IUnitOfWorkTransaction> BeginTransactionAsync(
        System.Data.IsolationLevel isolation, CancellationToken ct = default);
}

public interface IUnitOfWorkTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken ct = default);
}

public interface IJwtIssuer
{
    (string Token, DateTimeOffset ExpiresAt) IssueAccessToken(
        Guid userId, Membership membership, IReadOnlyList<string> permissions, Guid? portalClinicId = null);

    /// <summary>
    /// Limited token for authenticated users WITHOUT any membership (fresh signups).
    /// Carries no org, no permissions; accepted ONLY on [AllowMemberless] endpoints
    /// (currently: first-organization creation). Never a substitute for membership.
    /// </summary>
    (string Token, DateTimeOffset ExpiresAt) IssueMemberlessToken(Guid userId);
}

/// <summary>User-token delivery seam (invites, resets, confirmations).
/// Production NEVER logs raw tokens; dev inbox persists them to a GITIGNORED local dir.</summary>
public interface IUserTokenSender
{
    Task SendInviteAsync(string email, string orgName, Guid invitationId, string acceptToken, CancellationToken ct = default);
    Task SendResetAsync(string email, Guid userId, string resetToken, CancellationToken ct = default);
    Task SendEmailConfirmAsync(string email, Guid userId, string confirmToken, CancellationToken ct = default);
}

/// <summary>SMS delivery seam (OTP codes only). Production implementations must
/// come from an approved provider with credentials; raw codes never enter logs.
/// Absence of a provider must fail fast, never silently pretend delivery.</summary>
public interface ISmsSender
{
    Task SendOtpAsync(string mobileE164, string code, CancellationToken ct = default);
}

/// <summary>Email OTP delivery seam (verification codes only — not the
/// token-link sender above). Same fail-fast contract as SMS: no provider
/// means an explicit operational error, never a silent pretend-delivery.</summary>
public interface IEmailOtpSender
{
    Task SendOtpAsync(string email, string code, CancellationToken ct = default);
}
