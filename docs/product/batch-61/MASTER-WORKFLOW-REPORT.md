# MASTER WORKFLOW REPORT — What Dental Lab OS Actually Supports

A product owner or new developer can rely on this as the operational truth (all claims evidence-linked; uncertainties labeled).

## Complete workflows (usable end-to-end today)
Auth/session (password + OTP + org selection + recovery + revocation); org onboarding/configuration; memberships/roles/invitations with ceiling + revocation; clinics/dentists + portal scoping; case intake→submit→accept/reject→revise→complete/cancel; production lifecycle + bulk + saved views + comments/checklists/dependencies; QC inspections + idempotent rework; design approvals (exact-version) + revision threads; Studio measurements; procurement chain + inventory ledger with lot traceability; support tickets full lifecycle; file upload/sniff/version/attach/download; portal order/draft/submit/track; finance A/R + forecast + PDF; audit + Ops health + backups via tested scripts (Batch 58).

## Partially complete (usable with documented limits)
Studio 3D (viewer + points, no server mesh); analytics (counted-facts, capped, no cross-org); portal metrics on >200-case orgs (G-02); CatalogItemDetail editing scope; ClinicDetail discovery details.

## Incomplete (absent by scope — not started, not implied)
Notifications, SaaS billing/entitlements, automation rule engine, external providers/devices/webhooks, AI user surface + external model, cross-org analytics, retention purge jobs, production deployment + staging host, backup scheduler + RPO.

## Confirmed defects: none open (post-Batch 57 fix, re-verified green).
## Backend-only: outbox/job internals, audit reader, AI grounded answers. Frontend-only: none (every control calls a real endpoint).
## Release blockers: none product-side. P1-01 (witnessed backup/restore drill) blocks production *data*, not code.
## Highest-value improvements: G-02 portal metrics (B), G-01/G-03/G-04 polish batch (D/F) — all S-sized, frontend-only.
## Decisions needing the owner: commercial model, providers, automation scope, AI product, cross-org analytics, retention, SSO/residency, backup ownership/schedule, staging host, Test-DB orphans, Kestrel smoke follow-up, WCAG audit scope.
