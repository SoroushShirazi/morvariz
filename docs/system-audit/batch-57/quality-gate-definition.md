# Quality Gates (Mandatory vs Informational)

Classification: VERIFIED (all gates evaluated in-batch unless noted)

MANDATORY (release-blocking on failure): backend build 0 errors (PASS); `tsc --noEmit` clean (PASS); unit 77/77 (PASS); integration 366/366 (PASS); arch 8/8 (PASS); i18n compile parity (PASS by construction + tsc); security selection 9/9 (PASS); tenant-isolation selection incl. concurrent probes (PASS); migration validation (compat-150 + fresh-path via every run — PASS); no committed secrets (PASS — scan clean Batch 49, no new secrets since).
INFORMATIONAL (do not gate release): E2E full re-run (history green; not re-run — no UI deltas, runner unavailable here); formal perf benchmarks (lab timings only); WCAG audit (none performed); 2-instance live test (staging-gated); backup drill (P1-01 — tracked as release blocker, not a CI gate). A green build is necessary but not sufficient (Batch 50 verdict stands: P1-01 drill gates production data). No invented coverage percentages.
