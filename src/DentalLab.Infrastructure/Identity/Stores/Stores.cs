// M04: store implementations (thin EF wrappers; guards live in Application services).
// All reads respect the ambient tenant scope via global filters; cross-tenant access additionally
// re-checked in services (defense in depth). Concurrency loss surfaces as ConcurrencyConflictException.

using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;
using DentalLab.Infrastructure.Identity;
using DentalLab.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;

namespace DentalLab.Infrastructure.Identity.Stores;

public sealed class EfUnitOfWork(OperationsDbContext db) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken ct = default)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyConflictException("The record changed concurrently; refresh and retry.");
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            var sql = (Microsoft.Data.SqlClient.SqlException)ex.InnerException!;
            throw new UniqueIndexConflictException(ParseIndexName(sql.Message), sql.Number, sql.Message);
        }
        catch (Exception ex) when (IsDeadlock(ex))
        {
            // Serializable allocation paths can deadlock under contention; the loser retries
            // against fresh state (matches DatabaseFailureClassifier: 1205 → conflict).
            throw new ConcurrencyConflictException("A concurrent operation deadlocked; retry.");
        }
    }

    public async Task<IUnitOfWorkTransaction> BeginTransactionAsync(
        System.Data.IsolationLevel isolation, CancellationToken ct = default) =>
        new EfUnitOfWorkTransaction(await db.Database.BeginTransactionAsync(isolation, ct));

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is Microsoft.Data.SqlClient.SqlException sql &&
        (sql.Number == 2601 || sql.Number == 2627);

    private static string? ParseIndexName(string message)
    {
        var match = Regex.Match(message, @"unique index '(\w+)'|constraint '(\w+)'",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (!match.Success) return null;
        return match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
    }

    private static bool IsDeadlock(Exception? ex)
    {
        for (var current = ex; current is not null; current = current.InnerException)
        {
            if (current is Microsoft.Data.SqlClient.SqlException sql && sql.Number == 1205)
                return true;
        }
        return false;
    }

    private sealed class EfUnitOfWorkTransaction(
        Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction inner) : IUnitOfWorkTransaction
    {
        public Task CommitAsync(CancellationToken ct = default) => inner.CommitAsync(ct);
        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }
}

