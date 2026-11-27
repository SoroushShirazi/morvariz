# Asset Storage Scale Review

Classification: MEASURED (correctness) | ASSUMPTION (throughput) | DECISION REQUIRED (durability proof)

- Measured (lab): 5-org fixture uploads + storage accounting exact (file counts 2→3 per org after extra upload; `UsedBytes > 0` per org; 284B×5 in 43ms). Identity/version/approval/annotation/QC references preserved (exact `AssetId+Version` binding, successor chain, no auto-attach — suites green).
- Architecture (unchanged, appropriate): local disk `filestore/`, tenant-prefixed keys, streaming 80KB loop with 200MB cap, SHA256 while writing, sniff-before-atomic-move, traversal-proof resolve, soft-delete (bytes first). No measured limitation at lab scale.
- Unmeasured: multi-MB/200MB upload throughput, concurrent large-upload I/O, sustained growth, orphan-file rate at volume, file-access latency distribution. Orphan risk structurally low (temp deleted on reject; identical-SHA orphans deleted; soft-delete keeps metadata).
- Object-storage migration: NOT justified (no measured limitation; current architecture matches the deployment scripts). Production durability without storage + recovery evidence is NOT claimed (P1-01 drill covers DB; file-set inclusion is an operator step — unchanged).
