# Release-Blocker Register

Severity: P0 absolute | P1 major | P2 important | P3 improvement. Every entry has evidence + reproduction + impact + proposed resolution + owner + release impact. Open product ideas are not blockers.

## P0 — none confirmed

No critical vuln, cross-tenant access, auth bypass, severe corruption, unrecoverable loss, or high-impact mis-authorization found (full suite 358 + adversarial tests green).

## P1 — major (must resolve before any production data)

| ID | Finding | Evidence / repro | Impact | Resolution / owner |
|---|---|---|---|---|
| P1-01 | No witnessed backup/restore drill (phase 509 `unverified`) | Scripts reviewed, never executed against scratch infra in-batch | Unrecoverable loss if first failure precedes first proven restore | Run `Backup-Database.ps1` + `Restore-Verify.ps1` on scratch SQL + file copy; record artifact hash + CHECKDB + migration compare. Owner: platform (assign). Blocks production data, not pilot-with-rebuildable-data. |

## P2 — important (limit scope or accept in writing before launch)

| ID | Finding | Evidence | Impact | Resolution / owner |
|---|---|---|---|---|
| P2-01 | No antimalware scan for uploads | Batch 49 §8; allowlist+sniff only | Malicious content hosted (not executed server-side) | Vendor + verdict-binding + quarantine; Product+infra. Ship pilot with upload-trust policy. |
| P2-02 | No monitoring/alerting/on-call | Batch 49 §5; console-only OTel | Silent degradation | Scrape diagnostics counters + log review cadence; assign ops owner. |
| P2-03 | SaaS billing absent (manual A/R only) | §13; strings unenforced | Cannot sell self-serve subscriptions | Manual commercial process; Finance/Legal. Launch scope excludes SaaS. |
| P2-04 | Upgrade-path on existing data unproven | §8 (fresh-path proven only) | Migration risk on first upgrade with real data | First upgrade runs full backup + staged `--migrate` + smoke; platform owner. |
| P2-05 | No per-org quotas/fairness | Batch 48 §9 | Noisy-neighbor degradation at scale | Pilot scale accepted; resource policy before scale-out. |

## P3 — improvements (documented, non-blocking)

P3-01 portal write-under-read (gated decision); P3-02 CSP/HSTS deferred; P3-03 theme-count copy correction (3+3, docs fix only); P3-04 frontend chunk-size warning (code-split later); P3-05 receipts lack client OpKey (acceptable guard exists); P3-06 `UserManager` ct non-forwarding (no hang evidence); P3-07 no `ShutdownTimeout` (host defaults apply).
