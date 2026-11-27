# AI & Automation Review — failure paths, not just happy paths

## Verified 2026-11-15

- Provider switch deterministic default; Ollama loopback-only (no key); OpenAI-compatible (env key only). 14 guard tests green.
- Grounded composition with template fallback; engine honestly reported (UI pill switches; API `engine` field).
- Live EN+FA answers verified against local qwen2.5:7b; fallback verified on LLM absence.
- Automation: deterministic engine, allow-listed catalog, no generative AI (honest UI copy); blueprint visualizes the same graph (e2e green).

## Failure-matrix to execute (queued)

- Provider down/timeout/invalid output → template fallback + honest badge (automated where feasible; manual daemon-stop test recorded).
- Malformed model response → validation error, no crash.
- Automation: failing action → execution marked failed, no partial state leaks; retry semantics per action; approval gates enforced.
- AI isolation: cross-org prompt → denied/empty; unanswerable question → honest "no records" (observed live) + escalation path.
