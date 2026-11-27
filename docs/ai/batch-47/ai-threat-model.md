# AI Threat Model

Classification: VERIFIED | IMPLEMENTED | PROPOSED

## Untrusted sources (assumed hostile)

Case descriptions/notes, uploaded-doc metadata, filenames, annotation/revision bodies, clinic comments, email content, external provider responses (none yet), retrieved ops messages, prior AI summaries. All treated as DATA, never instructions.

## Defenses (IMPLEMENTED unless noted)

1. Prompt injection / instruction override: no system-prompt concatenation with untrusted text in the local path (templates interpolate only counts/labels); bodies truncated + `ToPlainText` (strip `<>`, collapse whitespace). Test: `Discussion_Summary_Treats_Injection_As_Data` (injected "ignore instructions / reveal tenants / <script>" stays inert, no leak, validator-clean).
2. Cross-tenant extraction: enforced pre-retrieval (org anchor + blind 404 + no `IgnoreQueryFilters` in AI code + per-request scopes; no shared memory/cache). Test: cross-org → `not-found`.
3. Secret disclosure: audit/log redaction (`password/token/secret/key=` → `[redacted]`); failure messages truncated; connection strings/SQL/stacks never selected.
4. Unauthorized tool execution / arbitrary SQL / URL fetching: no tools, no SQL, no `HttpClient`, no code execution in AI path. `IAiProvider` is text-in/text-out only.
5. Malicious file content: asset bytes never opened; only `FileName/Version` metadata.
6. Malicious structured output: `AiOutputValidator` rejects unknown use cases, oversize payloads, bad IDs, `<script|iframe|object|embed|form|style>`, `javascript:` URIs, excess sources/limitations.
7. Privilege escalation via suggestions: suggestions never auto-execute; human approval invokes the normal service + authZ + validation + concurrency path (see `human-review-and-approval.md`).
8. PROPOSED (no external provider yet): isolate provider responses as untrusted; re-validate; enforce `ProviderTimeoutSeconds=15`; no credential passthrough; no URL allowlist bypass.

## Residual risk

Local templates still interpolate truncated operator text; UI must render AI markdown as text (no raw HTML) and keep source labels inert. Frontend integration must follow `ai-audit-and-observability.md` rendering rules when built.
