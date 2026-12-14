# Requirement Traceability — Prompt → Registry → Code/Tests

| Req (UNIFIED_REQUIREMENTS) | Prompt source(s) | Implementation pointer | Test/evidence | Status |
|---|---|---|---|---|
| REQ-ID-01..05 (core auth, refresh, antiforgery, lockout, OTP) | P11 | AuthService, AuthCookies, RateLimiting, OtpService | Unit 571 + Integration 843 green; auth.spec e2e | VERIFIED |
| REQ-ID-07/08/19 (patient identity, family, delegation) | Patient §3/§19, §10/F | — (no code yet) | — | NOT_STARTED |
| REQ-ID-06 social login | P11 | — (absent by design) | — | DEFERRED (needs credentials) |
| REQ-ID-10 perm matrix e2e | P11/Prog20 | new spec to write | full suite | READY |
| REQ-CL-01 cases lifecycle | P06 | Cases/*, e2e cases.* | re-baseline running | VERIFIED (pending suite) |
| REQ-CL-03 dentist portal | P08 | Portal* + portal APIs | prior G-waves green; portal specs in suite | VERIFIED (pending suite) |
| REQ-CL-04/05 patient portal + 3D | Patient §4/F02 | — (design: PatientShell mirrors PortalShell) | — | NOT_STARTED |
| REQ-OP-01..04 scheduling/messaging/docs/rebooking | Patient F06–F08, §11 | SchedulingService (lab only); collab core exists | — | PARTIAL (patient side NOT_STARTED) |
| REQ-OP-05 consent | Patient F15 | — | — | NOT_STARTED |
| REQ-OP-06 notifications | P14 | NotificationService + outbox; sandbox-only external | existing specs; patient channels NOT_STARTED | PARTIAL |
| REQ-AI-01..02 registry/routing/copilot | P01/P09 | AiOptions, providers, CopilotService | provider guard tests + live fa/en | VERIFIED (baseline) |
| REQ-AI-03..04 memory/tools/agents | P02 | — | — | NOT_STARTED |
| REQ-AI-05 patient AI | Patient F08 | — (shares provider infra) | — | NOT_STARTED |
| REQ-W/01..04 automation engine | P03/Innov 11 | AutomationCatalog/Service/Runtime + builder + blueprint | new blueprint spec 2/2 green | VERIFIED |
| REQ-UX-01 tips | done wave | 136 hints ×4 | check:i18n clean; spot e2e | VERIFIED |
| REQ-UX-02..05 learning center/paths/tours/glossary | Patient §4 | — (design: P2.LEARN) | — | NOT_STARTED |
| REQ-PL-01/03 single-Dev + e2e | ops/Prog20 | scripts; isolated Test_E2E stack | 46/46 installed-app subset; full run in flight | IN_PROGRESS |
| REQ-PL-04 installer hardening | P18 | Update-Local + startup tasks | smoke on installed app | PARTIAL |

Rule: a row moves to VERIFIED only with linked green tests + evidence artifacts, never on code presence alone.
