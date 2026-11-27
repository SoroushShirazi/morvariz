# Unified Requirements Registry — Morvariz Ecosystem

> Reconciles the three master directives (product development, execution scheduling,
> patient ecosystem) into ONE registry. Status vocabulary: EXISTS (verified in
> code/tests), PARTIAL (exists but incomplete), MISSING (verified absent), DEFERRED
> (needs credential/decision). No requirement is marked VERIFIED without evidence.

## Deduplication note
The three prompts overlap heavily. Duplicates were merged; the Source column keeps
provenance. Conflicts and resolutions live in CONFLICTS_AND_DECISIONS.md (root
execution folder) and ecosystem DECISIONS.md.

## Identity & access (unified)

| ID | Requirement | Source | Status | Evidence |
|---|---|---|---|---|
| REQ-ID-01 | Email+password login, lockout 5/10min, anti-enumeration | P11/Master | EXISTS | AuthService.cs, LoginRequestValidator, e2e auth.spec |
| REQ-ID-02 | HttpOnly refresh + rotation + reuse-revoke family | P11 | EXISTS | AuthCookies.cs, RefreshWithReuseDetectionAsync |
| REQ-ID-03 | Antiforgery on cookie-auth mutations + CSRF endpoint | P11 | EXISTS | Program.cs:75-77, AuthEndpoints |
| REQ-ID-04 | Memberless first-org token + AllowMemberless gate | P11 | EXISTS | JwtIssuer.IssueMemberlessToken, MembershipScopeMiddleware |
| REQ-ID-05 | OTP login (SMS) with attempt limits + masked audit | P11 | EXISTS | OtpService (AttemptCount/MaxAttempts), e2e OTP specs |
| REQ-ID-06 | Social login (Google/Apple/FB) | P11/Patient §3 | DEFERRED | No handlers, no packages — needs real credentials; never advertised |
| REQ-ID-07 | Patient self-registration + clinic connection (invite/code/QR/search) | Patient §3 | MISSING | No patient identity; invitation flow is org-member-only |
| REQ-ID-08 | Family/delegated access with consent + audit | Patient §19 | MISSING | No family model |
| REQ-ID-09 | Session revocation list + suspicious-login detection | P11 | PARTIAL | Revocation exists (Logout family revoke); detection absent |
| REQ-ID-10 | Permission matrix e2e (member/admin/scoped) | P11/Prog20 | PARTIAL | Policies exist; dedicated matrix spec scheduled (P1.AUTH.03) |

## Clinical & laboratory core

| ID | Requirement | Source | Status | Evidence |
|---|---|---|---|---|
| REQ-CL-01 | Full case lifecycle (intake→delivery→closure) + timeline + audit | P06/Innov 06 | EXISTS | CaseService, CaseEvents, e2e suites |
| REQ-CL-02 | Preflight validation PASS/WARN/BLOCKED with fix guidance | Patient F03/P05 | PARTIAL | Intake review + validation exist; coverage matrix pending (P3.CLIN.01) |
| REQ-CL-03 | Dentist portal (scoped shells, cases, tracking, collaboration) | P08 | EXISTS | Portal* pages + endpoints, G06 waves green |
| REQ-CL-04 | Patient portal (dashboard, records, timeline, documents) | Patient §4–6 | MISSING | No patient shell; portal pattern reusable (verified by Agent-B, pending report) |
| REQ-CL-05 | 3D dental map + treatment preview on REAL records | Patient F02/F11 | PARTIAL | ModelViewport/Studio render + sample geometry; no per-patient geometry binding |
| REQ-CL-06 | Outcome intelligence (remakes, adjustments with evidence) | Patient F?/Innov 04 | PARTIAL | QC NCR + rework exist; outcome-loop analytics missing |

## Scheduling, messaging, documents, finance

