// W3 domain-cases: invariant tests for rules owned by DentalLab.Domain.Cases.
// Each test pins a rule mirrored from an Application-service guard; services keep
// their I/O-bound checks (tenant scope, permissions, catalog existence) while the
// pure state/field rules below must hold regardless of caller.

using DentalLab.Domain.Cases;

namespace DentalLab.UnitTests;

public sealed class CaseDomainInvariantTests
{
    private static Case NewCase(CaseStatus status = CaseStatus.Draft) => new()
    {
        CaseId = Guid.NewGuid(),
        OrgId = Guid.NewGuid(),
        CaseNumber = "C-2026-0001",
        Status = status,
        ClinicId = Guid.NewGuid(),
        PatientRef = "P-1",
    };

    private static CaseLine NewLine(
        string tooth = "11",
        Guid? catalogItemId = null,
        string shade = "A2",
        int quantity = 1,
        CaseLineStatus status = CaseLineStatus.Active) => new()
        {
            CaseLineId = Guid.NewGuid(),
            OrgId = Guid.NewGuid(),
            CaseId = Guid.NewGuid(),
            CatalogItemId = catalogItemId ?? Guid.NewGuid(),
            Tooth = tooth,
            Shade = shade,
            Quantity = quantity,
            Status = status,
        };

    // ---- Status transitions (mirrors CaseService Submit/Accept/Reject/Cancel/Complete/Revise) ----

    [Theory]
    [InlineData(CaseStatus.Draft, CaseStatus.Submitted)]
    [InlineData(CaseStatus.Draft, CaseStatus.Cancelled)]
    [InlineData(CaseStatus.Submitted, CaseStatus.Accepted)]
    [InlineData(CaseStatus.Submitted, CaseStatus.Rejected)]
    [InlineData(CaseStatus.Submitted, CaseStatus.Cancelled)]
    [InlineData(CaseStatus.Submitted, CaseStatus.Submitted)] // revise-in-place loop
    [InlineData(CaseStatus.Accepted, CaseStatus.Submitted)] // revise returns for re-approval
    [InlineData(CaseStatus.Accepted, CaseStatus.Completed)]
    [InlineData(CaseStatus.Accepted, CaseStatus.Cancelled)]
    public void Legal_transitions_succeed_and_mutate_status(CaseStatus from, CaseStatus to)
    {
        var kase = NewCase(from);
        var result = kase.TransitionTo(to);
        Assert.True(result.IsSuccess, result.Error?.ToString());
        Assert.Equal(to, kase.Status);
    }

    [Theory]
    [InlineData(CaseStatus.Draft, CaseStatus.Accepted)]
    [InlineData(CaseStatus.Draft, CaseStatus.Rejected)]
    [InlineData(CaseStatus.Draft, CaseStatus.Completed)]
    [InlineData(CaseStatus.Submitted, CaseStatus.Completed)]
    [InlineData(CaseStatus.Submitted, CaseStatus.Draft)]
    [InlineData(CaseStatus.Accepted, CaseStatus.Draft)]
    [InlineData(CaseStatus.Accepted, CaseStatus.Rejected)]
    [InlineData(CaseStatus.Accepted, CaseStatus.Accepted)]
    [InlineData(CaseStatus.Rejected, CaseStatus.Submitted)]
    [InlineData(CaseStatus.Cancelled, CaseStatus.Draft)]
    [InlineData(CaseStatus.Completed, CaseStatus.Submitted)]
    [InlineData(CaseStatus.Completed, CaseStatus.Cancelled)]
    public void Illegal_transitions_fail_and_keep_status(CaseStatus from, CaseStatus to)
    {
        var kase = NewCase(from);
        var result = kase.TransitionTo(to);
        Assert.True(result.IsFailure);
        Assert.Equal("conflict", result.Error!.Code);
        Assert.Equal(from, kase.Status);
    }

    [Theory]
    [InlineData(CaseStatus.Rejected)]
    [InlineData(CaseStatus.Cancelled)]
    [InlineData(CaseStatus.Completed)]
    public void Terminal_states_accept_no_transition(CaseStatus terminal)
    {
        Assert.Empty(CaseLifecycle.AllowedFrom(terminal));
        Assert.True(CaseLifecycle.IsTerminal(terminal));
        foreach (var target in Enum.GetValues<CaseStatus>())
            Assert.False(CaseLifecycle.CanTransition(terminal, target));
    }

    [Theory]
    [InlineData(CaseStatus.Draft)]
    [InlineData(CaseStatus.Submitted)]
    [InlineData(CaseStatus.Accepted)]
    public void Non_terminal_states_are_mutable(CaseStatus status)
    {
        Assert.False(CaseLifecycle.IsTerminal(status));
        Assert.True(CaseLifecycle.EnsureMutable(status, "edited").IsSuccess);
    }

