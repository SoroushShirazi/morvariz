# Batch82 — Rework Traceability (the full loop)

```
v1 asset ──h1 (→ task T1)──► T1 work ──QC Fail I1──► rework R1 (SourceInspectionId=I1)
                                                        │
v2 asset (supersedes v1) ──h2 (→ R1, supersedes h1)──► R1 work ──QC Pass I2
```

Answerable from persisted rows only:

| Question | Source |
|---|---|
| Original input? | h1: case + asset v1 |
| Which version was used? | h1.AssetVersion (immutable) |
| What failed? | I1 (Fail + Reason, TaskId=T1) |
| Rework task? | R1.SourceInspectionId = I1 (idempotent lookup) |
| Revised asset? | v2.SupersedesAssetId = v1 |
| Revised handoff? | h2.SupersedesHandoffId = h1, AssetVersion=2 |
| Reinspection? | I2 on R1 or case; task handoffs show h2 |
| Current status? | h1 Superseded, h2 Active, R1 status, I2 Pass |

Verified by `HandoffEndpointsTests.Supersede_And_Cancel_Preserve_History`
(7/7 suite green). Frontend navigation: handoff → `#task-` anchor →
existing task/QC UI; CaseDetail history shows the handoff events inline.