| ID | Requirement | Source | Status | Evidence |
|---|---|---|---|---|
| REQ-OP-01 | Scheduling engine + clinic policies + conflict prevention | Patient F06 | EXISTS | Scheduling pages + engine; patient self-booking absent |
| REQ-OP-02 | Secure messaging patient↔clinic with role scoping | Patient F07 | PARTIAL | Internal collaboration exists; patient-addressed threads absent |
| REQ-OP-03 | Document vault (upload/download/preview/version/audit) | Patient F04 | PARTIAL | Digital assets + portal files exist; patient-scoped sharing absent |
| REQ-OP-04 | Consent center (versioned docs, signing, history) | Patient F15 | MISSING | No consent model (verify: invitations ≠ consent) |
| REQ-OP-05 | Finance (invoices/payments/partial/credit/reconcile) | P09/Patient F13 | PARTIAL | Invoices/payments exist; dunning/reconcile/sandbox-only gateway |
| REQ-OP-06 | Notifications (templates, prefs, digest, escalation) | P14/Patient §14 | PARTIAL | In-app + outbox exist; email provider sandbox-only |

## AI platform (shared)

| ID | Requirement | Source | Status | Evidence |
|---|---|---|---|---|
| REQ-AI-01 | Provider registry + model routing + health + fallback | P01/P09 | PARTIAL | 2 providers + switch + fallback exist; routing/health/usage-tracking missing |
| REQ-AI-02 | Grounded copilot with honest engine reporting | shipped | EXISTS | CopilotService + UI pills; live fa/en verified 2026-11-15 |
| REQ-AI-03 | Conversational memory, scoped threads | P02/P04 | MISSING | Stateless Q&A only |
| REQ-AI-04 | Tool-using agents + approvals + audit | P02/Innov 10 | MISSING | No agent runtime; automation engine is deterministic (by design) |
| REQ-AI-05 | Patient AI assistant (scoped, educational, escalating) | Patient F08 | MISSING | Shares future provider infra; needs patient scoping |
| REQ-AI-06 | Evaluation suites (hallucination, leakage, injection) | P20/AI quality | MISSING | Provider guard tests exist (14); eval harness absent |

## Automation (shared engine)

| ID | Requirement | Source | Status | Evidence |
|---|---|---|---|---|
| REQ-WF-01 | Deterministic engine: triggers/conditions/actions + templates + simulation + governance | P03/Innov 11 | EXISTS | AutomationCatalogRegistry (7 triggers/2 actions/4 templates), builder + NEW blueprint view, e2e green 2026-11-15 |
| REQ-WF-02 | Delay/scheduled-follow-up + approval nodes | P03 | MISSING | Queued as P1.AUTO.02/03 |
| REQ-WF-03 | Patient-visible progress events from lab workflow | Patient F14 | MISSING | Needs visibility policy + event mapping (no fake progress) |
| REQ-WF-04 | Patient onboarding/reminder/consent workflows on the same engine | Patient §9 | MISSING | Engine reusable; triggers/actions must be added, not forked |

## Learning & usability

| ID | Requirement | Source | Status | Evidence |
|---|---|---|---|---|
| REQ-UX-01 | Contextual tips + section hints everywhere | done | EXISTS | 136 hint keys ×4, hint coverage ~96% |
| REQ-UX-02 | Learning Center, paths, tours, practice tenant | Patient §4/Learning | MISSING | Queued as P2.LEARN.* (foundation first) |
| REQ-UX-03 | Error recovery copy (what/why/next-step) | Learning §4.11 | PARTIAL | Inline validation exists; recovery-action pass queued |
| REQ-UX-04 | Glossary (dental+software, reviewed, ×4) | Learning §4.10 | MISSING | Queued P2.LEARN.06 |
| REQ-UX-05 | Five states per screen, RTL/keyboard/reduced-motion | Design system | EXISTS | Verified on covered surfaces; Wave-8 matrix pending |

## Platform & quality

| ID | Requirement | Source | Status | Evidence |
|---|---|---|---|---|
| REQ-PL-01 | Single-DB hygiene (Dev only; test DBs transient) | ops | EXISTS | Verified 2026-11-15; setup scripts recreate |
| REQ-PL-02 | PWA installable + mobile core journeys | P19/Patient §15 | PARTIAL | Manifest+SW exist; device-matrix e2e pending |
| REQ-PL-03 | Full e2e re-baseline on isolated stack | Prog20 | IN_PROGRESS | Running 2026-11-15 (120 specs) |
| REQ-PL-04 | Update/install hardening + rollback | P18 | PARTIAL | Update-Local works; rollback/health-gates queued |
| REQ-PL-05 | Performance baselines + budgets | Prog20 | MISSING | Queued P4.QA.04 |
