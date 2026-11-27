# Risk Register (Program-Level)

- Unfinished-batch drift: mitigated by dependency map + per-batch acceptance criteria + "do not mark complete to keep schedule moving" rule.
- Overlapping edits: single-threaded execution assumed; Batch 60 discovery may parallel 59 execution ONLY for read-only inventory (no shared files).
- Environment confusion (Dev/Test/staging/scratch): mitigated by explicit connection verification before every DB-touching step + mandatory params (Batch 58 pattern).
- Scope creep into features: mitigated by per-batch selection bar (verified problem + existing surface + no new decisions + testable criteria) + forbidden-speculative-work rule.
- Evidence decay: full-suite + arch + build re-run per batch; E2E re-run only when UI changes (else history cited as history).
- Secret/config leakage: env-only secrets, redacted transcripts, no committed placeholders beyond empty defaults.
- False-completion: per-batch final reports must list failed/skipped tests + limitations + remaining risks explicitly.
