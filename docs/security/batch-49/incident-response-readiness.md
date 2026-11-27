# Incident Response Readiness

Classification: VERIFIED (detect/investigate/contain primitives) | DECISION REQUIRED (ownership/timelines)

Playbooks use only existing primitives (no SOC assumed; no notification deadlines invented; regulatory breach conclusions excluded).

- Compromised account: detect (audit `auth.*` + lockout rows) → investigate (`audit/export` filtered by actor/time) → revoke (suspend/remove → `TokenVersion++`, password reset revokes all, refresh-reuse revokes family) → verify (re-login fails 401; `FindActiveAsync` null) → close (audit `membership.*`).
- Unauthorized org access attempt: detect (404-rate + `forbidden` audit rows; blind-404 gives attacker nothing) → investigate (correlation IDs across services) → contain (membership removal, role strip) → verify (cross-org reads 404 in tests).
- Credential leakage (signing key/pepper): rotate via environment (never source), restart, revoke all refresh (`ResetPasswordAsync` path), re-issue; owner: platform (DECISION REQUIRED for rotation runbook owner).
- Malicious upload: sniff rejects at write (temp deleted); stored assets versioned + soft-deleted; containment = delete bytes + soft-delete row + remove links; no AV verdict exists (see scanner decision).
- Provider compromise: N/A today (no providers); future: per-credential disable + rotation per §12 runbook.
- AI leakage: local-only (no external retention); containment = permission review + audit trail; future renderer must sanitize.
- DB/asset exposure: connection strings never logged; file keys tenant-prefixed; exposure response = key rotation + scope review + audit export (backup restore unverified — phase 509).
- Audit integrity: append-only + EventId UQ + same-UoW; tamper response = export + compare + platform investigation (no purge path exists to abuse).

Unresolved owners/timelines → `decisions-required.md` (no on-call team, no SOC, no breach-clock claims).
