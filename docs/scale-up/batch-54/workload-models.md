# Workload Models (All Synthetic — Labeled Assumptions, Not Market Facts)

Profiles are laboratory instruments for reasoning about scale, not customer facts. No profile corresponds to a real laboratory.

## S — Small laboratory (ASSUMPTION)

1–3 concurrent users, 1 role each; ~10 cases/week, 1–2 lines each; occasional uploads (≤10MB STL/OBJ, declared types only); reads dominate (~95/5). Test duration: minutes. Constraint: single SQL Express-class host (lab analogy only).

## M — Medium laboratory (ASSUMPTION)

4–10 users across intake/design/QC roles; ~50 concurrent open cases; regular uploads (tens of MB); concurrent QC + manufacturing status updates; daily analytics reads. Read/write ~90/10. Duration: sustained hours.

## L — Large laboratory (ASSUMPTION)

20+ users, multiple teams; hundreds of open cases; higher asset volume (hundreds of MB/week within the 200MB-per-file cap); frequent analytics + exports; dozens of concurrent background jobs. Read/write ~85/15. Duration: sustained days.

## Multi-organization (ASSUMPTION — the Batch 54 fixture implements a micro-scale instance)

5 orgs × 2 cases × 2 tasks × 2 inspections × 2–3 small STLs, parallel sessions. Independent usage patterns; concurrent uploads; independent queue depths; concurrent analytics reads; per-org storage accounting. Measured instance: fixture seed + 4 measurement tests green in ~4–13s total on lab hardware (SQL Server local, Test DB).

File-size distribution: bounded by `MaxBytes=200MB` + sniff + streaming cap; measured with 134–284B STLs (parser-correctness scale, NOT throughput scale — multi-MB throughput unmeasured, see §8). DB workload per profile: indexed OrgId-led reads + UQ-guarded writes. Background: poll 5s/batch 50; no SLA asserted.