public sealed class UserAccounts(UserManager<LabUser> users, OperationsDbContext db) : IUserAccounts
{
    // Uniform failure work factor: unknown identities are verified against this
    // startup-generated Identity v3 hash so probing a missing account costs the
    // same as a wrong password (no account-existence timing oracle).
    private static readonly string DummyHash =
        new PasswordHasher<LabUser>().HashPassword(
            new LabUser(),
            Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24)));

    public async Task<UserRef?> FindByNameAsync(string userName, CancellationToken ct = default) =>
        ToRef(await users.FindByNameAsync(userName));
    public async Task<UserRef?> FindByEmailAsync(string email, CancellationToken ct = default) =>
        ToRef(await users.FindByEmailAsync(email));
    public async Task<UserRef?> FindByIdAsync(Guid userId, CancellationToken ct = default) =>
        ToRef(await users.FindByIdAsync(userId.ToString()));

    public async Task<Result<Guid>> CreateAsync(
        string userName, string email, string password, bool emailConfirmed, CancellationToken ct = default)
    {
        var user = new LabUser
        {
            UserName = userName, Email = email, DisplayName = userName,
            EmailConfirmed = emailConfirmed, CreatedAtUtc = DateTimeOffset.UtcNow
        };
        Microsoft.AspNetCore.Identity.IdentityResult outcome;
        try
        {
            outcome = await users.CreateAsync(user, password);
        }
        catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException sql && (sql.Number == 2601 || sql.Number == 2627))
        {
            // Concurrent registration/accept race: Identity's unique email index won.
            return Result<Guid>.Fail(Errors.Conflict("An account with this email address already exists."));
        }
        if (!outcome.Succeeded)
            return Result<Guid>.Fail(Errors.Validation(string.Join("; ", outcome.Errors.Select(e => e.Description))));
        return Result<Guid>.Ok(user.Id);
    }

    public async Task<bool> CheckPasswordAsync(Guid userId, string password, CancellationToken ct = default)
    {
        if (userId == Guid.Empty)
        {
            // Dummy verification for unknown identities (see AuthService.LoginAsync).
            try { users.PasswordHasher.VerifyHashedPassword(new LabUser(), DummyHash, password); }
            catch (Exception ex) when (ex is not OperationCanceledException) { /* timing-only */ }
            return false;
        }
        var user = await users.FindByIdAsync(userId.ToString());
        return user is not null && await users.CheckPasswordAsync(user, password);
    }

    public async Task RecordFailedLoginAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is not null) await users.AccessFailedAsync(user);
    }

    public async Task ResetFailedLoginAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is not null) await users.ResetAccessFailedCountAsync(user);
    }

    public async Task<bool> IsLockedOutAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        return user is not null && await users.IsLockedOutAsync(user);
    }

    public async Task<UserRef?> FindByMobileAsync(string mobileE164, CancellationToken ct = default) =>
        ToRef(await db.Users.FirstOrDefaultAsync(
            u => u.MobileE164 == mobileE164 && u.MobileVerifiedAtUtc != null, ct));

    public async Task<string?> GetNationalCodeHashAsync(Guid userId, CancellationToken ct = default) =>
        (await db.Users.Where(u => u.Id == userId).Select(u => u.NationalCodeHash)
            .FirstOrDefaultAsync(ct));

    public async Task<Result> SetIdentityBindingAsync(
        Guid userId, string mobileE164, string nationalCodeHash, DateTimeOffset verifiedAt,
        CancellationToken ct = default)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null) return Result.Fail(Errors.NotFound("user", userId.ToString()));
        // App-level uniqueness first (clear error); the filtered unique indexes are the backstop.
        if (await db.Users.AnyAsync(u => u.Id != userId && u.MobileE164 == mobileE164, ct))
            return Result.Fail(Errors.Conflict("This mobile number is already linked to another account."));
        if (await db.Users.AnyAsync(u => u.Id != userId && u.NationalCodeHash == nationalCodeHash, ct))
            return Result.Fail(Errors.Conflict("This national code is already linked to another account."));
        user.MobileE164 = mobileE164;
        user.MobileVerifiedAtUtc = verifiedAt;
        user.NationalCodeHash = nationalCodeHash;
        user.NationalCodeVerifiedAtUtc = verifiedAt;
        var outcome = await users.UpdateAsync(user);
        if (!outcome.Succeeded)
            return Result.Fail(Errors.Validation(string.Join("; ", outcome.Errors.Select(e => e.Description))));
        return Result.Ok();
    }

    public async Task<Result> ResetPasswordAsync(Guid userId, string newPassword, CancellationToken ct = default)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null) return Result.Fail(Errors.NotFound("user", userId.ToString()));
        var removed = await users.RemovePasswordAsync(user);
        if (!removed.Succeeded)
            return Result.Fail(Errors.Validation(string.Join("; ", removed.Errors.Select(e => e.Description))));
        var added = await users.AddPasswordAsync(user, newPassword);
        return added.Succeeded
            ? Result.Ok()
            : Result.Fail(Errors.Validation(string.Join("; ", added.Errors.Select(e => e.Description))));
    }

    public async Task<Result> ChangePasswordAsync(Guid userId, string current, string next, CancellationToken ct = default)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null) return Result.Fail(Errors.NotFound("user", userId.ToString()));
        var outcome = await users.ChangePasswordAsync(user, current, next);
        return outcome.Succeeded
            ? Result.Ok()
            : Result.Fail(Errors.Validation(string.Join("; ", outcome.Errors.Select(e => e.Description))));
    }

    public async Task SetEmailConfirmedAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null) return;
        user.EmailConfirmed = true;
        await users.UpdateAsync(user);
    }

    public async Task<Result> SetEmailAsync(Guid userId, string newEmail, CancellationToken ct = default)
    {
        var normalized = newEmail.Trim().ToLowerInvariant();
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null) return Result.Fail(Errors.NotFound("user", userId.ToString()));
        // Uniqueness first (clear error); the Identity unique index is the backstop.
        var taken = await users.FindByEmailAsync(normalized);
        if (taken is not null && !taken.Id.Equals(user.Id))
            return Result.Fail(Errors.Conflict("This email address is already in use."));
        var setEmail = await users.SetEmailAsync(user, normalized);
        if (!setEmail.Succeeded)
            return Result.Fail(Errors.Validation(string.Join("; ", setEmail.Errors.Select(e => e.Description))));
        user.EmailConfirmed = true;
        var saved = await users.UpdateAsync(user);
        return saved.Succeeded
            ? Result.Ok()
            : Result.Fail(Errors.Validation(string.Join("; ", saved.Errors.Select(e => e.Description))));
    }

    public async Task<string> IssueSecurityTokenAsync(
        Guid userId, string purpose, TimeSpan ttl, CancellationToken ct = default)
    {
        var raw = ToBase64Url(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
        db.SecurityTokens.Add(new Domain.Identity.SecurityToken
        {
            UserId = userId,
            Purpose = purpose,
            TokenHash = Sha256Of(raw),
            ExpiresAtUtc = DateTimeOffset.UtcNow.Add(ttl),
            CreatedAtUtc = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);
        return raw;
    }

    public async Task<bool> RedeemSecurityTokenAsync(
        Guid userId, string purpose, string token, CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        var hash = Sha256Of(token);
        // Atomic single-use consumption: the conditional UPDATE is the authority.
        // The previous read-then-write let two concurrent requests both observe
        // ConsumedAtUtc == null; now exactly one row can transition per token.
        var affected = await db.SecurityTokens
            .Where(t => t.TokenHash == hash && t.UserId == userId && t.Purpose == purpose
                && t.ConsumedAtUtc == null && t.ExpiresAtUtc > now)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.ConsumedAtUtc, now), ct);
        return affected == 1;
    }

    private static string Sha256Of(string value) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value)));

    private static string ToBase64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');

    private static UserRef? ToRef(LabUser? user) =>
        user is null ? null : new UserRef(user.Id, user.UserName ?? "?", user.Email ?? "?",
            user.EmailConfirmed, user.LockoutEnd.HasValue && user.LockoutEnd > DateTimeOffset.UtcNow,
            user.MobileVerifiedAtUtc.HasValue);
}

