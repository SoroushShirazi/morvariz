# Security Architecture (derives from ADR-0004/0005/0014/0017 + INV-001/003/004/022/023)

Trust: every external input (API, file, webhook, AI, import) is hostile. Identity: ASP.NET Core Identity
behind ports (ADR-0005); one active membership/session; permission + scope claims; short-lived tokens.
Authorization: default-deny; endpoint declares M01 catalog strings; resource handlers check
tenant + branch/dept scope + ownership + visibility flags (internal vs customer); dentist portal = forced
clinic filter at query layer (blindness tested). Tenant: filters + IDOR matrix; bypass allowlist minimal
(audit/platform reads), reviewed + tested. Secrets: vault-or-env per ADR-0014; rotation + revocation for
API/webhook keys; redaction in logs/audit/AI payloads. Files: random keys, sniffed MIME, scan gate,
short grants (file-storage-architecture). Ops: platform blindness default (INV-023); `audit.read` scoped;
exports licensed + audited. Threats tracked to M23 (threat model doc) with abuse cases from M01 examples
(forged transitions, escalation, traversal, replay, injection) as regression tests. No compliance claims
(GDPR/ISO/HIPAA) without formal assessment.