    [Theory]
    [InlineData(CaseStatus.Rejected)]
    [InlineData(CaseStatus.Cancelled)]
    [InlineData(CaseStatus.Completed)]
    public void Closed_case_mutation_is_rejected(CaseStatus closed)
    {
        // Wrong-scenario: editing / assigning / adding lines to a closed case.
        var result = CaseLifecycle.EnsureMutable(closed, "edited");
        Assert.True(result.IsFailure);
        Assert.Equal("conflict", result.Error!.Code);
    }

    // ---- CaseLine validation (mirrors CaseService.ValidateLineAsync field rules) ----

    [Fact]
    public void Valid_line_passes()
    {
        Assert.True(NewLine().Validate().IsSuccess);
    }

    [Theory]
    [InlineData("09")]
    [InlineData("99")]
    [InlineData("A1")]
    [InlineData("")]
    [InlineData("  ")]
    public void Invalid_tooth_is_rejected(string tooth)
    {
        var result = NewLine(tooth: tooth).Validate();
        Assert.True(result.IsFailure);
        Assert.Equal("validation", result.Error!.Code);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Missing_shade_is_rejected(string shade)
    {
        var result = NewLine(shade: shade).Validate();
        Assert.True(result.IsFailure);
        Assert.Equal("validation", result.Error!.Code);
    }

    [Fact]
    public void Shade_over_50_chars_is_rejected()
    {
        Assert.True(NewLine(shade: new string('A', 51)).Validate().IsFailure);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(33)]
    public void Quantity_outside_1_to_32_is_rejected(int quantity)
    {
        Assert.True(NewLine(quantity: quantity).Validate().IsFailure);
    }

    [Fact]
    public void Overlong_optional_fields_are_rejected()
    {
        var line = NewLine();
        line.Material = new string('M', 101);
        Assert.True(line.Validate().IsFailure);
        line.Material = null;
        line.ImplantSystem = new string('I', 101);
        Assert.True(line.Validate().IsFailure);
        line.ImplantSystem = null;
        line.ImplantComponentRef = new string('C', 101);
        Assert.True(line.Validate().IsFailure);
        line.ImplantComponentRef = null;
        line.UnitRole = new string('U', 33);
        Assert.True(line.Validate().IsFailure);
    }

    [Fact]
    public void Line_notes_over_2000_chars_are_rejected()
    {
        var line = NewLine();
        line.Notes = new string('N', 2001);
        Assert.True(line.Validate().IsFailure);
    }

    [Fact]
    public void Line_set_requires_1_to_64_lines()
    {
        Assert.True(CaseLinePolicy.ValidateLineSet(Array.Empty<CaseLine>()).IsFailure);
        Assert.True(CaseLinePolicy.ValidateLineSet(new List<CaseLine> { NewLine() }).IsSuccess);
        var tooMany = Enumerable.Range(0, 65).Select(_ => NewLine()).ToList();
        var result = CaseLinePolicy.ValidateLineSet(tooMany);
        Assert.True(result.IsFailure);
        Assert.Equal("validation", result.Error!.Code);
    }

    // ---- Line uniqueness ----

    [Fact]
    public void Duplicate_tooth_plus_catalog_item_is_detected()
    {
        var item = Guid.NewGuid();
        var a = NewLine(tooth: "11", catalogItemId: item);
        var b = NewLine(tooth: "11", catalogItemId: item);
        Assert.True(b.IsDuplicateOf(a));
    }

    [Fact]
    public void Same_tooth_different_catalog_item_is_not_a_duplicate()
    {
        var a = NewLine(tooth: "11");
        var b = NewLine(tooth: "11");
        Assert.False(b.IsDuplicateOf(a));
    }

    [Fact]
    public void Same_catalog_different_tooth_is_not_a_duplicate()
    {
        var item = Guid.NewGuid();
        var a = NewLine(tooth: "11", catalogItemId: item);
        var b = NewLine(tooth: "12", catalogItemId: item);
        Assert.False(b.IsDuplicateOf(a));
    }

    [Fact]
    public void Cancelled_lines_do_not_block_reuse()
    {
        var item = Guid.NewGuid();
        var cancelled = NewLine(tooth: "11", catalogItemId: item, status: CaseLineStatus.Cancelled);
        var active = NewLine(tooth: "11", catalogItemId: item);
        Assert.False(active.IsDuplicateOf(cancelled));
    }

    [Fact]
    public void Untrimmed_tooth_still_matches_duplicate()
    {
        // Fixed gap: the service AddLineAsync pre-check compares the raw input tooth,
        // so "11 " would slip past while the stored row is trimmed to "11".
        var item = Guid.NewGuid();
        var stored = NewLine(tooth: "11", catalogItemId: item);
        var incoming = NewLine(tooth: "11 ", catalogItemId: item);
        Assert.True(incoming.IsDuplicateOf(stored));
    }

    [Fact]
    public void Intra_set_duplicate_is_found()
    {
        var item = Guid.NewGuid();
        var lines = new List<CaseLine>
        {
            NewLine(tooth: "11", catalogItemId: item),
            NewLine(tooth: "12", catalogItemId: Guid.NewGuid()),
            NewLine(tooth: "11", catalogItemId: item),
        };
        var dup = CaseLinePolicy.FindIntraSetDuplicate(lines);
        Assert.NotNull(dup);
        Assert.Equal((0, 2), dup!.Value);
    }

    [Fact]
    public void Clean_set_has_no_intra_set_duplicate()
    {
        var lines = new List<CaseLine> { NewLine(tooth: "11"), NewLine(tooth: "12") };
        Assert.Null(CaseLinePolicy.FindIntraSetDuplicate(lines));
    }

    // ---- ToothNumbering.Parse (Result/Error, no exceptions) ----

    [Theory]
    [InlineData("11")]
    [InlineData("48")]
    [InlineData("51")]
    [InlineData("85")]
    [InlineData(" 36 ")]
    public void ParseFdi_returns_position_for_valid_input(string value)
    {
        var result = ToothNumbering.ParseFdi(value);
        Assert.True(result.IsSuccess, result.Error?.ToString());
        Assert.Equal(value.Trim(), result.Value.Code);
    }

    [Theory]
    [InlineData("09")]
    [InlineData("99")]
    [InlineData("")]
    [InlineData(null)]
    public void ParseFdi_returns_validation_error_for_invalid_input(string? value)
    {
        var result = ToothNumbering.ParseFdi(value);
        Assert.True(result.IsFailure);
        Assert.Equal("validation", result.Error!.Code);
    }

    // ---- Revision immutability / creation guard ----

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("ab")]
    public void Revision_requires_reason_of_3_to_500_chars(string reason)
    {
        Assert.True(CaseRevisionPolicy.ValidateNew(Guid.NewGuid(), reason).IsFailure);
    }