public sealed class MembershipStore(OperationsDbContext db) : IMembershipStore
{
    public Task<Membership?> GetAsync(Guid membershipId, CancellationToken ct = default) =>
        db.Memberships.IgnoreQueryFilters().FirstOrDefaultAsync(m => m.MembershipId == membershipId, ct);

    public Task<List<Membership>> ListByOrgAsync(Guid orgId, CancellationToken ct = default) =>
        db.Memberships.IgnoreQueryFilters().Where(m => m.OrgId == orgId).OrderBy(m => m.CreatedAtUtc).ToListAsync(ct);

    public async Task<List<Membership>> SearchAsync(Guid orgId, string? query, MembershipStatus? status, CancellationToken ct = default)
    {
        var q = (query ?? string.Empty).Trim();
        var rows = await (
            from m in db.Memberships.IgnoreQueryFilters()
            join u in db.Users.IgnoreQueryFilters() on m.UserId equals u.Id
            where m.OrgId == orgId
                && (!status.HasValue || m.Status == status.Value)
                && (q.Length == 0 || u.UserName!.Contains(q) || u.Email!.Contains(q))
            orderby m.CreatedAtUtc
            select m).ToListAsync(ct);
        return rows;
    }

    public Task<List<Membership>> ListActiveByUserAsync(Guid userId, CancellationToken ct = default) =>
        db.Memberships.IgnoreQueryFilters()
            .Where(m => m.UserId == userId && m.Status == MembershipStatus.Active)
            .OrderBy(m => m.CreatedAtUtc).ToListAsync(ct);

    public Task<Membership?> FindActiveAsync(Guid userId, Guid orgId, CancellationToken ct = default) =>
        db.Memberships.IgnoreQueryFilters()
            .FirstOrDefaultAsync(m => m.UserId == userId && m.OrgId == orgId && m.Status == MembershipStatus.Active, ct);

    public Task AddAsync(Membership membership, CancellationToken ct = default)
    {
        db.Memberships.Add(membership);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Membership membership, CancellationToken ct = default)
    {
        StoreUpdates.UpdateTracked(db, db.Memberships, membership);
        return Task.CompletedTask;
    }

