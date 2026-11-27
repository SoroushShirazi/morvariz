# Remaining Issues (MP03)

P0/P1: none open (all Wave B behavior implemented + tested + evidenced).
P2 (Post-V1 with design pointers in-repo): parameterized/mutating commands (needs per-command forms + confirmation + audit — command-risk-classification.md makes Level ≥1 inexpressible by construction until then); server-side unified search endpoint (justified only if provider count or ranking complexity outgrows client fan-out); full in-palette related-records panel (minimal exact-case chart+Studio links shipped; full graph panel rejected in favor of one-hop detail pages); advanced filters beyond scope (per-field filters live on module pages); natural-language/AI layer (explicitly out — deterministic rules only); search-history persistence (deliberately session-only; no query logging without a documented reason).
P3: command keyboard shortcut hints inside the palette footer (Ctrl+K hint already exists on the trigger).
External: unchanged (staging/TLS/backups/monitoring/Swagger/legal from Batch109; no cloudflared for tunnel verification — unrelated to this feature).
