# Remaining Risk Register (Batch97)

- P0: none. P1: none. P2: SaaS legacy grandfathering (labeled; removal needs backfill); no staging/prod (blocks pilot, external); backup/restore unproven on real data; no secret vault/rotation.
- P3: i18n literals (Studio/Finance/Governance); `ProductionService` breadth; file-sink redaction caller-dependent; 15 GB Test DB (full drills impractical).
- External/license/hardware: CI service, vuln scanner, billing provider, GPU farm for Studio perf, staging/prod infrastructure, TLS/DNS, on-call staffing — all not provisioned.
- Human decisions: commercial terms, RPO/RTO/SLA, retention, support ownership, incident-notification duties, pilot approval with counsel.
