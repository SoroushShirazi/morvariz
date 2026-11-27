// M06: case validation (mirrors CaseService guards so API and service never disagree).

using System;
using DentalLab.Domain.Cases;
using FluentValidation;

namespace DentalLab.Api.Cases;

public sealed class CaseLineRequestValidator : AbstractValidator<CaseLineRequest>
{
    public CaseLineRequestValidator()
    {
        RuleFor(x => x.CatalogItemId).NotEmpty();
        RuleFor(x => x.Tooth).NotEmpty().Must(ToothNumbering.IsValidFdi)
            .WithMessage("Tooth must be FDI notation (11-48 permanent, 51-85 deciduous).");
        RuleFor(x => x.Shade).NotEmpty().MinimumLength(1).MaximumLength(50);
        RuleFor(x => x.ShadeSystem).MaximumLength(32);
        RuleFor(x => x.Material).MaximumLength(100);
        RuleFor(x => x.ImplantSystem).MaximumLength(100);
        RuleFor(x => x.ImplantComponentRef).MaximumLength(100);
        RuleFor(x => x.UnitRole).MaximumLength(32);
        RuleFor(x => x.Quantity).InclusiveBetween(1, 32);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

public sealed class CreateCaseRequestValidator : AbstractValidator<CreateCaseRequest>
{
    public CreateCaseRequestValidator()
    {
        RuleFor(x => x.ClinicId).NotEmpty();
        RuleFor(x => x.PatientRef).NotEmpty().MinimumLength(1).MaximumLength(100);
        RuleFor(x => x.Priority).NotEmpty().Must(p => p == "Normal" || p == "Rush")
            .WithMessage("Priority must be Normal or Rush.");
        RuleFor(x => x.Notes).MaximumLength(2000);
        // Cascade stops Must on a null collection (the 2026-11-25 500: Count ran on null),
        // and null elements are rejected before the service dereferences them.
        RuleFor(x => x.Lines).Cascade(CascadeMode.Stop).NotNull().Must(l => l.Count is >= 1 and <= 64)
            .WithMessage("At least one case line is required (max 64).");
        RuleFor(x => x.Lines).Must(l => l is null || l.All(line => line is not null))
            .WithMessage("Case lines cannot contain null entries.");
        RuleForEach(x => x.Lines).SetValidator(new CaseLineRequestValidator());
    }
}

public sealed class ReviseCaseRequestValidator : AbstractValidator<ReviseCaseRequest>
{
    public ReviseCaseRequestValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.Priority).Must(p => p == "Normal" || p == "Rush")
            .When(x => x.Priority is not null).WithMessage("Priority must be Normal or Rush.");
    }
}

public sealed class UpdateDraftRequestValidator : AbstractValidator<UpdateDraftRequest>
{
    public UpdateDraftRequestValidator()
    {
        RuleFor(x => x.PatientRef).NotEmpty().MinimumLength(1).MaximumLength(100);
        RuleFor(x => x.Priority).NotEmpty().Must(p => p == "Normal" || p == "Rush")
            .WithMessage("Priority must be Normal or Rush.");
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.Lines).Cascade(CascadeMode.Stop).NotNull().Must(l => l.Count is >= 1 and <= 64)
            .WithMessage("At least one case line is required (max 64).");
        RuleFor(x => x.Lines).Must(l => l is null || l.All(line => line is not null))
            .WithMessage("Case lines cannot contain null entries.");
        RuleForEach(x => x.Lines).SetValidator(new CaseLineRequestValidator());
    }
}

public sealed class CaseActionRequestValidator : AbstractValidator<CaseActionRequest>
{
    public CaseActionRequestValidator() =>
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);}

public sealed class AssignCaseRequestValidator : AbstractValidator<AssignCaseRequest>
{
    public AssignCaseRequestValidator() => RuleFor(x => x.MembershipId).NotEmpty();
}

public sealed class AddTaskDependencyRequestValidator : AbstractValidator<AddTaskDependencyRequest>
{
    public AddTaskDependencyRequestValidator() => RuleFor(x => x.DependsOnTaskId).NotEmpty();
}

// G10: timeline entry validation (mirrors CaseService guards; Kind optional for
// backward compatibility — old clients sending only Body post Messages).
public sealed class CaseNoteRequestValidator : AbstractValidator<CaseNoteRequest>
{
    public CaseNoteRequestValidator()
    {
        RuleFor(x => x.Body).NotEmpty().MinimumLength(1).MaximumLength(2000);
        RuleFor(x => x.Kind).Must(k => k is null || k is "Message" or "Decision" or "Approval")
            .WithMessage("Kind must be Message, Decision, or Approval.");
    }
}

public sealed class CreateTaskRequestValidator : AbstractValidator<CreateTaskRequest>
{
    public CreateTaskRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MinimumLength(1).MaximumLength(200);
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.Priority).MaximumLength(16);
    }
}

public sealed class UpdateTaskRequestValidator : AbstractValidator<UpdateTaskRequest>
{
    public UpdateTaskRequestValidator()
    {
        RuleFor(x => x.Title).MaximumLength(200);
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.Priority).MaximumLength(16);
        RuleFor(x => x.ParentTaskId).Must(id => id != Guid.Empty).When(x => x.ParentTaskId.HasValue)
            .WithMessage("Unknown parent task.");
    }
}

public sealed class TaskReasonRequestValidator : AbstractValidator<TaskReasonRequest>
{
    public TaskReasonRequestValidator() =>
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(1).MaximumLength(2000);
}

public sealed class TaskCommentRequestValidator : AbstractValidator<TaskCommentRequest>
{
    public TaskCommentRequestValidator() =>
        RuleFor(x => x.Body).NotEmpty().MinimumLength(1).MaximumLength(2000);
}

