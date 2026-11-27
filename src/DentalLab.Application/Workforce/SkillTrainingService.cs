// Batch91: skill evidence + training courses + enrollments. Declarations never
// auto-verify; course revisions are immutable; enrollments pin their revision.

using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Workforce.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Workforce;

namespace DentalLab.Application.Workforce;

public sealed record SkillEvidenceDetails(
    Guid EvidenceId, Guid MembershipId, Guid SkillId, string Kind, string? Detail,
    Guid ActorMembershipId, DateTimeOffset CreatedAtUtc);

public sealed class SkillEvidenceService(
    ISkillEvidenceStore evidence,
    ISkillStore skills,
    IMembershipStore memberships,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOrganizationStore orgs)
{
    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    private async Task<Result<(Domain.Identity.Membership Member, Domain.Identity.Skill Skill)>> RequireMemberSkillAsync(
        MembershipContext ctx, Guid membershipId, Guid skillId, CancellationToken ct)
    {
        var member = await memberships.GetAsync(membershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId)
            return Result<(Domain.Identity.Membership, Skill)>.Fail(Errors.NotFound("member", membershipId.ToString()));
        var skill = await skills.GetAsync(skillId, ct);
        if (skill is null || skill.OrgId != ctx.OrgId)
            return Result<(Domain.Identity.Membership, Skill)>.Fail(Errors.NotFound("skill", skillId.ToString()));
        return Result<(Domain.Identity.Membership, Skill)>.Ok((member, skill));
    }

    public async Task<Result<IReadOnlyList<SkillEvidenceDetails>>> ListForMemberAsync(
        MembershipContext ctx, Guid membershipId, CancellationToken ct = default)
    {
        if (!ctx.Has("users.read")) return Result<IReadOnlyList<SkillEvidenceDetails>>.Fail(Errors.Forbidden());
        var member = await memberships.GetAsync(membershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<SkillEvidenceDetails>>.Fail(Errors.NotFound("member", membershipId.ToString()));
        var rows = await evidence.ListForMemberAsync(ctx.OrgId, membershipId, 100, ct);
        return Result<IReadOnlyList<SkillEvidenceDetails>>.Ok(rows.Select(ToDetails).ToList());
    }

    private async Task<Result<SkillEvidenceDetails>> RecordAsync(
        MembershipContext ctx, Guid membershipId, Guid skillId, string kind, string? detail, CancellationToken ct)
    {
        if (!ctx.Has("users.manage")) return Result<SkillEvidenceDetails>.Fail(Errors.Forbidden());
        var loaded = await RequireMemberSkillAsync(ctx, membershipId, skillId, ct);
        if (loaded.IsFailure) return Result<SkillEvidenceDetails>.Fail(loaded.Error!);
        kind = (kind ?? string.Empty).Trim();
        if (!SkillEvidenceKind.IsSupported(kind))
            return Result<SkillEvidenceDetails>.Fail(Errors.Validation("Unknown evidence kind."));
        detail = string.IsNullOrWhiteSpace(detail) ? null : detail.Trim();
        if (detail is not null && detail.Length > 1000)
            return Result<SkillEvidenceDetails>.Fail(Errors.Validation("Detail is limited to 1000 characters."));
        if (kind == SkillEvidenceKind.Verified)
            return Result<SkillEvidenceDetails>.Fail(Errors.Validation("Verification is recorded through assessments, never directly."));
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<SkillEvidenceDetails>.Fail(writable.Error);
        var row = new SkillEvidence
        {
            EvidenceId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            MembershipId = membershipId,
            SkillId = skillId,
            Kind = kind,
            Detail = detail,
            ActorMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await evidence.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<SkillEvidenceDetails>.Fail(Errors.Conflict("Evidence changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "workforce.skill.evidence",
            "member", membershipId.ToString(), "success", detail: kind, ct: ct);
        return Result<SkillEvidenceDetails>.Ok(ToDetails(row));
    }

    public Task<Result<SkillEvidenceDetails>> DeclareAsync(
        MembershipContext ctx, Guid membershipId, Guid skillId, string? detail, CancellationToken ct = default) =>
        RecordAsync(ctx, membershipId, skillId, SkillEvidenceKind.Declared, detail, ct);

    public Task<Result<SkillEvidenceDetails>> SubmitEvidenceAsync(
        MembershipContext ctx, Guid membershipId, Guid skillId, string? detail, CancellationToken ct = default) =>
        RecordAsync(ctx, membershipId, skillId, SkillEvidenceKind.EvidenceSubmitted, detail, ct);

    private static SkillEvidenceDetails ToDetails(SkillEvidence r) => new(
        r.EvidenceId, r.MembershipId, r.SkillId, r.Kind, r.Detail, r.ActorMembershipId, r.CreatedAtUtc);
}

public sealed record TrainingCourseDetails(
    Guid CourseId, string Title, string? Description, string Status, int CurrentRevision,
    DateTimeOffset UpdatedAtUtc);

public sealed record CourseRevisionDetails(
    Guid CourseId, int RevisionNumber, string Title, Guid? ProcedureDocId, int? ProcedureRevision,
    DateTimeOffset CreatedAtUtc);

public sealed class TrainingCourseService(
    ITrainingCourseStore courses,
    ITrainingCourseRevisionStore revisions,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOrganizationStore orgs)
{
    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    private static string? BlankToNull(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    public async Task<Result<IReadOnlyList<TrainingCourseDetails>>> SearchAsync(
        MembershipContext ctx, string? query, string? status, CancellationToken ct = default)
    {
        if (!ctx.Has("users.read")) return Result<IReadOnlyList<TrainingCourseDetails>>.Fail(Errors.Forbidden());
        query = BlankToNull(query);
        if (query is not null && query.Length > 100)
            return Result<IReadOnlyList<TrainingCourseDetails>>.Fail(Errors.Validation("Search is limited to 100 characters."));
        if (status is not null && !CourseStatus.All.Contains(status, StringComparer.Ordinal))
            return Result<IReadOnlyList<TrainingCourseDetails>>.Fail(Errors.Validation("Unknown course status."));
        var rows = await courses.SearchAsync(ctx.OrgId, query, status, 50, ct);
        return Result<IReadOnlyList<TrainingCourseDetails>>.Ok(rows.Select(c =>
            new TrainingCourseDetails(c.CourseId, c.Title, c.Description, c.Status, c.CurrentRevision, c.UpdatedAtUtc)).ToList());
    }

    public async Task<Result<TrainingCourseDetails>> CreateAsync(
        MembershipContext ctx, string title, string? description, CancellationToken ct = default)
    {
        if (!ctx.Has("users.manage")) return Result<TrainingCourseDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TrainingCourseDetails>.Fail(writable.Error);
        title = (title ?? string.Empty).Trim();
        if (title.Length is < 3 or > 200)
            return Result<TrainingCourseDetails>.Fail(Errors.Validation("Title is required (3-200 characters)."));
        description = BlankToNull(description);
        if (description is not null && description.Length > 2000)
            return Result<TrainingCourseDetails>.Fail(Errors.Validation("Description is limited to 2000 characters."));
        var row = new TrainingCourse
        {
            CourseId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            Title = title,
            Description = description,
            Status = CourseStatus.Draft,
            CurrentRevision = 1,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow,
            UpdatedAtUtc = clock.UtcNow
        };
        await courses.AddAsync(row, ct);
        await revisions.AddAsync(new TrainingCourseRevision
        {
            RevisionId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            CourseId = row.CourseId,
            RevisionNumber = 1,
            Title = title,
            Body = description,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        }, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<TrainingCourseDetails>.Fail(Errors.Conflict("Course changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "workforce.course.created",
            "course", row.CourseId.ToString(), "success", ct: ct);
        return Result<TrainingCourseDetails>.Ok(new TrainingCourseDetails(
            row.CourseId, row.Title, row.Description, row.Status, row.CurrentRevision, row.UpdatedAtUtc));
    }

    public async Task<Result<CourseRevisionDetails>> AddRevisionAsync(
        MembershipContext ctx, Guid courseId, string title, string? body,
        Guid? procedureDocId, int? procedureRevision, CancellationToken ct = default)
    {
        if (!ctx.Has("users.manage")) return Result<CourseRevisionDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CourseRevisionDetails>.Fail(writable.Error);
        var course = await courses.GetAsync(courseId, ct);
        if (course is null || course.OrgId != ctx.OrgId)
            return Result<CourseRevisionDetails>.Fail(Errors.NotFound("course", courseId.ToString()));
        if (course.Status == CourseStatus.Archived)
            return Result<CourseRevisionDetails>.Fail(Errors.Conflict("Archived courses cannot gain revisions."));
        title = (title ?? string.Empty).Trim();
        if (title.Length is < 3 or > 200)
            return Result<CourseRevisionDetails>.Fail(Errors.Validation("Title is required (3-200 characters)."));
        body = BlankToNull(body);
        if (body is not null && body.Length > 8000)
            return Result<CourseRevisionDetails>.Fail(Errors.Validation("Body is limited to 8000 characters."));
        if ((procedureDocId is null) != (procedureRevision is null))
            return Result<CourseRevisionDetails>.Fail(Errors.Validation("Procedure reference needs both document and revision."));
        course.CurrentRevision++;
        course.Title = title;
        course.UpdatedAtUtc = clock.UtcNow;
        await courses.UpdateAsync(course, ct);
        var rev = new TrainingCourseRevision
        {
            RevisionId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            CourseId = courseId,
            RevisionNumber = course.CurrentRevision,
            Title = title,
            Body = body,
            ProcedureDocId = procedureDocId,
            ProcedureRevision = procedureRevision,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await revisions.AddAsync(rev, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<CourseRevisionDetails>.Fail(Errors.Conflict("Course changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "workforce.course.revised",
            "course", courseId.ToString(), "success", detail: rev.RevisionNumber.ToString(), ct: ct);
        return Result<CourseRevisionDetails>.Ok(new CourseRevisionDetails(
            courseId, rev.RevisionNumber, rev.Title, rev.ProcedureDocId, rev.ProcedureRevision, rev.CreatedAtUtc));
    }

    public async Task<Result<TrainingCourseDetails>> SetStatusAsync(
        MembershipContext ctx, Guid courseId, string status, CancellationToken ct = default)
    {
        if (!ctx.Has("users.manage")) return Result<TrainingCourseDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TrainingCourseDetails>.Fail(writable.Error);
        var course = await courses.GetAsync(courseId, ct);
        if (course is null || course.OrgId != ctx.OrgId)
            return Result<TrainingCourseDetails>.Fail(Errors.NotFound("course", courseId.ToString()));
        status = (status ?? string.Empty).Trim();
        if (!CourseStatus.All.Contains(status, StringComparer.Ordinal))
            return Result<TrainingCourseDetails>.Fail(Errors.Validation("Unknown course status."));
        course.Status = status;
        course.UpdatedAtUtc = clock.UtcNow;
        await courses.UpdateAsync(course, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<TrainingCourseDetails>.Fail(Errors.Conflict("Course changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "workforce.course.status",
            "course", courseId.ToString(), "success", detail: status, ct: ct);
        return Result<TrainingCourseDetails>.Ok(new TrainingCourseDetails(
            course.CourseId, course.Title, course.Description, course.Status, course.CurrentRevision, course.UpdatedAtUtc));
    }
}

public sealed record EnrollmentDetails(
    Guid EnrollmentId, Guid CourseId, int RevisionNumber, Guid MembershipId, string Status,
    DateTimeOffset? CompletedAtUtc);

public sealed class EnrollmentService(
    ICourseEnrollmentStore enrollments,
    ITrainingCourseStore courses,
    IMembershipStore memberships,
    Notifications.NotificationService notifications,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOrganizationStore orgs)
{
    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    public async Task<Result<IReadOnlyList<EnrollmentDetails>>> ListForMemberAsync(
        MembershipContext ctx, Guid membershipId, CancellationToken ct = default)
    {
        if (!ctx.Has("users.read")) return Result<IReadOnlyList<EnrollmentDetails>>.Fail(Errors.Forbidden());
        var member = await memberships.GetAsync(membershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<EnrollmentDetails>>.Fail(Errors.NotFound("member", membershipId.ToString()));
        var rows = await enrollments.ListForMemberAsync(ctx.OrgId, membershipId, 100, ct);
        return Result<IReadOnlyList<EnrollmentDetails>>.Ok(rows.Select(ToDetails).ToList());
    }

    public async Task<Result<EnrollmentDetails>> EnrollAsync(
        MembershipContext ctx, Guid courseId, Guid membershipId, CancellationToken ct = default)
    {
        if (!ctx.Has("users.manage")) return Result<EnrollmentDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<EnrollmentDetails>.Fail(writable.Error);
        var course = await courses.GetAsync(courseId, ct);
        if (course is null || course.OrgId != ctx.OrgId)
            return Result<EnrollmentDetails>.Fail(Errors.NotFound("course", courseId.ToString()));
        if (course.Status == CourseStatus.Archived)
            return Result<EnrollmentDetails>.Fail(Errors.Validation("Archived courses do not enroll."));
        var member = await memberships.GetAsync(membershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId)
            return Result<EnrollmentDetails>.Fail(Errors.NotFound("member", membershipId.ToString()));
        var row = new CourseEnrollment
        {
            EnrollmentId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            CourseId = courseId,
            RevisionNumber = course.CurrentRevision,
            MembershipId = membershipId,
            Status = EnrollmentStatus.Enrolled,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow,
            UpdatedAtUtc = clock.UtcNow
        };
        await enrollments.AddAsync(row, ct);
        _ = await notifications.CreateAsync(ctx.OrgId, member.UserId,
            Notifications.NotificationEvents.TrainingEnrolled, "workforce",
            "course", courseId, null, ctx.MembershipId, ct,
            dedupeKey: $"{Notifications.NotificationEvents.TrainingEnrolled}:course:{row.EnrollmentId:N}:{member.UserId:N}");
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<EnrollmentDetails>.Fail(Errors.Conflict("Enrollment changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "workforce.enrollment.created",
            "member", membershipId.ToString(), "success", ct: ct);
        return Result<EnrollmentDetails>.Ok(ToDetails(row));
    }

    public async Task<Result<EnrollmentDetails>> SetStatusAsync(
        MembershipContext ctx, Guid enrollmentId, string status, CancellationToken ct = default)
    {
        if (!ctx.Has("users.manage")) return Result<EnrollmentDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<EnrollmentDetails>.Fail(writable.Error);
        var row = await enrollments.GetAsync(enrollmentId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<EnrollmentDetails>.Fail(Errors.NotFound("enrollment", enrollmentId.ToString()));
        status = (status ?? string.Empty).Trim();
        if (!EnrollmentStatus.All.Contains(status, StringComparer.Ordinal))
            return Result<EnrollmentDetails>.Fail(Errors.Validation("Unknown enrollment status."));
        row.Status = status;
        row.CompletedAtUtc = status == EnrollmentStatus.Completed ? clock.UtcNow : null;
        row.UpdatedAtUtc = clock.UtcNow;
        await enrollments.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<EnrollmentDetails>.Fail(Errors.Conflict("Enrollment changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "workforce.enrollment.status",
            "member", row.MembershipId.ToString(), "success", detail: status, ct: ct);
        return Result<EnrollmentDetails>.Ok(ToDetails(row));
    }

    private static EnrollmentDetails ToDetails(CourseEnrollment r) => new(
        r.EnrollmentId, r.CourseId, r.RevisionNumber, r.MembershipId, r.Status, r.CompletedAtUtc);
}