    public async Task<int> CountActiveOwnersAsync(Guid orgId, Guid excludeMembershipId, CancellationToken ct = default)
    {
        var org = await db.Organizations.IgnoreQueryFilters().FirstOrDefaultAsync(o => o.OrgId == orgId, ct);
        if (org is null) return 0;
        return await db.Memberships.IgnoreQueryFilters().CountAsync(
            m => m.OrgId == orgId && m.Status == MembershipStatus.Active
                && m.MembershipId == org.OwnerMembershipId && m.MembershipId != excludeMembershipId, ct);
    }

    public async Task<List<string>> GetPermissionsAsync(Guid membershipId, CancellationToken ct = default)
    {
        var roleIds = await db.MembershipRoleGrants
            .Where(g => g.MembershipId == membershipId).Select(g => g.RoleId).ToListAsync(ct);
        return await db.RolePermissions
            .Where(p => roleIds.Contains(p.RoleId)).Select(p => p.Permission)
            .Distinct().ToListAsync(ct);
    }

    public async Task<bool> IsOwnerAsync(Guid membershipId, CancellationToken ct = default)
    {
        var membership = await db.Memberships.IgnoreQueryFilters()
            .FirstOrDefaultAsync(m => m.MembershipId == membershipId, ct);
        if (membership is null) return false;
        var org = await db.Organizations.IgnoreQueryFilters()
            .FirstOrDefaultAsync(o => o.OrgId == membership.OrgId, ct);
        return org is not null && org.OwnerMembershipId == membershipId;
    }
}

public sealed class DentistPortalScopeStore(OperationsDbContext db) : IDentistPortalScopeStore
{
    public Task<DentistPortalScope?> GetByMembershipAsync(Guid membershipId, CancellationToken ct = default) =>
        db.DentistPortalScopes.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.MembershipId == membershipId, ct);

    // Feature 37: active portal recipients for one clinic.
    public Task<List<DentistPortalScope>> ListByClinicAsync(
        Guid orgId, Guid clinicId, CancellationToken ct = default) =>
        db.DentistPortalScopes.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.OrgId == orgId && s.ClinicId == clinicId)
            .OrderBy(s => s.CreatedAtUtc).ToListAsync(ct);

    public Task AddAsync(DentistPortalScope scope, CancellationToken ct = default)
    {
        db.DentistPortalScopes.Add(scope);
        return Task.CompletedTask;
    }
}

public sealed class PortalNotificationPreferenceStore(OperationsDbContext db) : IPortalNotificationPreferenceStore
{
    public Task<PortalNotificationPreference?> GetAsync(Guid membershipId, CancellationToken ct = default) =>
        db.PortalNotificationPreferences.IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.MembershipId == membershipId, ct);

    public Task AddAsync(PortalNotificationPreference preference, CancellationToken ct = default)
    {
        db.PortalNotificationPreferences.Add(preference);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(PortalNotificationPreference preference, CancellationToken ct = default)
    {
        StoreUpdates.UpdateTracked(db, db.PortalNotificationPreferences, preference);
        return Task.CompletedTask;
    }
}

public sealed class HomeLayoutStore(OperationsDbContext db) : IHomeLayoutStore
{
    public Task<MemberHomeLayout?> GetAsync(Guid membershipId, CancellationToken ct = default) =>
        db.MemberHomeLayouts.IgnoreQueryFilters()
            .FirstOrDefaultAsync(l => l.MembershipId == membershipId, ct);

    public Task AddAsync(MemberHomeLayout layout, CancellationToken ct = default)
    {
        db.MemberHomeLayouts.Add(layout);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(MemberHomeLayout layout, CancellationToken ct = default)
    {
        StoreUpdates.UpdateTracked(db, db.MemberHomeLayouts, layout);
        return Task.CompletedTask;
    }
}

public sealed class SkillStore(OperationsDbContext db) : ISkillStore
{
    public Task<Skill?> GetAsync(Guid skillId, CancellationToken ct = default) =>
        db.Skills.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.SkillId == skillId, ct);

