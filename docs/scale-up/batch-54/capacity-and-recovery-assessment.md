# Capacity and Recovery Assessment

Classification: VERIFIED (scripts) | UNSUPPORTED (executed proof) | ASSUMPTION (growth shape)

Growth impact analysis (no volume exists to measure; shape assumed linear from fixture accounting):

- Backup duration: grows with DB + file-set size; `WITH CHECKSUM,COMPRESSION` + `VERIFYONLY` cost scales with bytes (unmeasured at volume — first witnessed drill must time it).
- Restore duration: `RESTORE ... WITH RECOVERY` + `CHECKDB` + migration compare (same — time the drill).
- DB growth drivers: cases/lines/events/notes, measurements, audit (append-only, unbounded — retention policy still DECISION REQUIRED), outbox/job history (dead-letters accumulate until triaged — operator rota required).
- Asset restoration + DB↔file consistency: covered by script design (both sets in one backup operation); consistency proof awaits the drill.
- Outbox/job history: dead-letter triage prevents unbounded growth (procedure exists, owner unassigned).

No RPO/RTO/retention/capacity guarantees invented. Measurements required to decide: timed drill at 1×/10× synthetic volume, dead-letter growth rate, audit growth rate, storage growth rate. Drill remains P1-01 (blocks production data).
