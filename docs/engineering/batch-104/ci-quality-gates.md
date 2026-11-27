# CI Quality Gates (Batch104 — local gates, no CI service claimed)

`verify-gates.ps1`: restore → build → tsc → unit → arch → (opt-in) integration; non-zero exit on first failure. `run-e2e.ps1`: readiness-gates only, never spawns servers. `start-e2e-stack.ps1`: spawns PID-verified isolated stacks. `setup-*-db.ps1`: ensure-database + migrate only. Separation: fast local gate (no DB) / integration gate (Test) / browser gate (isolated E2E) / extended (repeats, perf). No external CI; no invented pipeline runs; failures propagate (exit codes verified this batch: flake run exited 1).
