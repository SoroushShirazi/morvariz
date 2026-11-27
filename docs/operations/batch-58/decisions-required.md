# Decisions Required (Batch 58 Carry-Forward + New)

- Independent witness sign-off on the BD58 drill record (or a re-witnessed run) — required for P1-01 closure.
- Standalone-Kestrel authed-call 401 follow-up: hosted-debug session with JwtBearer event logging (est. 30 min); decide whether in-process + ApiFactory coverage suffices for smoke purposes.
- Scratch artifact cleanup approval (2 scratch DBs, 1 .bak, filestore trees) — retained pending explicit approval; do not delete silently.
- Scheduler/retention/RPO/RTO/ownership for real backups (unchanged from prior batches).
- Test-DB orphan tables (M44–M59 leftovers: `automation.*`, `notify.*`, manufacturing/QC/annotation/subscription tables): re-create Test DB from scratch at next infrastructure window vs leave (recommendation: recreate — needs DBA approval as it drops a shared test DB).
- All prior gates stand (commercial, provider, data-handling, SSO, compliance, retention).
