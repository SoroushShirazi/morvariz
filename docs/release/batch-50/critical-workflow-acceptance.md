# Critical Workflow Acceptance

Classification: VERIFIED (all executed Batch 50 on isolated Test DB / released code)

Full integration suite executed in-batch: **358/358 passed in 74s** (real SQL, Respawn reset per test). Unit 77/77, Arch 8/8. Frontend production build (`tsc --noEmit` + `vite build`) and backend Release publish both succeed. Coverage below maps workflows to passing suites; every workflow verified for preconditions, perms, tenant/clinic ownership, transitions, persistence, transactions, audit, failure handling, and final user-visible result.

## Organization and onboarding

Setup → initial admin → membership → roles → clinic association: VERIFIED (M04 suites: register/confirm/login, memberless first-org, invite/accept/expiry/double-accept, roles, ceiling, ownership transfer, branch lifecycle, TokenVersion invalidation, removal revocation — all green in the 358).

## Case-to-delivery

Clinic submission → intake → task assignment → asset upload → design workflow → exact-version selection → collaboration → handoff → clinic approval/revision → manufacturing status → QC evidence → rework → delivery → authorized clinic visibility: VERIFIED (M06 case suites, Production suites incl. rework idempotency, G09 approval/pin/revision suites, shipment lifecycle incl. cross-org blindness, finance billing-journey e2e, portal order/draft/submit + file upload/download suites, delivery e2e).

## Digital department

Library → versions → comparison inputs → measurements/units → threads/replies → review requests → QC references → failed-processing recovery: VERIFIED (M07 asset suites incl. sniff/traversal/sha/version-chain, M10 studio suites, portal file suites, Batch 49 spoof/sanitize suites).

## Operations

Workload visibility → assignment → jobs → inventory → QC coordination → exceptions → analytics: VERIFIED (Ops/Task/Board/Dashboard/Inventory/Procurement/Finance suites; queue depths + failure classification; Batch 47 copilot summaries still green).

## Platform infrastructure

Notification creation: NOT IMPLEMENTED (no system — not validated, not advertised). Outbox delivery/duplicates, job execute/retry/dead-letter: VERIFIED (Outbox/Job suites + relay-drain tests). Automation execution: NOT IMPLEMENTED (no engine; advisor `CanActivate=false`). Audit history: VERIFIED (export e2e + injection guard).

## Commercial and AI

Only validated what exists with approved config: lab A/R invoicing/payment/PDF (VERIFIED); SaaS billing, payment collection/reconciliation, external AI providers, external integrations: NOT VALIDATED — correctly absent, never fabricated (see matrices §§11–13).
