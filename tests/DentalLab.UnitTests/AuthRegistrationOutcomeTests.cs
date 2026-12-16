// Registration must tell the caller whether a confirmation email will actually
// be sent; the install with no SMTP provider auto-confirms and must not promise
// a link. Also locks the stable codes the client maps to localized copy.

using DentalLab.Application.Audit;
using DentalLab.Application.Delivery;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;

namespace DentalLab.UnitTests;

public sealed class AuthRegistrationOutcomeTests
{
    private const string Pw = "Str0ngPassw0rd!";

    [Fact]
    public async Task Register_reports_confirmation_required_when_email_can_be_delivered()
    {
        var users = new FakeUsers();
        var auth = Build(users, canDeliverEmail: true, requireConfirmation: true);

        var created = await auth.RegisterWithOutcomeAsync("owner", "owner@lab.test", Pw);

        Assert.True(created.IsSuccess);
        Assert.True(created.Value.ConfirmationRequired);
        Assert.False(users.LastEmailConfirmed);
    }

    [Fact]
    public async Task Register_auto_confirms_and_reports_no_confirmation_when_email_is_unavailable()
    {
        var users = new FakeUsers();
        var auth = Build(users, canDeliverEmail: false, requireConfirmation: true);

        var created = await auth.RegisterWithOutcomeAsync("owner", "owner@lab.test", Pw);

        Assert.True(created.IsSuccess);
        Assert.False(created.Value.ConfirmationRequired);
        Assert.True(users.LastEmailConfirmed);
    }

    [Fact]
    public async Task Register_auto_confirms_when_confirmation_is_disabled()
    {
        var users = new FakeUsers();
        var auth = Build(users, canDeliverEmail: true, requireConfirmation: false);

        var created = await auth.RegisterWithOutcomeAsync("owner", "owner@lab.test", Pw);

        Assert.True(created.IsSuccess);
        Assert.False(created.Value.ConfirmationRequired);
        Assert.True(users.LastEmailConfirmed);
    }

    [Fact]
    public async Task Legacy_register_path_returns_the_same_user_id()
    {
        var users = new FakeUsers();
        var auth = Build(users, canDeliverEmail: false, requireConfirmation: true);

        var created = await auth.RegisterAsync("owner", "owner@lab.test", Pw);

        Assert.True(created.IsSuccess);
        Assert.Equal(users.NextUserId, created.Value);
    }

    [Fact]
    public void Lockout_code_is_distinct_and_names_wait_and_recovery()
    {
        var error = Errors.AuthenticationLocked();

        Assert.Equal("authentication.locked", error.Code);
        Assert.NotEqual(Errors.AuthenticationFailed().Code, error.Code);
        Assert.Contains("10 minutes", error.Message);
        Assert.Contains("reset your password", error.Message);
    }

    [Fact]
    public void Token_failures_have_their_own_codes_not_field_validation()
    {
        Assert.Equal("auth.reset-token-invalid", Errors.ResetTokenInvalid().Code);
        Assert.Equal("auth.confirm-token-invalid", Errors.ConfirmTokenInvalid().Code);
        Assert.NotEqual(Errors.Validation("x").Code, Errors.ResetTokenInvalid().Code);
        Assert.NotEqual(Errors.Validation("x").Code, Errors.ConfirmTokenInvalid().Code);
    }

    private static AuthService Build(FakeUsers users, bool canDeliverEmail, bool requireConfirmation) =>
        new(
            users,
            null!, null!, null!, null!, null!, null!,
            new FakeAudit(),
            new FakeUnitOfWork(),
            null!, null!, null!, null!,
            new FakeGate(canDeliverEmail),
            new AuthOptions { RequireEmailConfirmation = requireConfirmation });

    private sealed class FakeUsers : IUserAccounts
    {
        public Guid NextUserId { get; } = Guid.NewGuid();
        public bool LastEmailConfirmed { get; private set; }

        public Task<UserRef?> FindByNameAsync(string userName, CancellationToken ct = default) =>
            Task.FromResult<UserRef?>(null);

        public Task<UserRef?> FindByEmailAsync(string email, CancellationToken ct = default) =>
            Task.FromResult<UserRef?>(null);

        public Task<UserRef?> FindByIdAsync(Guid userId, CancellationToken ct = default) =>
            Task.FromResult<UserRef?>(null);

        public Task<Result<Guid>> CreateAsync(
            string userName, string email, string password, bool emailConfirmed, CancellationToken ct = default)
        {
            LastEmailConfirmed = emailConfirmed;
            return Task.FromResult(Result<Guid>.Ok(NextUserId));
        }

        public Task<bool> CheckPasswordAsync(Guid userId, string password, CancellationToken ct = default) =>
            Task.FromResult(false);

        public Task RecordFailedLoginAsync(Guid userId, CancellationToken ct = default) => Task.CompletedTask;

        public Task ResetFailedLoginAsync(Guid userId, CancellationToken ct = default) => Task.CompletedTask;

        public Task<bool> IsLockedOutAsync(Guid userId, CancellationToken ct = default) => Task.FromResult(false);

        public Task<Result> ResetPasswordAsync(Guid userId, string newPassword, CancellationToken ct = default) =>
            Task.FromResult(Result.Ok());

        public Task<Result> ChangePasswordAsync(
            Guid userId, string current, string next, CancellationToken ct = default) =>
            Task.FromResult(Result.Ok());

        public Task<Result> SetEmailAsync(Guid userId, string newEmail, CancellationToken ct = default) =>
            Task.FromResult(Result.Ok());

        public Task SetEmailConfirmedAsync(Guid userId, CancellationToken ct = default) => Task.CompletedTask;

        public Task<string> IssueSecurityTokenAsync(
            Guid userId, string purpose, TimeSpan ttl, CancellationToken ct = default) =>
            Task.FromResult("token");

        public Task<bool> RedeemSecurityTokenAsync(
            Guid userId, string purpose, string token, CancellationToken ct = default) =>
            Task.FromResult(false);

        public Task<UserRef?> FindByMobileAsync(string mobileE164, CancellationToken ct = default) =>
            Task.FromResult<UserRef?>(null);

        public Task<string?> GetNationalCodeHashAsync(Guid userId, CancellationToken ct = default) =>
            Task.FromResult<string?>(null);

        public Task<Result> SetIdentityBindingAsync(
            Guid userId, string mobileE164, string nationalCodeHash, DateTimeOffset verifiedAt,
            CancellationToken ct = default) => Task.FromResult(Result.Ok());
    }

    private sealed class FakeAudit : IAuditWriter
    {
        public Task WriteAsync(
            Guid tenantId, string actorKind, string actorId, string action,
            string resourceKind, string resourceId, string outcome,
            string? detail = null, string? reason = null, Guid? correlationId = null,
            CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;

        public Task<IUnitOfWorkTransaction> BeginTransactionAsync(
            System.Data.IsolationLevel isolation, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }

    private sealed class FakeGate(bool canDeliver) : IDeliveryGate
    {
        public bool CanDeliver(DeliveryChannel channel, out string? reason)
        {
            reason = canDeliver ? null : "email is not configured";
            return canDeliver;
        }

        public string ProviderFor(DeliveryChannel channel) => "test";
    }
}
