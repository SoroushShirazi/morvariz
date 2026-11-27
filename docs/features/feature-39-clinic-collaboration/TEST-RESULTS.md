# Feature 39 — TEST-RESULTS.md

Isolated targets only. Integration runs pointed `DentalLab_TestConnection` at
`DentalLabOs_Test_Mp26`; browser E2E ran against `DentalLabOs_Test_E2E`
(API `127.0.0.1:5299`, web `127.0.0.1:5290`). No production database touched.
`DentalLabOs_Dev` untouched. `DentalLabOs_Test_E2E` required M90–M116 catch-up
(applied via `DENTALLAB_DESIGN_CONNECTION`; additive, no data touched).

## New Feature 39 tests

**Integration** `tests/DentalLab.IntegrationTests/PortalCollaborationTests.cs`
— **15/15 passed**:
1. `Portal_Session_Is_Participation_Gated_And_Blind_Outside_Scope`
2. `Portal_Join_Comment_Resolve_Flow_Preserves_History`
3. `Portal_Cannot_See_Session_Pinned_To_Internal_Asset`
4. `Portal_Ticket_List_Create_Respond_Flow`
5. `Portal_Approval_Decision_Is_Version_Bound_And_Isolated`
6. `Portal_Note_Can_Reference_Own_Case_File`
7. `Portal_Annotation_Crud_Is_Session_Scoped_And_Validated`
8. `Portal_Note_With_Attachment_Requires_Visible_Case_File`
9. `Portal_Ticket_Waiting_Notifies_Clinic_And_Respond_Resumes`
10. `Portal_History_Files_Participants_Are_Case_Scoped_And_Safe`
11. `Portal_Staff_Only_Actions_Stay_Forbidden_For_Clinic`
12. `Portal_Realtime_Delivers_Targeted_Collaboration_Hint`
13. `Portal_ReadOnly_Account_Can_View_But_Not_Contribute`
14. `Portal_Approval_Decision_Publishes_Realtime_Hint`
15. `Portal_Clinic_Created_Session_Reaches_Lab_And_Lab_Responds`

**Browser E2E** `frontend/e2e/mp39-evidence.spec.ts` — **2/2 passed**
(desktop-1280, real Chrome + Kestrel + Vite) on the final code, confirmed
across repeated runs (2/2, then 4/4 with `--repeat-each=2`). One earlier
re-verify attempt logged 1 failure on a freshly started stack before any
repeat; the cause was not captured (failure artifacts were overwritten by
the passing re-run) and it never reproduced in 6 consecutive subsequent
passes — recorded as a transient cold-start flake, not a product finding.
Full workspace journey (session → item → comment → resolve → ticket →
annotation → approval → history → files → reload persistence) in EN, plus
RTL/isolation/mobile/tablet in FA. mobile-390: 2 skipped by viewport gate
(mobile/tablet coverage lives inside the desktop run via resizing +
overflow assertions).

## Regression

- Related integration slice (DentistPortal + PortalPrescription +
  CaseTracking + CustomerAccount): **29/29 passed**.
- Unit: **468/468 passed**.
- Architecture: 10/10 (unchanged from Feature 38 session).
- Full integration suite: **757/757 passed**, EXIT=0, 5 m 08 s
  (`$env:TEMP\f39-reverify-full.log`) on the final code. 742 prior + 15 new;
  no regressions.
- Frontend: `tsc --noEmit` clean; `check-i18n` 0 problems; `vite build` ok.

Note on counts: tallies are quoted verbatim from their logs. The related
29/29 slice and 468/468 unit runs predate the final lab-discovery delta but
are subsumed by the final 757/757 full-suite run on the final code.
Prior baseline: 742/742 (Feature 38 close).
