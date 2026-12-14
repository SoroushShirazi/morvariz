// Phase 36: customer account application service. The Clinic is the customer
// master; this service owns only CRM lifecycle, verification, code and owner
// metadata plus append-only history. No Case/portal/quality authority is moved.

using DentalLab.Application.Audit;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Crm;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Crm;

public sealed record CustomerAccountListRowDetails(
    Guid AccountId, Guid ClinicId, string ClinicName, bool ClinicIsActive,
    string AccountType, string? CustomerCode, string Status, string VerificationState,
    Guid? OwnerMembershipId, DateTimeOffset UpdatedAtUtc);

public sealed record CustomerAccountListResult(
    IReadOnlyList<CustomerAccountListRowDetails> Items, int Total);

public sealed record CustomerAccountEventDetails(
    Guid EventId, string EventType, string? FromValue, string? ToValue, string? Note,
    Guid ActorMembershipId, DateTimeOffset CreatedAtUtc);

public sealed record CustomerAccountDuplicateDetails(
    Guid AccountId, Guid ClinicId, string ClinicName, string Reasons);

public sealed record CustomerAccountDetails(
    Guid AccountId, Guid ClinicId, string ClinicName, bool ClinicIsActive,
    string AccountType, string? CustomerCode, string Status, string VerificationState,
    Guid? OwnerMembershipId, DateTimeOffset? ActivatedAtUtc, DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc, IReadOnlyList<CustomerAccountDuplicateDetails> Duplicates,
    IReadOnlyList<CustomerAccountEventDetails> History);

