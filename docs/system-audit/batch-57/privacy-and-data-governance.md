# Privacy & Data Governance

Classification: VERIFIED (minimization + boundaries) | DECISION REQUIRED (all legal/policy)

Data map: `PatientRef` opaque (withheld from AI, never parsed clinically); contact PII (clinic/dentist/supplier/invitation/app-user emails, phones, addresses) gated by crm/procurement/users perms + tenant filters; auth secrets hashed server-side only; asset bytes gated by download+link+scope; financials gated by finance perms; audit append-only. Minimization enforced structurally (portal redacted DTOs, dentist-by-email resolution, truncation, redaction, no full prompts/logs). Access/export/deletion: reads tenant-scoped, exports bounded + injection-guarded, deletion = soft-delete/link-remove (no purge path). Backup: files + DB covered by scripts, drill unwitnessed. External processing: none (no providers, no egress). No legal conclusions, retention periods, controller roles, or compliance claims (all require qualified Legal/Privacy review — unchanged).