    public Task<List<Skill>> ListByOrgAsync(Guid orgId, CancellationToken ct = default) =>
        db.Skills.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.OrgId == orgId).OrderBy(s => s.Name).ToListAsync(ct);

    public Task<bool> NameExistsAsync(Guid orgId, string name, CancellationToken ct = default) =>
        db.Skills.IgnoreQueryFilters().AsNoTracking()
            .AnyAsync(s => s.OrgId == orgId && s.Name == name, ct);

    public Task AddAsync(Skill skill, CancellationToken ct = default)
    {
        db.Skills.Add(skill);
        return Task.CompletedTask;
    }

    public Task<List<MemberSkill>> ListMemberSkillsAsync(Guid orgId, Guid membershipId, CancellationToken ct = default) =>
        db.MemberSkills.IgnoreQueryFilters().AsNoTracking()
            .Where(g => g.OrgId == orgId && g.MembershipId == membershipId).ToListAsync(ct);

    public Task AddMemberSkillAsync(MemberSkill grant, CancellationToken ct = default)
    {
        db.MemberSkills.Add(grant);
        return Task.CompletedTask;
    }

    public Task RemoveMemberSkillAsync(MemberSkill grant, CancellationToken ct = default) =>
        db.MemberSkills.IgnoreQueryFilters()
            .Where(g => g.MembershipId == grant.MembershipId && g.SkillId == grant.SkillId)
            .ExecuteDeleteAsync(ct);

    public Task<List<MemberCredential>> ListCredentialsAsync(Guid orgId, Guid membershipId, CancellationToken ct = default) =>
        db.MemberCredentials.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.OrgId == orgId && c.MembershipId == membershipId)
            .OrderBy(c => c.Name).ToListAsync(ct);

    public Task AddCredentialAsync(MemberCredential credential, CancellationToken ct = default)
    {
        db.MemberCredentials.Add(credential);
        return Task.CompletedTask;
    }

    public Task RemoveCredentialAsync(MemberCredential credential, CancellationToken ct = default) =>
        db.MemberCredentials.IgnoreQueryFilters()
            .Where(c => c.CredentialId == credential.CredentialId)
            .ExecuteDeleteAsync(ct);

    public Task<MemberCredential?> GetCredentialAsync(Guid credentialId, CancellationToken ct = default) =>
        db.MemberCredentials.IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.CredentialId == credentialId, ct);
}

public sealed class LeaveRequestStore(OperationsDbContext db) : ILeaveRequestStore
{
    public Task<LeaveRequest?> GetAsync(Guid requestId, CancellationToken ct = default) =>
        db.LeaveRequests.IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.RequestId == requestId, ct);

    public Task<List<LeaveRequest>> ListByOrgAsync(Guid orgId, CancellationToken ct = default) =>
        db.LeaveRequests.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId).OrderByDescending(r => r.CreatedAtUtc).ToListAsync(ct);

    public Task<List<LeaveRequest>> ListByMemberAsync(Guid orgId, Guid membershipId, CancellationToken ct = default) =>
        db.LeaveRequests.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId && r.MembershipId == membershipId)
            .OrderByDescending(r => r.CreatedAtUtc).ToListAsync(ct);

    public Task AddAsync(LeaveRequest request, CancellationToken ct = default)
    {
        db.LeaveRequests.Add(request);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(LeaveRequest request, CancellationToken ct = default)
    {
        StoreUpdates.UpdateTracked(db, db.LeaveRequests, request);
        return Task.CompletedTask;
    }
}

public sealed class OrganizationStore(OperationsDbContext db) : IOrganizationStore
{
    public Task<Organization?> GetAsync(Guid orgId, CancellationToken ct = default) =>
        db.Organizations.IgnoreQueryFilters().FirstOrDefaultAsync(o => o.OrgId == orgId, ct);

    public Task<bool> NameExistsAsync(string legalName, CancellationToken ct = default) =>
        db.Organizations.IgnoreQueryFilters().AnyAsync(o => o.LegalName == legalName, ct);

    public Task AddAsync(Organization org, CancellationToken ct = default)
    {
        db.Organizations.Add(org);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Organization org, CancellationToken ct = default)
    {
        StoreUpdates.UpdateTracked(db, db.Organizations, org);
        return Task.CompletedTask;
    }

    public Task<List<Branch>> ListBranchesAsync(Guid orgId, CancellationToken ct = default) =>
        db.Branches.IgnoreQueryFilters().Where(b => b.OrgId == orgId).OrderBy(b => b.Name).ToListAsync(ct);

    public Task<Branch?> GetBranchAsync(Guid branchId, CancellationToken ct = default) =>
        db.Branches.IgnoreQueryFilters().FirstOrDefaultAsync(b => b.BranchId == branchId, ct);

