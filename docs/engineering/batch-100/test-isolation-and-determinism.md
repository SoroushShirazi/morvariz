# Test Isolation & Determinism (Batch100)

Respawn per-test reset (20 schemas), sequential collection, TestScope tenant pinning, run-tagged synthetics, 429-aware login helpers, waitForResponse/content-based waits (no arbitrary sleeps). B97-FLAKE-01: single transient in 4 full runs, 5/5 targeted green + full-suite green this batch — recorded watch item, no assertion weakened, no test edited. Deterministic clocks used where time matters (IClock). No cleanup scripts against unknown rows.
