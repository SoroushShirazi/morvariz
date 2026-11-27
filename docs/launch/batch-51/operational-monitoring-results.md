# Operational Monitoring Results

Classification: INTERNAL SIMULATION (all measurements) | DECISION REQUIRED (pilot thresholds/ownership)

No pilot host exists; no production-like traffic observed. All signals below are from isolated Test runs — baselines for the pilot dashboard, not operational results.

## Baseline signals (Test DB runs, Batch 50–51)

- API: suite-driven availability (no outages across 358 tests); error rate 0 on happy paths; 401/403/404 negative paths behave per contract (enumeration, IDOR, cross-org suites).
- Background: poll 5s/batch 50; optimistic claim races resolve via RowVersion; dead-letters visible with metrics (`outbox/jobs deadlettered` counters); relay drain proven in audit tests.
- Outbox: same-UoW enqueue, `EventId` dedupe, unknown-type dead-letter, truncation 2000/500; dispatch latency unmeasured under load (no fixture).
- Assets: streaming 80KB loop, 200MB cap enforced, sniff-before-commit, version chain; processing duration/failure/recovery measured only at unit scale.
- Business: case/task/approval/QC/rework/delivery transitions all suite-green; queue depths + failure classification available via `Ops` screen.

## Pilot requirements (no invented SLAs)

No latency/error/throughput targets set — thresholds need operator agreement once real traffic shape is known. Required before pilot traffic: assign monitoring owner, stand up log review cadence, expose diagnostics counters to the operator's scraper, define dead-letter triage rota. Do not invent SLA targets from test timings.
