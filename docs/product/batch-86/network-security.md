# Batch86 — Network Security (no outbound, no ingress)

Threat posture (verified by code inspection + tests):

- No outbound HTTP anywhere in `src/` (no `HttpClient`): SSRF is
  structurally impossible — external URLs are stored as reference
  text and never fetched. No URL allowlist is needed because no
  fetching exists.
- No webhook/callback endpoints: `webhooks.manage` stays a dead
  string deliberately. No forged callbacks, replays, or signature
  validation problems can occur on routes that don't exist.
- Secrets: `CredentialRef` accepts only reference names
  (`[A-Za-z0-9_.\-]`); secret-looking config keys are rejected at
  every write; no secret manager exists in-repo, so values live in
  the deployment environment (documented, not invented). Errors and
  audit details carry ids only — tested to never echo config values.
- Tenant isolation: every store query org-scoped; cross-org ids are
  blind 404s (tested for connectors, packages, jobs, submit, export).
- Config size caps (2000 chars), key whitelist, value length caps;
  manifest JSON capped at 8000 chars; package listing requires an
  explicit case reference (no org-wide dump endpoint).
- Path traversal: unchanged file-store jail (Batch47 scope, reused).
  Request size limits: existing 200MiB store cap + API model binding.