    public Task<bool> BranchNameExistsAsync(Guid orgId, string name, CancellationToken ct = default) =>
        db.Branches.IgnoreQueryFilters().AnyAsync(b => b.OrgId == orgId && b.Name == name, ct);

    public Task<bool> BranchCodeExistsAsync(Guid orgId, string code, Guid? excludeId = null, CancellationToken ct = default) =>
        db.Branches.IgnoreQueryFilters().AnyAsync(b => b.OrgId == orgId && b.Code == code &&
            (!excludeId.HasValue || b.BranchId != excludeId.Value), ct);

    public Task AddBranchAsync(Branch branch, CancellationToken ct = default)
    {
        db.Branches.Add(branch);
        return Task.CompletedTask;
    }

    public Task UpdateBranchAsync(Branch branch, CancellationToken ct = default)
    {
        db.Branches.Update(branch);
        return Task.CompletedTask;
    }
}

public sealed class RoleStore(OperationsDbContext db) : IRoleStore
{
    public Task<OrgRole?> GetAsync(Guid roleId, CancellationToken ct = default) =>
        db.OrgRoles.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.RoleId == roleId, ct);

    public Task<List<OrgRole>> ListByOrgAsync(Guid orgId, CancellationToken ct = default) =>
        db.OrgRoles.IgnoreQueryFilters().Where(r => r.OrgId == orgId).OrderBy(r => r.Name).ToListAsync(ct);

    public Task<bool> NameExistsAsync(Guid orgId, string name, CancellationToken ct = default) =>
        db.OrgRoles.IgnoreQueryFilters().AnyAsync(r => r.OrgId == orgId && r.Name == name, ct);

    public Task AddAsync(OrgRole role, CancellationToken ct = default)
    {
        db.OrgRoles.Add(role);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(OrgRole role, CancellationToken ct = default)
    {
        StoreUpdates.UpdateTracked(db, db.OrgRoles, role);
        return Task.CompletedTask;
    }

    public Task DeleteAsync(OrgRole role, CancellationToken ct = default)
    {
        db.RolePermissions.RemoveRange(db.RolePermissions.Where(p => p.RoleId == role.RoleId));
        db.OrgRoles.Remove(role);
        return Task.CompletedTask;
    }

    public Task<bool> HasGrantsAsync(Guid roleId, CancellationToken ct = default) =>
        db.MembershipRoleGrants.AnyAsync(g => g.RoleId == roleId, ct);

    public Task<List<string>> GetPermissionsAsync(Guid roleId, CancellationToken ct = default) =>
        db.RolePermissions.Where(p => p.RoleId == roleId).Select(p => p.Permission).ToListAsync(ct);

    public async Task SetPermissionsAsync(Guid roleId, IEnumerable<string> permissions, CancellationToken ct = default)
    {
        // Delete + insert must be atomic. ExecuteDelete commits immediately, so
        // without an explicit transaction a later unit-of-work failure left the
        // role with zero permissions while the caller still received an error.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            // ExecuteDelete (not RemoveRange): deleted rows must not stay tracked, otherwise re-adding
            // the same key in this unit of work raises an identity conflict.
            await db.RolePermissions.Where(p => p.RoleId == roleId).ExecuteDeleteAsync(ct);
            foreach (var permission in permissions.Distinct(StringComparer.Ordinal))
                db.RolePermissions.Add(new RolePermission { RoleId = roleId, Permission = permission });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    public Task<List<Guid>> GetMemberRoleIdsAsync(Guid membershipId, CancellationToken ct = default) =>
        db.MembershipRoleGrants.Where(g => g.MembershipId == membershipId).Select(g => g.RoleId).ToListAsync(ct);

    public Task<List<Guid>> ListMembershipIdsByRoleAsync(Guid roleId, CancellationToken ct = default) =>
        db.MembershipRoleGrants.Where(g => g.RoleId == roleId).Select(g => g.MembershipId).ToListAsync(ct);

    public Task<Dictionary<Guid, int>> CountGrantsByOrgAsync(Guid orgId, CancellationToken ct = default) =>
        // Join mirrors RoleStore.ListByOrgAsync: OrgRoles carries a tenant
        // filter that is empty outside the request middleware, so it must be
        // bypassed here while the org predicate keeps the counts scoped.
        (from g in db.MembershipRoleGrants
         join r in db.OrgRoles.IgnoreQueryFilters() on g.RoleId equals r.RoleId
         where r.OrgId == orgId
         group g by g.RoleId into grp
         select new { RoleId = grp.Key, Count = grp.Count() })
        .ToDictionaryAsync(x => x.RoleId, x => x.Count, ct);

    public async Task SetMemberRolesAsync(Guid membershipId, IEnumerable<Guid> roleIds, CancellationToken ct = default)
    {
        // Same atomicity rule as SetPermissionsAsync: the delete must not be
        // committed alone, otherwise a later conflict wipes the member's roles.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            await db.MembershipRoleGrants.Where(g => g.MembershipId == membershipId).ExecuteDeleteAsync(ct);
            foreach (var roleId in roleIds.Distinct())
                db.MembershipRoleGrants.Add(new MembershipRoleGrant { MembershipId = membershipId, RoleId = roleId });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }
}

public sealed class InvitationStore(OperationsDbContext db) : IInvitationStore
{
    public Task AddAsync(Invitation invitation, CancellationToken ct = default)
    {
        db.Invitations.Add(invitation);
        return Task.CompletedTask;
    }

    public Task<Invitation?> GetByHashAsync(string tokenHash, CancellationToken ct = default) =>
        db.Invitations.IgnoreQueryFilters().FirstOrDefaultAsync(i => i.TokenHash == tokenHash, ct);

    public Task<Invitation?> GetAsync(Guid invitationId, CancellationToken ct = default) =>
        db.Invitations.IgnoreQueryFilters().FirstOrDefaultAsync(i => i.InvitationId == invitationId, ct);

    public Task<List<Invitation>> ListPendingByOrgAsync(Guid orgId, CancellationToken ct = default) =>
        db.Invitations.IgnoreQueryFilters().Where(i => i.OrgId == orgId && i.State == InvitationState.Pending)
            .OrderBy(i => i.CreatedAtUtc).ToListAsync(ct);

    public Task<List<Invitation>> ListByOrgAsync(Guid orgId, CancellationToken ct = default) =>
        db.Invitations.IgnoreQueryFilters().Where(i => i.OrgId == orgId)
            .OrderByDescending(i => i.CreatedAtUtc).ToListAsync(ct);

    public Task UpdateAsync(Invitation invitation, CancellationToken ct = default)
    {
        StoreUpdates.UpdateTracked(db, db.Invitations, invitation);
        return Task.CompletedTask;
    }
}

public sealed class RefreshTokenStore(OperationsDbContext db) : IRefreshTokenStore
{
    public Task AddAsync(RefreshToken token, CancellationToken ct = default)
    {
        db.RefreshTokens.Add(token);
        return Task.CompletedTask;
    }

    public Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken ct = default) =>
        db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == tokenHash, ct);

    public Task UpdateAsync(RefreshToken token, CancellationToken ct = default)
    {
        StoreUpdates.UpdateTracked(db, db.RefreshTokens, token);
        return Task.CompletedTask;
    }

    public Task<int> RevokeAllForUserAsync(Guid userId, CancellationToken ct = default) =>
        // Bulk update (not tracked entities): revocation is an idempotent state change,
        // so it must not race a concurrent rotation's rowversion save. Callers that
        // also write an audit row save it separately, after this commit.
        db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAtUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(t => t.RevokedAtUtc, DateTimeOffset.UtcNow), ct);

    public Task<List<RefreshToken>> ListByUserAsync(Guid userId, CancellationToken ct = default) =>
        db.RefreshTokens.Where(t => t.UserId == userId).OrderByDescending(t => t.CreatedAtUtc).ToListAsync(ct);
}

internal static class StoreUpdates
{
    /// <summary>
    /// Update() on an entity that is already tracked as Added corrupts its state (UPDATE
    /// instead of INSERT leading to a phantom concurrency failure). Attach only when detached.
    /// </summary>
    internal static void UpdateTracked<T>(Microsoft.EntityFrameworkCore.DbContext db, Microsoft.EntityFrameworkCore.DbSet<T> set, T entity) where T : class
    {
        if (db.Entry(entity).State == Microsoft.EntityFrameworkCore.EntityState.Detached)
            set.Update(entity);
    }
}