    [Fact]
    public void Revision_requires_an_actor()
    {
        Assert.True(CaseRevisionPolicy.ValidateNew(Guid.Empty, "shade corrected").IsFailure);
    }

    [Fact]
    public void Valid_revision_creation_passes()
    {
        Assert.True(CaseRevisionPolicy.ValidateNew(Guid.NewGuid(), "shade corrected").IsSuccess);
    }

    // ---- Design revision-request lifecycle ----

    [Theory]
    [InlineData(RevisionRequestStatuses.Resolved)]
    [InlineData(RevisionRequestStatuses.Rejected)]
    public void Open_request_closes_to_terminal_states(string target)
    {
        var request = new DesignRevisionRequest
        {
            RequestId = Guid.NewGuid(),
            Status = RevisionRequestStatuses.Open,
        };
        Assert.True(request.Close(target, "confirmed with the clinic").IsSuccess);
        Assert.Equal(target, request.Status);
        Assert.Equal("confirmed with the clinic", request.ResolutionNote);
    }

    [Fact]
    public void Closed_request_cannot_reopen_or_change()
    {
        var request = new DesignRevisionRequest
        {
            RequestId = Guid.NewGuid(),
            Status = RevisionRequestStatuses.Resolved,
        };
        Assert.True(request.Close(RevisionRequestStatuses.Rejected, "second thoughts").IsFailure);
        Assert.True(request.Close(RevisionRequestStatuses.Open, "reopen attempt").IsFailure);
        Assert.Equal(RevisionRequestStatuses.Resolved, request.Status);
    }

    [Fact]
    public void Closing_requires_3_to_1000_char_note()
    {
        var request = new DesignRevisionRequest
        {
            RequestId = Guid.NewGuid(),
            Status = RevisionRequestStatuses.Open,
        };
        Assert.True(request.Close(RevisionRequestStatuses.Resolved, "no").IsFailure);
        Assert.Equal(RevisionRequestStatuses.Open, request.Status);
    }

    // ---- Branch-transfer lifecycle ----

    [Theory]
    [InlineData(BranchTransferStatuses.Accepted)]
    [InlineData(BranchTransferStatuses.Declined)]
    public void Pending_transfer_decides_to_terminal_states(string target)
    {
        var transfer = new CaseBranchTransfer
        {
            TransferId = Guid.NewGuid(),
            Status = BranchTransferStatuses.Pending,
        };
        Assert.True(transfer.Decide(target).IsSuccess);
        Assert.Equal(target, transfer.Status);
    }

    [Fact]
    public void Decided_transfer_cannot_change()
    {
        var transfer = new CaseBranchTransfer
        {
            TransferId = Guid.NewGuid(),
            Status = BranchTransferStatuses.Accepted,
        };
        Assert.True(transfer.Decide(BranchTransferStatuses.Declined).IsFailure);
        Assert.Equal(BranchTransferStatuses.Accepted, transfer.Status);
    }
}
