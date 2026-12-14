# Automation and AI Release Assurance

Classification: VERIFIED | NOT IMPLEMENTED (engine) | DECISION REQUIRED (provider/UI)

- Automation: no rule engine exists (no triggers/conditions/actions/runs tables; `automation.*` strings unenforced) — verified absent, NOT IMPLEMENTED, not required for launch. `AiAutomationAdvisor` advisory-only (`CanActivate=false`, empty catalogs, 6/6 AI tests green). Event idempotency (`EventId` UQ), execution history (audit), failure recovery (dead-letter + explicit retry) verified for the existing outbox/job primitives. No AI/automation path can mutate business records (advisor creates nothing; copilot is read-only + validated + audited).
- AI provider: NONE configured (no section, SDK, keys, sandbox, DPA, retention, residency). `IAiProvider` + `LocalDeterministicAiProvider` (`rule-template-v1`, no network/secrets) is the only implementation; all 5 copilot methods + advice are permission-aware, minimized, injection-inert, validated, audited (15 AI tests green in-batch as part of the 358).
- Degradation: safe by construction — local templates have no provider to be unavailable; any future external provider must honor `AiOptions` bounds (4000/20/10/15s) + non-AI fallback (underlying lists/screens already exist) + metadata-only audit.
- Release posture: do NOT advertise conversational AI, analytics-AI, or automated actions. Backend assistance may ship as unadvertised operator aid; any copilot UI needs a renderer-sanitization test first; any external model needs approved provider + DPA + retention + residency (DECISION REQUIRED).
