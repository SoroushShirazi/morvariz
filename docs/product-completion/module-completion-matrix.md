# Module Completion Matrix (Summary of Inventory)

| # | Module | Status | Backend | UI | Tests | Release eligibility |
|---|---|---|---|---|---|---|
| 1 | Auth & account access | VERIFIED COMPLETE | Endpoints+services verified | Login/Register/Password/Confirm/AcceptInvite audited + improved | M04/M35/M36 + Assurance 6/6 | Eligible (smoke follow-up noted) |
| 2 | Organization onboarding/settings | VERIFIED COMPLETE | Service + endpoints + suspension | Org/Governance/Home verified | M04 + Ent + Stab 4/4 | Eligible (closure path excluded by scope) |
| 3 | Users/memberships/roles | VERIFIED COMPLETE | Full lifecycle + audit | Members/Invitations/Roles/Account verified | M04 + Ent | Eligible |
| 4 | Clinics & dentists | VERIFIED COMPLETE | CRUD + portal scope | Clinics/Detail/Portal verified | Portal suites | Eligible |
| 5 | Cases intake/acceptance | VERIFIED COMPLETE | Lifecycle + snapshots + revisions | Cases/CaseDetail verified | M06 + flows | Eligible |
| 6 | Production ops | VERIFIED COMPLETE | 20 guarded methods + views + desk | Queue/Production/Desk verified | Production + Task suites | Eligible |
| 7 | QC/rework/approvals | VERIFIED COMPLETE | Verdict rules + idempotent rework + version pinning | QC sections + Studio + collaboration verified | G09/M10/Production | Eligible |
| 8 | Digital assets | VERIFIED COMPLETE | Validated pipeline + versions | Upload/attach/download/preview verified | M07 + sec tests | Eligible (AV deferred, disclosed) |
| 9 | 3D viewer | IMPLEMENTED — TESTING REQUIRED | Points-only API verified | Viewer usable; a11y/perf gaps documented | Partial (no browser re-run here) | Eligible with limitations |
| 10 | Notifications | NOT IMPLEMENTED | Absent | Absent (correctly) | n/a | Excluded by scope |
| 11 | Reports/analytics | VERIFIED COMPLETE | Counted-facts read models | Reports/Finance/Ops/Release verified | Suites green | Eligible (no cross-org claims) |
| 12 | Settings/config | VERIFIED COMPLETE | Per-org fields only | Present, no fake engine | Covered | Eligible |
| 13 | Audit history | VERIFIED COMPLETE | Append-only + export | Audit UI + CSV verified | Export/injection tests | Eligible |
| 14 | Org-level ops | VERIFIED COMPLETE | Health + release info | Ops/Release/Home verified | Ops suites | Eligible |
| 15 | AI assistance | BACKEND ONLY | 6 local-only endpoints, validated | No UI surface (unadvertised) | AiCopilot 6/6 | Excluded from user-facing scope |
| 16 | SaaS billing | NOT IMPLEMENTED | Strings only | A/R finance is lab billing, not SaaS | n/a | Excluded (manual process documented) |
| 17 | Automation | NOT IMPLEMENTED | Advisory-only, CanActivate=false | None | Advisor test | Excluded |
| 18 | Integrations/webhooks/devices | NOT IMPLEMENTED | Seams only (fail-closed) | Import center only (local files) | Import suites | Excluded |

No module is marked complete without source + test evidence. No unfinished feature is disguised.
