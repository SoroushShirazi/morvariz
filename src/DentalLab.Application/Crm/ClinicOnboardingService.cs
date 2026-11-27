// G39 (fazes 381-390): clinic onboarding journey (REQ-ONB, P2413).
// Read-only progress derived from persisted business state — no new tables, no
// migration, no invented policies. A new clinic created with just a name starts
// incomplete on every step; completing the underlying records (edit clinic, add
// dentist, attach a case file) flips steps to complete, so progress survives
// refreshes and restarts by construction and resumes by reopening the checklist.
// Steps (all required — P2413 marks none optional):
// - info: contact name + a reachable contact (email or phone).
// - users: >=1 active dentist (dentists are the clinic-scoped user/contact
//   mechanism; org invitations are org-level with no clinic link, so they
//   cannot honestly satisfy a per-clinic step).
// - order-method: PreferredChannel recorded (free-form by design — no channel
//   policy exists to enforce).
// - files: >=1 non-deleted asset linked to one of the clinic's cases
//   (needs assets.read; otherwise the step is gated, never assumed).
// - settings: agreed settings recorded as Preferences (saved via UpdateClinic,
//   which persists + audits clinic.updated).
// Core needs crm.read + cases.read. Overall complete requires every step
// complete; a gated step keeps the clinic incomplete. Manager follow-up is the
// overview list (incomplete clinics + missing step keys); production tasks are
// case-bound and invitations are org-level, so no suitable push mechanism
// exists — follow-up stays human (E-510-07).

using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Crm;

public sealed class ClinicOnboardingService(
    IClinicStore clinics,
    IDentistStore dentists,
    ICaseStore cases,
    ICaseAssetLinkStore links,
    IClock clock)
{
    public const string StepInfo = "info";
    public const string StepUsers = "users";
    public const string StepOrderMethod = "order-method";
    public const string StepFiles = "files";
    public const string StepSettings = "settings";

    private static readonly string[] RequiredSteps =
        [StepInfo, StepUsers, StepOrderMethod, StepFiles, StepSettings];

    private const int CaseProbeCap = 25;
    private const int OverviewPageMax = 25;

    public async Task<Result<ClinicOnboarding>> ProgressAsync(
        MembershipContext ctx, Guid clinicId, CancellationToken ct = default)
    {
        if (!ctx.Has("crm.read")) return Result<ClinicOnboarding>.Fail(Errors.Forbidden());
        if (!ctx.Has("cases.read")) return Result<ClinicOnboarding>.Fail(Errors.Forbidden());
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result<ClinicOnboarding>.Fail(Errors.NotFound("clinic", clinicId.ToString()));

        var steps = await ComputeStepsAsync(ctx, clinic.OrgId, clinicId,
            clinic.ContactName, clinic.Email, clinic.Phone,
            clinic.PreferredChannel, clinic.Preferences, ct);
        return Result<ClinicOnboarding>.Ok(ToOnboarding(clinicId, clinic.Name, steps));
    }

    public async Task<Result<OnboardingOverview>> OverviewAsync(
        MembershipContext ctx, int page, int pageSize, CancellationToken ct = default)
    {
        if (!ctx.Has("crm.read")) return Result<OnboardingOverview>.Fail(Errors.Forbidden());
        if (!ctx.Has("cases.read")) return Result<OnboardingOverview>.Fail(Errors.Forbidden());
        page = page <= 0 ? 1 : page;
        pageSize = pageSize is < 1 or > OverviewPageMax ? OverviewPageMax : pageSize;

        var found = await clinics.SearchAsync(ctx.OrgId, null, true, page, pageSize, ct);
        var items = new List<OnboardingOverviewItem>();
        foreach (var clinic in found.Items)
        {
            var steps = await ComputeStepsAsync(ctx, clinic.OrgId, clinic.ClinicId,
                clinic.ContactName, clinic.Email, clinic.Phone,
                clinic.PreferredChannel, clinic.Preferences, ct);
            var onb = ToOnboarding(clinic.ClinicId, clinic.Name, steps);
            items.Add(new OnboardingOverviewItem(
                onb.ClinicId, onb.ClinicName, onb.Complete,
                onb.CompletedCount, onb.RequiredCount,
                onb.Steps.Where(s => !s.Complete).Select(s => s.Key).ToList()));
        }
        return Result<OnboardingOverview>.Ok(new OnboardingOverview(
            items, found.Total, found.Total > found.Items.Count));
    }

    private async Task<List<OnboardingStep>> ComputeStepsAsync(
        MembershipContext ctx, Guid orgId, Guid clinicId,
        string? contactName, string? email, string? phone,
        string? preferredChannel, string? preferences,
        CancellationToken ct)
    {
        var steps = new List<OnboardingStep>();

        var missingInfo = new List<string>();
        if (string.IsNullOrWhiteSpace(contactName)) missingInfo.Add("contact-name");
        if (string.IsNullOrWhiteSpace(email) && string.IsNullOrWhiteSpace(phone))
            missingInfo.Add("contact-reach");
        steps.Add(new OnboardingStep(StepInfo, missingInfo.Count == 0, false, missingInfo));

        var activeDentists = await dentists.ListByClinicAsync(orgId, clinicId, false, ct);
        steps.Add(new OnboardingStep(StepUsers,
            activeDentists.Any(d => d.IsActive), false,
            activeDentists.Any(d => d.IsActive) ? [] : ["dentist"]));

        steps.Add(new OnboardingStep(StepOrderMethod,
            !string.IsNullOrWhiteSpace(preferredChannel), false,
            string.IsNullOrWhiteSpace(preferredChannel) ? ["order-method"] : []));

        // Files: needs assets.read. Without it the step is gated — the clinic
        // stays incomplete and the UI says which permission is missing.
        if (!ctx.Has("assets.read"))
        {
            steps.Add(new OnboardingStep(StepFiles, false, true, ["permission:assets.read"]));
        }
        else
        {
            var casePage = await cases.SearchAsync(orgId, null, null, null, clinicId,
                includeClosed: true, sort: "newest", page: 1, pageSize: CaseProbeCap, ct: ct);
            var hasFile = false;
            foreach (var kase in casePage.Items)
            {
                ct.ThrowIfCancellationRequested();
                var assets = await links.ListAssetsForCaseAsync(orgId, kase.CaseId, ct);
                if (assets.Count > 0) { hasFile = true; break; }
            }
            steps.Add(new OnboardingStep(StepFiles, hasFile, false,
                hasFile ? [] : ["case-file"]));
        }

        steps.Add(new OnboardingStep(StepSettings,
            !string.IsNullOrWhiteSpace(preferences), false,
            string.IsNullOrWhiteSpace(preferences) ? ["agreed-settings"] : []));

        return steps;
    }

    private ClinicOnboarding ToOnboarding(Guid clinicId, string name, List<OnboardingStep> steps)
    {
        var completed = steps.Count(s => s.Complete);
        return new ClinicOnboarding(clinicId, name, completed == RequiredSteps.Length,
            completed, RequiredSteps.Length, steps, clock.UtcNow);
    }
}
