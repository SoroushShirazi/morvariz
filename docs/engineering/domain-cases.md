# Domain: Cases invariants

Owner: Engineer #16 (workstream W3-domain-cases).
Scope: `src/DentalLab.Domain/Cases/**` — pure invariants only (no stores, no clock, no new dependencies).

## Invariant catalog

| # | Invariant | Owner type | Previous location | Test |
|---|-----------|------------|-------------------|------|
| 1 | Case status lifecycle: Draft→Submitted/Cancelled; Submitted→Accepted/Rejected/Cancelled (+Submitted revise loop); Accepted→Submitted(revise)/Completed/Cancelled; Rejected/Cancelled/Completed terminal | `CaseLifecycle` (`CaseInvariants.cs`); `Case.TransitionTo` (`Case.cs`) | `CaseService` Submit/Accept/Reject/Cancel/Complete/Revise guards (`src/DentalLab.Application/Cases/CaseService.cs`) | `Legal_transitions_succeed_and_mutate_status`, `Illegal_transitions_fail_and_keep_status`, `Terminal_states_accept_no_transition` |
| 2 | Closed cases (Rejected/Cancelled/Completed) reject edits, line adds, and assignment | `CaseLifecycle.EnsureMutable` / `IsTerminal` | `CaseService` per-method status checks (AddLine, UpdateDraft, Assign) | `Closed_case_mutation_is_rejected`, `Non_terminal_states_are_mutable` |
| 3 | Per-line field rules: FDI tooth, shade 1–50, shade-system ≤32, material ≤100, implant-system ≤100, implant-component ≤100, unit-role ≤32, quantity 1–32, notes ≤2000 | `CaseLinePolicy.Validate`; `CaseLine.Validate` (`Case.cs`) | `CaseService.ValidateLineAsync` (field half; catalog existence/activity stays in the service — it needs the catalog store) | `Valid_line_passes`, `Invalid_tooth_is_rejected`, `Missing_shade_is_rejected`, `Shade_over_50_chars_is_rejected`, `Quantity_outside_1_to_32_is_rejected`, `Overlong_optional_fields_are_rejected`, `Line_notes_over_2000_chars_are_rejected` |
| 4 | Line-set size 1–64 | `CaseLinePolicy.ValidateLineSet` | `CaseService` Create/UpdateDraft/CorrectSubmittedIntake/AddLine count checks | `Line_set_requires_1_to_64_lines` |
| 5 | Line uniqueness: same trimmed tooth + same catalog item among active lines (409, never silent second row) | `CaseLinePolicy.IsDuplicateOf`; `CaseLine.IsDuplicateOf` | `CaseService.AddLineAsync` pre-check + unique-index catch | `Duplicate_tooth_plus_catalog_item_is_detected`, `Same_tooth_different_catalog_item_is_not_a_duplicate`, `Same_catalog_different_tooth_is_not_a_duplicate`, `Cancelled_lines_do_not_block_reuse` |
| 6 | FDI parse with Result/Error (no exceptions for business failures) | `ToothNumbering.ParseFdi` (`ToothNumbering.cs`) | `ToothNumbering.TryParseFdi` bool pattern consumed ad hoc at every boundary | `ParseFdi_returns_position_for_valid_input`, `ParseFdi_returns_validation_error_for_invalid_input` |
| 7 | Revision creation guard: actor required, reason 3–500; rows immutable once written (no domain mutators) | `CaseRevisionPolicy.ValidateNew` | `CaseService` Revise/CorrectSubmittedIntake reason checks | `Revision_requires_reason_of_3_to_500_chars`, `Revision_requires_an_actor`, `Valid_revision_creation_passes` |
| 8 | Revision-request lifecycle: Open→Resolved / Open→Rejected, terminal (no reopen); resolution note 3–1000 | `DesignRevisionLifecycle`; `DesignRevisionRequest.Close` (`DesignRevisionRequest.cs`) | `DesignRevisionService.CloseAsync` | `Open_request_closes_to_terminal_states`, `Closed_request_cannot_reopen_or_change`, `Closing_requires_3_to_1000_char_note` |
| 9 | Branch-transfer lifecycle: Pending→Accepted / Pending→Declined, terminal | `BranchTransferLifecycle`; `CaseBranchTransfer.Decide` (`CaseBranchTransfer.cs`) | `CaseBranchService` transfer accept/decline guards | `Pending_transfer_decides_to_terminal_states`, `Decided_transfer_cannot_change` |

## Service-duplicated invariants (reported, not edited)

Per workstream rules Application/Infrastructure/Api files were not touched. The following
service code duplicates rules now owned by the domain and should delegate to it in a
follow-up owned by the service workstream:

- `CaseService` status guards (Submit/Accept/Reject/Cancel/Complete/Revise/AddLine/UpdateDraft/Assign) → `CaseLifecycle`.
- `CaseService.ValidateLineAsync` field half → `CaseLinePolicy.Validate`; duplicate pre-check → `CaseLinePolicy.IsDuplicateOf`.
- `DesignRevisionService.CloseAsync` → `DesignRevisionRequest.Close` / `DesignRevisionLifecycle`.
- `CaseBranchService` accept/decline → `CaseBranchTransfer.Decide` / `BranchTransferLifecycle`.

## Fixed bugs (old code allowed an illegal state)

1. **Untrimmed duplicate bypass in `AddLineAsync`.** The pre-check compares the raw
   `input.Tooth` (`string.Equals(l.Tooth, input.Tooth, Ordinal)`), while stored rows are
   trimmed at insert. Adding tooth `"11 "` to a case that already holds `"11"` for the same
   catalog item passes the pre-check and only fails later (if at all) at the unique index.
   The domain `IsDuplicateOf` compares trimmed teeth, so the illegal state is rejected up
   front. Repro (domain-level): `NewLine("11", item).IsDuplicateOf(NewLine("11 ", item))`
   is `true` in the domain while the old service pre-check returned `false`.
   Pinned by `Untrimmed_tooth_still_matches_duplicate`.
2. **Intra-set duplicates in full-replacement payloads.** `UpdateDraftAsync` and
   `CorrectSubmittedIntakeAsync` validate each line individually but never check the
   replacement set against itself: a payload containing the same tooth + catalog item twice
   was persisted as two active rows. `CaseLinePolicy.FindIntraSetDuplicate` detects this;
   services do not call it yet (service edits are out of scope for this workstream), so the
   helper plus `Intra_set_duplicate_is_found` pin the rule for the owning service to adopt.

## Verification

- `dotnet test tests/DentalLab.UnitTests --filter FullyQualifiedName~CaseDomainInvariant` → **73/73 passed**.
- Full suite `dotnet test tests/DentalLab.UnitTests` → **700/700 passed**.

No behavior change visible to callers: all messages reuse the existing service wording
(`conflict`/`validation` codes identical), and services still enforce their own guards;
the domain now owns the pure rules alongside them.