public sealed class CustomerAccountService(
    ICustomerAccountStore accounts,
    IClinicStore clinics,
    IMembershipStore memberships,
    IOrganizationStore orgs,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private const int HistoryCap = 50;
    private const int DuplicateCap = 5;

    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    private static string? BlankToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string NormalizeName(string value) =>
        new(value.Trim().ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());

    private static string NormalizePhone(string value) =>
        new(value.Where(char.IsDigit).ToArray());

    private static bool TryParseStatus(string? value, out CustomerAccountStatus status) =>
        Enum.TryParse(value, ignoreCase: true, out status) && Enum.IsDefined(status);

    private static bool TryParseType(string? value, out CustomerAccountType type) =>
        Enum.TryParse(value, ignoreCase: true, out type) && Enum.IsDefined(type);

    private static bool TryParseVerification(string? value,
        out CustomerAccountVerification verification) =>
        Enum.TryParse(value, ignoreCase: true, out verification) && Enum.IsDefined(verification);

    private async Task<Result<(CustomerAccount Account, Clinic Clinic)>> LoadAsync(
        MembershipContext ctx, Guid accountId, CancellationToken ct)
    {
        var account = await accounts.GetAsync(accountId, ct);
        if (account is null || account.OrgId != ctx.OrgId)
            return Result<(CustomerAccount, Clinic)>.Fail(
                Errors.NotFound("customer-account", accountId.ToString()));
        var clinic = await clinics.GetAsync(account.ClinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result<(CustomerAccount, Clinic)>.Fail(
                Errors.NotFound("customer-account", accountId.ToString()));
        return Result<(CustomerAccount, Clinic)>.Ok((account, clinic));
    }

    private async Task<IReadOnlyList<CustomerAccountDuplicateDetails>> DuplicatesAsync(
        Guid orgId, CustomerAccount account, Clinic clinic, CancellationToken ct)
    {
        var rows = await accounts.SearchDuplicatesAsync(orgId, account.CustomerCode,
            clinic.Name, clinic.Email, clinic.Phone, account.AccountId, DuplicateCap + 5, ct);
        var results = new List<CustomerAccountDuplicateDetails>();
        foreach (var row in rows)
        {
            var reasons = new List<string>();
            if (!string.IsNullOrWhiteSpace(account.CustomerCode)
                && !string.IsNullOrWhiteSpace(row.Account.CustomerCode)
                && string.Equals(account.CustomerCode, row.Account.CustomerCode,
                    StringComparison.OrdinalIgnoreCase))
                reasons.Add("customer-code");
            if (NormalizeName(clinic.Name) == NormalizeName(row.Clinic.Name))
                reasons.Add("name");
            if (!string.IsNullOrWhiteSpace(clinic.Email)
                && !string.IsNullOrWhiteSpace(row.Clinic.Email)
                && string.Equals(clinic.Email, row.Clinic.Email,
                    StringComparison.OrdinalIgnoreCase))
                reasons.Add("email");
            if (!string.IsNullOrWhiteSpace(clinic.Phone)
                && !string.IsNullOrWhiteSpace(row.Clinic.Phone)
                && NormalizePhone(clinic.Phone) == NormalizePhone(row.Clinic.Phone))
                reasons.Add("phone");
            if (reasons.Count == 0) continue;
            results.Add(new CustomerAccountDuplicateDetails(row.Account.AccountId,
                row.Clinic.ClinicId, row.Clinic.Name, string.Join(",", reasons)));
            if (results.Count >= DuplicateCap) break;
        }
        return results;
    }

    private async Task<CustomerAccountDetails> DetailsAsync(Guid orgId, CustomerAccount account,
        Clinic clinic, CancellationToken ct)
    {
        var events = await accounts.ListEventsAsync(orgId, account.AccountId, HistoryCap, ct);
        var duplicates = await DuplicatesAsync(orgId, account, clinic, ct);
        return new CustomerAccountDetails(account.AccountId, account.ClinicId, clinic.Name,
            clinic.IsActive, account.AccountType.ToString(), account.CustomerCode,
            account.Status.ToString(), account.VerificationState.ToString(),
            account.OwnerMembershipId, account.ActivatedAtUtc, account.CreatedAtUtc,
            account.UpdatedAtUtc, duplicates,
            events.Select(e => new CustomerAccountEventDetails(e.EventId, e.EventType,
                e.FromValue, e.ToValue, e.Note, e.ActorMembershipId, e.CreatedAtUtc)).ToList());
    }

    public async Task<Result<CustomerAccountDetails>> GetAsync(MembershipContext ctx,
        Guid accountId, CancellationToken ct = default)
    {
        if (!ctx.Has("crm.read")) return Result<CustomerAccountDetails>.Fail(Errors.Forbidden());
        var loaded = await LoadAsync(ctx, accountId, ct);
        if (loaded.IsFailure) return Result<CustomerAccountDetails>.Fail(loaded.Error);
        return Result<CustomerAccountDetails>.Ok(await DetailsAsync(ctx.OrgId,
            loaded.Value.Account, loaded.Value.Clinic, ct));
    }

    public async Task<Result<CustomerAccountDetails>> GetByClinicAsync(MembershipContext ctx,
        Guid clinicId, CancellationToken ct = default)
    {
        if (!ctx.Has("crm.read")) return Result<CustomerAccountDetails>.Fail(Errors.Forbidden());
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result<CustomerAccountDetails>.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        var account = await accounts.GetByClinicAsync(ctx.OrgId, clinicId, ct);
        if (account is null)
            return Result<CustomerAccountDetails>.Fail(
                Errors.NotFound("customer-account", clinicId.ToString()));
        return Result<CustomerAccountDetails>.Ok(await DetailsAsync(ctx.OrgId, account, clinic, ct));
    }

    public async Task<Result<CustomerAccountListResult>> ListAsync(MembershipContext ctx,
        string? query, string? status, int page, int pageSize, CancellationToken ct = default)
    {
        if (!ctx.Has("crm.read")) return Result<CustomerAccountListResult>.Fail(Errors.Forbidden());
        CustomerAccountStatus? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!TryParseStatus(status, out var parsed))
                return Result<CustomerAccountListResult>.Fail(
                    Errors.Validation("Unknown customer account status."));
            parsedStatus = parsed;
        }
        page = page <= 0 ? 1 : page;
        pageSize = pageSize is < 1 or > 200 ? 50 : pageSize;
        var result = await accounts.SearchAsync(ctx.OrgId, query, parsedStatus, page, pageSize, ct);
        return Result<CustomerAccountListResult>.Ok(new CustomerAccountListResult(
            result.Items.Select(row => new CustomerAccountListRowDetails(row.Account.AccountId,
                row.Clinic.ClinicId, row.Clinic.Name, row.Clinic.IsActive,
                row.Account.AccountType.ToString(), row.Account.CustomerCode,
                row.Account.Status.ToString(), row.Account.VerificationState.ToString(),
                row.Account.OwnerMembershipId, row.Account.UpdatedAtUtc)).ToList(),
            result.Total));
    }

    public async Task<Result<CustomerAccountDetails>> UpdateAsync(MembershipContext ctx,
        Guid accountId, string? customerCode, string? accountType, CancellationToken ct = default)
    {
        if (!ctx.Has("crm.write")) return Result<CustomerAccountDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CustomerAccountDetails>.Fail(writable.Error);
        var loaded = await LoadAsync(ctx, accountId, ct);
        if (loaded.IsFailure) return Result<CustomerAccountDetails>.Fail(loaded.Error);
        var (account, clinic) = loaded.Value;

        var code = BlankToNull(customerCode);
        if (code is { Length: > 40 })
            return Result<CustomerAccountDetails>.Fail(
                Errors.Validation("Customer code is limited to 40 characters."));
        if (!TryParseType(accountType, out var parsedType))
            return Result<CustomerAccountDetails>.Fail(
                Errors.Validation("Account type must be Clinic or ClinicGroup."));
        if (account.Status == CustomerAccountStatus.Closed && code is not null
            && !string.Equals(code, account.CustomerCode, StringComparison.OrdinalIgnoreCase))
            return Result<CustomerAccountDetails>.Fail(
                Errors.Conflict("A closed account cannot change its customer code."));
        if (code is not null && !string.Equals(code, account.CustomerCode,
                StringComparison.OrdinalIgnoreCase)
            && await accounts.CodeExistsAsync(ctx.OrgId, code, accountId, ct))
            return Result<CustomerAccountDetails>.Fail(
                Errors.Conflict("Another customer account already uses this customer code."));

        var codeChanged = !string.Equals(code, account.CustomerCode, StringComparison.Ordinal);
        var typeChanged = parsedType != account.AccountType;
        if (!codeChanged && !typeChanged)
            return Result<CustomerAccountDetails>.Ok(await DetailsAsync(ctx.OrgId, account, clinic, ct));

        if (codeChanged)
            await accounts.AddEventAsync(new CustomerAccountEvent
            {
                EventId = Guid.NewGuid(), OrgId = ctx.OrgId, AccountId = accountId,
                EventType = "CodeChanged", FromValue = account.CustomerCode, ToValue = code,
                Note = null, ActorMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
            }, ct);
        if (typeChanged)
            await accounts.AddEventAsync(new CustomerAccountEvent
            {
                EventId = Guid.NewGuid(), OrgId = ctx.OrgId, AccountId = accountId,
                EventType = "TypeChanged", FromValue = account.AccountType.ToString(),
                ToValue = parsedType.ToString(), Note = null,
                ActorMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
            }, ct);
        account.CustomerCode = code;
        account.AccountType = parsedType;
        account.UpdatedAtUtc = clock.UtcNow;
        await accounts.UpdateAsync(account, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<CustomerAccountDetails>.Fail(
            Errors.Conflict("Customer account changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "customer-account.updated", "customer-account", accountId.ToString(),
            "success", detail: $"code={code ?? "-"}; type={parsedType}", ct: ct);
        return Result<CustomerAccountDetails>.Ok(await DetailsAsync(ctx.OrgId, account, clinic, ct));
    }

    public async Task<Result<CustomerAccountDetails>> AssignOwnerAsync(MembershipContext ctx,
        Guid accountId, Guid ownerMembershipId, string reason, CancellationToken ct = default)
    {
        if (!ctx.Has("crm.write")) return Result<CustomerAccountDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CustomerAccountDetails>.Fail(writable.Error);
        var loaded = await LoadAsync(ctx, accountId, ct);
        if (loaded.IsFailure) return Result<CustomerAccountDetails>.Fail(loaded.Error);
        var (account, clinic) = loaded.Value;
        if (account.Status == CustomerAccountStatus.Closed)
            return Result<CustomerAccountDetails>.Fail(
                Errors.Conflict("A closed account cannot change its relationship owner."));
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 500)
            return Result<CustomerAccountDetails>.Fail(
                Errors.Validation("An owner assignment reason is required (3-500 characters)."));
        var member = await memberships.GetAsync(ownerMembershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId || member.Status != MembershipStatus.Active)
            return Result<CustomerAccountDetails>.Fail(
                Errors.Validation("The relationship owner must be an active member of this organization."));
        if (account.OwnerMembershipId == ownerMembershipId)
            return Result<CustomerAccountDetails>.Fail(
                Errors.Validation("This member is already the relationship owner."));

        await accounts.AddEventAsync(new CustomerAccountEvent
        {
            EventId = Guid.NewGuid(), OrgId = ctx.OrgId, AccountId = accountId,
            EventType = "OwnerChanged", FromValue = account.OwnerMembershipId?.ToString(),
            ToValue = ownerMembershipId.ToString(), Note = reason,
            ActorMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
        }, ct);
        account.OwnerMembershipId = ownerMembershipId;
        account.UpdatedAtUtc = clock.UtcNow;
        await accounts.UpdateAsync(account, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<CustomerAccountDetails>.Fail(
            Errors.Conflict("Customer account changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "customer-account.owner-changed", "customer-account", accountId.ToString(),
            "success", detail: reason, ct: ct);
        return Result<CustomerAccountDetails>.Ok(await DetailsAsync(ctx.OrgId, account, clinic, ct));
    }

    public async Task<Result<CustomerAccountDetails>> SetVerificationAsync(
        MembershipContext ctx, Guid accountId, string state, string note,
        CancellationToken ct = default)
    {
        if (!ctx.Has("crm.write")) return Result<CustomerAccountDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CustomerAccountDetails>.Fail(writable.Error);
        var loaded = await LoadAsync(ctx, accountId, ct);
        if (loaded.IsFailure) return Result<CustomerAccountDetails>.Fail(loaded.Error);
        var (account, clinic) = loaded.Value;
        if (!TryParseVerification(state, out var parsed))
            return Result<CustomerAccountDetails>.Fail(
                Errors.Validation("Verification state must be Unverified or Verified."));
        note = (note ?? string.Empty).Trim();
        if (note.Length is < 3 or > 500)
            return Result<CustomerAccountDetails>.Fail(
                Errors.Validation("A verification note is required (3-500 characters)."));
        if (account.Status == CustomerAccountStatus.Closed)
            return Result<CustomerAccountDetails>.Fail(
                Errors.Conflict("A closed account cannot change verification state."));
        if (parsed == CustomerAccountVerification.Unverified
            && account.Status is CustomerAccountStatus.Active
                or CustomerAccountStatus.Restricted or CustomerAccountStatus.Dormant)
            return Result<CustomerAccountDetails>.Fail(
                Errors.Conflict("Restrict or close the account before removing verification."));
        if (parsed == account.VerificationState)
            return Result<CustomerAccountDetails>.Fail(
                Errors.Validation("The account already has this verification state."));

        await accounts.AddEventAsync(new CustomerAccountEvent
        {
            EventId = Guid.NewGuid(), OrgId = ctx.OrgId, AccountId = accountId,
            EventType = "VerificationChanged", FromValue = account.VerificationState.ToString(),
            ToValue = parsed.ToString(), Note = note, ActorMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        }, ct);
        account.VerificationState = parsed;
        account.UpdatedAtUtc = clock.UtcNow;
        await accounts.UpdateAsync(account, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<CustomerAccountDetails>.Fail(
            Errors.Conflict("Customer account changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "customer-account.verification-changed", "customer-account", accountId.ToString(),
            "success", detail: $"{parsed}: {note}", ct: ct);
        return Result<CustomerAccountDetails>.Ok(await DetailsAsync(ctx.OrgId, account, clinic, ct));
    }

    public async Task<Result<CustomerAccountDetails>> TransitionAsync(MembershipContext ctx,
        Guid accountId, string toStatus, string? reason, CancellationToken ct = default)
    {
        var loadedPreview = await LoadAsync(ctx, accountId, ct);
        if (loadedPreview.IsFailure)
            return Result<CustomerAccountDetails>.Fail(loadedPreview.Error);
        var from = loadedPreview.Value.Account.Status;
        if (!TryParseStatus(toStatus, out var target))
            return Result<CustomerAccountDetails>.Fail(
                Errors.Validation("Unknown customer account status."));
        var highImpact = target is CustomerAccountStatus.Restricted
            or CustomerAccountStatus.Dormant or CustomerAccountStatus.Closed
            || from is CustomerAccountStatus.Restricted or CustomerAccountStatus.Dormant
                or CustomerAccountStatus.Closed;
        if (!ctx.Has(highImpact ? "crm.deactivate" : "crm.write"))
            return Result<CustomerAccountDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CustomerAccountDetails>.Fail(writable.Error);
        var (account, clinic) = loadedPreview.Value;
        if (!CustomerAccountPolicy.CanTransition(from, target))
            return Result<CustomerAccountDetails>.Fail(Errors.Conflict(
                $"The account cannot move from {from} to {target}."));
        var note = BlankToNull(reason);
        if (CustomerAccountPolicy.RequiresReason(from, target)
            && (note is null || note.Length is < 3 or > 1000))
            return Result<CustomerAccountDetails>.Fail(
                Errors.Validation("A reason is required for this transition (3-1000 characters)."));
        if (note is { Length: > 1000 })
            return Result<CustomerAccountDetails>.Fail(
                Errors.Validation("The transition reason is limited to 1000 characters."));
        if (CustomerAccountPolicy.RequiresVerification(target))
        {
            if (account.VerificationState != CustomerAccountVerification.Verified)
                return Result<CustomerAccountDetails>.Fail(
                    Errors.Validation("The account must be verified before activation."));
            if (!clinic.IsActive)
                return Result<CustomerAccountDetails>.Fail(
                    Errors.Conflict("Reactivate the clinic before activating its customer account."));
        }

        await accounts.AddEventAsync(new CustomerAccountEvent
        {
            EventId = Guid.NewGuid(), OrgId = ctx.OrgId, AccountId = accountId,
            EventType = "StatusChanged", FromValue = from.ToString(), ToValue = target.ToString(),
            Note = note, ActorMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
        }, ct);
        account.Status = target;
        if (target == CustomerAccountStatus.Active && !account.ActivatedAtUtc.HasValue)
            account.ActivatedAtUtc = clock.UtcNow;
        account.UpdatedAtUtc = clock.UtcNow;
        await accounts.UpdateAsync(account, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<CustomerAccountDetails>.Fail(
            Errors.Conflict("Customer account changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "customer-account.status-changed", "customer-account", accountId.ToString(),
            "success", detail: $"{from} -> {target}; {note}", ct: ct);
        return Result<CustomerAccountDetails>.Ok(await DetailsAsync(ctx.OrgId, account, clinic, ct));
    }
}
