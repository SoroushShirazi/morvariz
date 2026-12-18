// G12-S1 (fazes 111-120, first slice): skill catalog + member skills with
// free-text levels + credentials with expiry facts. Reads shape the roster
// matrix; writes need users.manage. Levels are labels, never scores; expiry
// is a fact flag (expired / expiring within 30 days / valid / no expiry),
// never an automated suspension. Equipment authorizations (G14) and task
// assignment guards follow in later slices — explicitly out of scope here.

using DentalLab.Application.Audit;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;

namespace DentalLab.Application.Identity;

public sealed record SkillDetails(Guid SkillId, string Name);

public sealed record MemberSkillDetails(Guid MembershipId, Guid SkillId, string SkillName, string? Level);

public sealed record MemberCredentialDetails(
    Guid CredentialId, Guid MembershipId, string Name, DateOnly? ExpiresAt, string Expiry);

public sealed record MemberCapabilities(
    Guid MembershipId, IReadOnlyList<MemberSkillDetails> Skills,
    IReadOnlyList<MemberCredentialDetails> Credentials);

public sealed class SkillService(
    IMembershipStore memberships,
    ISkillStore skills,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    public async Task<Result<IReadOnlyList<SkillDetails>>> ListSkillsAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("users.read")) return Result<IReadOnlyList<SkillDetails>>.Fail(Errors.Forbidden());
        var rows = await skills.ListByOrgAsync(ctx.OrgId, ct);
        return Result<IReadOnlyList<SkillDetails>>.Ok(
            rows.OrderBy(s => s.Name).Select(s => new SkillDetails(s.SkillId, s.Name)).ToList());
    }

    public async Task<Result<SkillDetails>> CreateSkillAsync(
        MembershipContext ctx, string name, CancellationToken ct = default)
    {
        if (!ctx.Has("users.manage")) return Result<SkillDetails>.Fail(Errors.Forbidden());
        name = (name ?? string.Empty).Trim();
        if (name.Length < 1 || name.Length > 100)
            return Result<SkillDetails>.Fail(Errors.Validation("Skill name is required (1-100 characters)."));
        if (await skills.NameExistsAsync(ctx.OrgId, name, ct))
            return Result<SkillDetails>.Fail(Errors.Conflict("A skill with this name already exists."));
        var skill = new Skill
        {
            SkillId = Guid.NewGuid(), OrgId = ctx.OrgId, Name = name, CreatedAtUtc = clock.UtcNow,
        };
        await skills.AddAsync(skill, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "skill.created",
            "skill", skill.SkillId.ToString(), "success", detail: name, ct: ct);
        return Result<SkillDetails>.Ok(new SkillDetails(skill.SkillId, name));
    }

    public async Task<Result<MemberCapabilities>> CapabilitiesAsync(
        MembershipContext ctx, Guid membershipId, CancellationToken ct = default)
    {
        var member = await memberships.GetAsync(membershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId)
            return Result<MemberCapabilities>.Fail(Errors.NotFound("membership", membershipId.ToString()));
        // Roster visibility follows the members list (users.read); managers see anyone.
        if (!ctx.Has("users.read")) return Result<MemberCapabilities>.Fail(Errors.Forbidden());
        var grants = await skills.ListMemberSkillsAsync(ctx.OrgId, membershipId, ct);
        var catalog = await skills.ListByOrgAsync(ctx.OrgId, ct);
        var names = catalog.ToDictionary(s => s.SkillId, s => s.Name);
        var creds = await skills.ListCredentialsAsync(ctx.OrgId, membershipId, ct);
        return Result<MemberCapabilities>.Ok(new MemberCapabilities(
            membershipId,
            grants.OrderBy(g => names.GetValueOrDefault(g.SkillId, "?"))
                .Select(g => new MemberSkillDetails(membershipId, g.SkillId,
                    names.GetValueOrDefault(g.SkillId, "?"), g.Level)).ToList(),
            creds.OrderBy(c => c.Name)
                .Select(c => new MemberCredentialDetails(c.CredentialId, membershipId,
                    c.Name, c.ExpiresAt, ExpiryOf(c.ExpiresAt))).ToList()));
    }

    public async Task<Result<MemberSkillDetails>> GrantSkillAsync(
        MembershipContext ctx, Guid membershipId, Guid skillId, string? level,
        CancellationToken ct = default)
    {
        if (!ctx.Has("users.manage")) return Result<MemberSkillDetails>.Fail(Errors.Forbidden());
        var member = await memberships.GetAsync(membershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId || member.Status != MembershipStatus.Active)
            return Result<MemberSkillDetails>.Fail(Errors.NotFound("membership", membershipId.ToString()));
        var skill = await skills.GetAsync(skillId, ct);
        if (skill is null || skill.OrgId != ctx.OrgId)
            return Result<MemberSkillDetails>.Fail(Errors.NotFound("skill", skillId.ToString()));
        level = string.IsNullOrWhiteSpace(level) ? null : level.Trim();
        if (level is { Length: > 50 })
            return Result<MemberSkillDetails>.Fail(Errors.Validation("Level is too long (max 50)."));
        var existing = await skills.ListMemberSkillsAsync(ctx.OrgId, membershipId, ct);
        if (existing.Any(g => g.SkillId == skillId))
            return Result<MemberSkillDetails>.Fail(Errors.Conflict("This member already holds this skill."));
        var now = clock.UtcNow;
        await skills.AddMemberSkillAsync(new MemberSkill
        {
            MembershipId = membershipId, OrgId = ctx.OrgId, SkillId = skillId,
            Level = level, GrantedAtUtc = now,
            Status = Domain.Workforce.CompetencyStatuses.LegacyUnverified,
            VerificationSource = Domain.Workforce.CompetencyVerificationSources.LegacyGrant,
            UpdatedAtUtc = now,
        }, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "skill.granted",
            "membership", membershipId.ToString(), "success", detail: skill.Name, ct: ct);
        return Result<MemberSkillDetails>.Ok(new MemberSkillDetails(membershipId, skillId, skill.Name, level));
    }

    public async Task<Result> RevokeSkillAsync(
        MembershipContext ctx, Guid membershipId, Guid skillId, CancellationToken ct = default)
    {
        if (!ctx.Has("users.manage")) return Result.Fail(Errors.Forbidden());
        var existing = await skills.ListMemberSkillsAsync(ctx.OrgId, membershipId, ct);
        var grant = existing.FirstOrDefault(g => g.SkillId == skillId);
        if (grant is null) return Result.Fail(Errors.NotFound("skill", skillId.ToString()));
        await skills.RemoveMemberSkillAsync(grant, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "skill.revoked",
            "membership", membershipId.ToString(), "success", ct: ct);
        return Result.Ok();
    }

    public async Task<Result<MemberCredentialDetails>> AddCredentialAsync(
        MembershipContext ctx, Guid membershipId, string name, DateOnly? expiresAt,
        CancellationToken ct = default)
    {
        if (!ctx.Has("users.manage")) return Result<MemberCredentialDetails>.Fail(Errors.Forbidden());
        var member = await memberships.GetAsync(membershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId || member.Status != MembershipStatus.Active)
            return Result<MemberCredentialDetails>.Fail(Errors.NotFound("membership", membershipId.ToString()));
        name = (name ?? string.Empty).Trim();
        if (name.Length < 1 || name.Length > 200)
            return Result<MemberCredentialDetails>.Fail(Errors.Validation("Credential name is required (1-200 characters)."));
        var credential = new MemberCredential
        {
            CredentialId = Guid.NewGuid(), OrgId = ctx.OrgId, MembershipId = membershipId,
            Name = name, ExpiresAt = expiresAt, CreatedAtUtc = clock.UtcNow,
        };
        await skills.AddCredentialAsync(credential, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "credential.recorded",
            "membership", membershipId.ToString(), "success", detail: name, ct: ct);
        return Result<MemberCredentialDetails>.Ok(new MemberCredentialDetails(
            credential.CredentialId, membershipId, name, expiresAt, ExpiryOf(expiresAt)));
    }

    public async Task<Result> RemoveCredentialAsync(
        MembershipContext ctx, Guid credentialId, CancellationToken ct = default)
    {
        if (!ctx.Has("users.manage")) return Result.Fail(Errors.Forbidden());
        var credential = await skills.GetCredentialAsync(credentialId, ct);
        if (credential is null || credential.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("credential", credentialId.ToString()));
        await skills.RemoveCredentialAsync(credential, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "credential.removed",
            "membership", credential.MembershipId.ToString(), "success", ct: ct);
        return Result.Ok();
    }

    internal static string ExpiryOf(DateOnly? expiresAt)
    {
        if (!expiresAt.HasValue) return "none";
        var today = DateOnly.FromDateTime(DateTime.UtcNow.Date);
        if (expiresAt.Value < today) return "expired";
        return expiresAt.Value.DayNumber - today.DayNumber <= 30 ? "expiring" : "valid";
    }
}
