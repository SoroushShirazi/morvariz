# Background Processing Scale Review

Classification: MEASURED NO ISSUE (lab) | POTENTIAL (fairness — ungated, unbuilt)

- JobQueue/Runner/OutboxRelay at fixture scale: enqueue dedupe, optimistic claim, exactly-1 handler resolution, exp backoff, dead-letter — all suite-green (Job/Outbox tests + relay-drain tests inside the 361). Depths accounting per org verified (`PERORG-DEPTHS` 65ms for 5 orgs).
- Starvation analysis (code review + lab observation): single FIFO poll (`OrderBy CreatedAt`, batch 50) with no per-tenant scheduler — a burst from one org is processed in arrival order; no priority inversion exists to exploit, but equally no fairness guarantee. At measured volumes (tens of rows) this is MEASURED NO ISSUE. A noisy tenant at real volume could delay others' queued work (POTENTIAL, P2-carried) — bounded per-tenant concurrency / fair scheduling requires measured evidence + Product approval (Batch 48 gate stands; nothing built).
- Bursts/retries/storms/restarts/contention: retry storms bounded (`MaxAttempts=10`, `MaxDelay=15m`, dead-letter terminal); worker restarts safe (claim protocol + idempotent-handler contract); DB contention from workers unmeasured at volume (staging-gated).
- Preserved: RowVersion claims, EventId/IdempotencyKey dedupe, no second queue, no Redis/broker (explicitly rejected without verified need + approval).
