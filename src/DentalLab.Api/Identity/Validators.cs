// M04: FIRST real FluentValidation use (A4/A8). Password rules mirror Identity options
// (10+, digit, lower, upper) so API and store never disagree about acceptability.

using FluentValidation;

namespace DentalLab.Api.Identity;

public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.UserName).NotEmpty().MinimumLength(3).MaximumLength(100);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(320);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(10).MaximumLength(128)
            .Matches("[0-9]").WithMessage("Password must contain a digit.")
            .Matches("[a-z]").WithMessage("Password must contain a lowercase letter.")
            .Matches("[A-Z]").WithMessage("Password must contain an uppercase letter.");
    }
}

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.UserOrEmail).NotEmpty().MaximumLength(320);
        RuleFor(x => x.Password).NotEmpty();
    }
}

public sealed class PasswordResetRequestValidator : AbstractValidator<PasswordResetRequest>
{
    public PasswordResetRequestValidator() => RuleFor(x => x.Email).NotEmpty().EmailAddress();
}

public sealed class PasswordResetConfirmValidator : AbstractValidator<PasswordResetConfirm>
{
    public PasswordResetConfirmValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Token).NotEmpty();
        RuleFor(x => x.NewPassword).NotEmpty().MinimumLength(10).MaximumLength(128)
            .Matches("[0-9]").Matches("[a-z]").Matches("[A-Z]");
    }
}

public sealed class EmailConfirmRequestValidator : AbstractValidator<EmailConfirmRequest>
{
    public EmailConfirmRequestValidator() => RuleFor(x => x.Email).NotEmpty().EmailAddress();
}

public sealed class EmailConfirmValidator : AbstractValidator<EmailConfirm>
{
    public EmailConfirmValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Token).NotEmpty();
    }
}

public sealed class OtpRequestRequestValidator : AbstractValidator<OtpRequestRequest>
{
    public OtpRequestRequestValidator()
    {
        RuleFor(x => x.Mobile).NotEmpty().MaximumLength(32);
        RuleFor(x => x.NationalCode).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Purpose).NotEmpty().MaximumLength(32);
    }
}

public sealed class OtpVerifyRequestValidator : AbstractValidator<OtpVerifyRequest>
{
    public OtpVerifyRequestValidator()
    {
        RuleFor(x => x.Mobile).NotEmpty().MaximumLength(32);
        RuleFor(x => x.NationalCode).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(16);
    }
}

public sealed class OtpLinkRequestValidator : AbstractValidator<OtpLinkRequest>
{
    public OtpLinkRequestValidator()
    {
        RuleFor(x => x.Mobile).NotEmpty().MaximumLength(32);
        RuleFor(x => x.NationalCode).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(16);
    }
}

public sealed class EmailOtpRequestRequestValidator : AbstractValidator<EmailOtpRequestRequest>
{
    public EmailOtpRequestRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(320);
        RuleFor(x => x.Purpose).NotEmpty().MaximumLength(32);
    }
}

public sealed class EmailOtpVerifyRequestValidator : AbstractValidator<EmailOtpVerifyRequest>
{
    public EmailOtpVerifyRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(320);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(16);
    }
}

public sealed class EmailChangeRequestRequestValidator : AbstractValidator<EmailChangeRequestRequest>
{
    public EmailChangeRequestRequestValidator() =>
        RuleFor(x => x.NewEmail).NotEmpty().EmailAddress().MaximumLength(320);
}

public sealed class EmailChangeVerifyRequestValidator : AbstractValidator<EmailChangeVerifyRequest>
{
    public EmailChangeVerifyRequestValidator()
    {
        RuleFor(x => x.NewEmail).NotEmpty().EmailAddress().MaximumLength(320);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(16);
    }
}

public sealed class ChangePasswordValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty();
        RuleFor(x => x.NewPassword).NotEmpty().MinimumLength(10).MaximumLength(128)
            .Matches("[0-9]").Matches("[a-z]").Matches("[A-Z]")
            .NotEqual(x => x.CurrentPassword).WithMessage("New password must differ.");
    }
}

public sealed class CreateOrganizationValidator : AbstractValidator<CreateOrganizationRequest>
{
    public CreateOrganizationValidator()
    {
        RuleFor(x => x.LegalName).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.TimeZone).Cascade(CascadeMode.Stop).NotEmpty().Must(BeKnownTimeZone)
            .WithMessage("Unknown time zone.");
    }

    private static bool BeKnownTimeZone(string? tz)
    {
        if (string.IsNullOrWhiteSpace(tz)) return false;
        try { TimeZoneInfo.FindSystemTimeZoneById(tz); return true; }
        catch (TimeZoneNotFoundException) { return false; }
        catch (InvalidTimeZoneException) { return false; }
    }
}

public sealed class CreateBranchValidator : AbstractValidator<CreateBranchRequest>
{
    public CreateBranchValidator() => RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(200);
}

public sealed class UpdateBranchValidator : AbstractValidator<UpdateBranchRequest>
{
    public UpdateBranchValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MinimumLength(1).MaximumLength(200);
        RuleFor(x => x.Code).MaximumLength(32);
        RuleFor(x => x.ContactName).MaximumLength(200);
        RuleFor(x => x.Phone).MaximumLength(50);
        RuleFor(x => x.Address).MaximumLength(500);
    }
}

public sealed class TransferOwnershipValidator : AbstractValidator<TransferOwnershipRequest>
{
    public TransferOwnershipValidator() => RuleFor(x => x.TargetMembershipId).NotEmpty();
}

public sealed class InviteValidator : AbstractValidator<InviteRequest>
{
    public InviteValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(320);
        RuleFor(x => x.RoleIds).NotNull();
        RuleFor(x => x.ClinicId).Must(id => id != Guid.Empty).When(x => x.ClinicId.HasValue)
            .WithMessage("Unknown clinic.");
    }
}

public sealed class AcceptInviteValidator : AbstractValidator<AcceptInviteRequest>
{
    public AcceptInviteValidator()
    {
        RuleFor(x => x.Token).NotEmpty();
        RuleFor(x => x.UserName).NotEmpty().MinimumLength(3).MaximumLength(100);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(10).MaximumLength(128)
            .Matches("[0-9]").Matches("[a-z]").Matches("[A-Z]");
    }
}

public sealed class SuspendValidator : AbstractValidator<SuspendRequest>
{
    public SuspendValidator() => RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
}

public sealed class SetRolesValidator : AbstractValidator<SetRolesRequest>
{
    public SetRolesValidator() => RuleFor(x => x.RoleIds).NotNull();
}

public sealed class RoleUpsertValidator : AbstractValidator<RoleUpsertRequest>
{
    public RoleUpsertValidator() => RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(100);
}

public sealed class SetPermissionsValidator : AbstractValidator<SetPermissionsRequest>
{
    public SetPermissionsValidator() => RuleFor(x => x.Permissions).NotNull();
}

public sealed class AuditQueryValidator : AbstractValidator<AuditQuery>
{
    public AuditQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
