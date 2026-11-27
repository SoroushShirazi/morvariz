# AI Security and Privacy Review (Batch 47 Revalidation)

Classification: VERIFIED | POTENTIAL (1 render rule)

Re-executed adversarial checks against the actual implementation (`Application/AI/`, `Infrastructure/AI/`, `AiEndpoints.cs`):

- Permission-aware retrieval: VERIFIED — authN → trusted org scope → `ai.read/execute` + feature gates → minimized store reads → cross-org blind 404. Model never enforces authZ (enforced before invocation).
- Minimization: VERIFIED — counts/metadata only; `PatientRef` described-never-echoed; contacts/bytes/financials never selected; truncation at fields/answers/audit.
- Injection: VERIFIED — injected "ignore instructions / reveal tenants / <script>" note stays inert (test `Discussion_Summary_Treats_Injection_As_Data_And_Preserves_Versions`, validator-clean); retrieved content treated as data; no system-prompt concatenation with untrusted text in local path; no tools/SQL/URLs/code execution in AI path.
- Tenant separation: VERIFIED — per-request scopes, no shared memory/cache, cross-tenant test 404, provider stateless.
- Output validation: VERIFIED — strict use-case allowlist, lengths, ID pattern, script/JS-URI rejection; suggestions never execute (advisor `CanActivate=false`; consequential actions must pass normal services).
- POTENTIAL (P3): AI markdown has no renderer yet (no UI surface); when built, MUST render as sanitized text (no raw HTML), keep sources/limitations/warning alongside, preserve RTL/i18n. Current validator is necessary but not sufficient for a future HTML renderer — require a renderer security test before shipping any copilot UI.
- Audit/retention: VERIFIED — metadata-only audit (no prompts/responses/PII); full prompts never logged; no provider retention (no external provider). Requests: permission-aware retrieval verifications in `AiCopilotTests` (6/6 green after Batch 49 changes).
