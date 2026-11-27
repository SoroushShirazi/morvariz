# Compliance Readiness Gap Analysis

Classification: INFORMATIONAL (no regime assumed; no certification claimed)

No framework is asserted applicable — regimes below are candidates ONLY where product data/geography/contracts later justify them. Technical controls ≠ legal satisfaction.

| Requirement area | Existing evidence | Technical gap | Organizational gap | External review needed |
|---|---|---|---|---|
| Access control | perm gates + blind 404 + tests | portal write-under-read decision (§4) | role-review cadence | Access-control attestation |
| Audit & accountability | append-only audit + export + correlation | retention windows | log/audit retention owner | Retention counsel |
| Data minimization | redaction, truncation, field-redacted DTOs | AV-gated malware verdict | minimization policy | Privacy counsel |
| Encryption (transit/at-rest) | `Encrypt=True` (local); no TDE/column-proof | at-rest/backup encryption proof | key management | Infra + legal |
| Vulnerability management | NuGetAudit gate, 0 vulns today | CI secret-scan workflow | patch SLA owner | — |
| Incident response | primitives + playbooks (§17) | backup restore drill (509) | SOC/on-call, breach clock | Breach-notification counsel |
| Change control | reviewed migrations, compat gate | CI migration gate | release approver | — |
| AI governance | permission-aware + validated + audited local-only | renderer sanitization test (when UI built) | provider DPA, retention | AI/data-protection counsel |

Do not claim ISO/SOC 2/HIPAA/GDPR compliance from this review. Engineering findings above are inputs to — never substitutes for — qualified legal/compliance assessment.