// M38: saved-view shape validation is unwired (filter membership is the service's job);
// the validator classes were never registered and no endpoint constructs them — removed as dead code.

// G37: ticket shape validation (enum membership is the service's job, as with tasks).
public sealed class CreateTicketRequestValidator : AbstractValidator<CreateTicketRequest>
{
    public CreateTicketRequestValidator()
    {
        RuleFor(x => x.Category).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Priority).NotEmpty().MaximumLength(16);
        RuleFor(x => x.Title).NotEmpty().MinimumLength(1).MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(2000);
    }
}

public sealed class TicketResolutionRequestValidator : AbstractValidator<TicketResolutionRequest>
{
    public TicketResolutionRequestValidator() =>
        RuleFor(x => x.Resolution).NotEmpty().MinimumLength(3).MaximumLength(2000);
}

public sealed class TicketQueryValidator : AbstractValidator<TicketQuery>
{
    public TicketQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}

public sealed class RecordInspectionRequestValidator : AbstractValidator<RecordInspectionRequest>
{
    public RecordInspectionRequestValidator()
    {
        RuleFor(x => x.Verdict).NotEmpty().Must(v =>
                v is not null && (v.Equals("Pass", StringComparison.OrdinalIgnoreCase) ||
                v.Equals("Fail", StringComparison.OrdinalIgnoreCase)))
            .WithMessage("Verdict must be Pass or Fail.");
        RuleFor(x => x.Reason).MaximumLength(1000);
        RuleFor(x => x.TemplateRevisionNumber).GreaterThanOrEqualTo(1).When(x => x.TemplateRevisionNumber.HasValue);
    }
}

// Batch84: shape-only guards (ownership/state rules in the services).
public sealed class CreateOperationRequestValidator : AbstractValidator<CreateOperationRequest>
{
    public CreateOperationRequestValidator()
    {
        RuleFor(x => x.Type).NotEmpty().MinimumLength(1).MaximumLength(64);
    }
}

public sealed class OperateRequestValidator : AbstractValidator<OperateRequest>
{
    public OperateRequestValidator() { }
}

public sealed class CompleteOperationRequestValidator : AbstractValidator<CompleteOperationRequest>
{
    public CompleteOperationRequestValidator()
    {
        RuleFor(x => x.Outcome).MaximumLength(1000);
    }
}

public sealed class CreateObservationRequestValidator : AbstractValidator<CreateObservationRequest>
{
    public CreateObservationRequestValidator()
    {
        RuleFor(x => x.Item).NotEmpty().MinimumLength(1).MaximumLength(120);
        RuleFor(x => x.ObservedValue).NotEmpty().MinimumLength(1).MaximumLength(200);
        RuleFor(x => x.Unit).MaximumLength(16);
        RuleFor(x => x.Reference).MaximumLength(200);
        RuleFor(x => x.Result).Must(r => r is null || r is "Pass" or "Fail" or "Info")
            .WithMessage("Result must be Pass, Fail, Info, or omitted.");
    }
}

// Batch82: shape-only guards (ownership/version rules live in DesignHandoffService).
public sealed class CreateHandoffRequestValidator : AbstractValidator<CreateHandoffRequest>
{
    public CreateHandoffRequestValidator()
    {
        RuleFor(x => x.AssetId).NotEmpty();
        RuleFor(x => x.AssetVersion).GreaterThanOrEqualTo(1);
        RuleFor(x => x.Note).MaximumLength(2000);
    }
}

public sealed class CaseQueryValidator : AbstractValidator<CaseQuery>
{
    public CaseQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
        RuleFor(x => x.Sort).Must(s => s == "due" || s == "created" || s == "number")
            .WithMessage("Sort must be due, created, or number.");
        RuleFor(x => x.AssignedTo)
            .Must(v => v is null || v.Length <= 64)
            .WithMessage("Assignee filter is too long.");
        RuleFor(x => x.Due)
            .Must(v => v is null || v.Equals("overdue", StringComparison.OrdinalIgnoreCase)
                || v.Equals("today", StringComparison.OrdinalIgnoreCase)
                || v.Equals("week", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Due must be overdue, today, or week.");
    }
}

// G09-S2: design approval shape validation (binding/existence rules live in
// DesignApprovalService; vague approves are rejected there as 422).
public sealed class ApproveDesignRequestValidator : AbstractValidator<ApproveDesignRequest>
{
    public ApproveDesignRequestValidator()
    {
        RuleFor(x => x.AssetId).NotEmpty();
        RuleFor(x => x.Decision).Must(d => d is "Approved" or "Rejected")
            .WithMessage("Decision must be Approved or Rejected.");
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
    }
}

public sealed class PinDesignRequestValidator : AbstractValidator<PinDesignRequest>
{
    public PinDesignRequestValidator() => RuleFor(x => x.ApprovalId).NotEmpty();
}

public sealed class CreateRevisionRequestValidator : AbstractValidator<CreateRevisionRequest>
{
    public CreateRevisionRequestValidator()
    {
        RuleFor(x => x.AssetId).NotEmpty();
        RuleFor(x => x.Body).NotEmpty().MinimumLength(1).MaximumLength(2000);
        RuleFor(x => x.Tooth).MaximumLength(8)
            .Must(tooth => string.IsNullOrWhiteSpace(tooth) || ToothNumbering.IsValidFdi(tooth))
            .WithMessage("Tooth must be FDI notation (11-48 permanent, 51-85 deciduous).");
    }
}

public sealed class ResolveRevisionRequestValidator : AbstractValidator<ResolveRevisionRequest>
{
    public ResolveRevisionRequestValidator() =>
        RuleFor(x => x.ResolutionNote).NotEmpty().MinimumLength(3).MaximumLength(1000);
}
