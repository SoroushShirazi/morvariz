# Limited Release Acceptance (Go/No-Go Matrix)

No invented thresholds, SLAs, or legal requirements. Each row: criterion → evidence → residual.

| Area | Criterion | Evidence | Residual / decision |
|---|---|---|---|
| Product | Core Case-to-Delivery green; provisioning repeatable; limitations documented | 361/361 + runbooks | GO WITH LIMITATIONS |
| Security | Isolation/authZ/files/workers/AI verified incl. suspension guards | 46-test selection green | GO |
| Operations | Monitoring primitives + runbooks present; drill unwitnessed | Scripts reviewed, not executed | BLOCKED for production data (P1-01); pilot-with-rebuildable-data GO |
| Commercial | Agreement + manual A/R operable; no auto-billing | Runbooks; provider REQUIRED | GO as manual process; paid automation BLOCKED (no provider/terms) |
| Customer experience | Guides (EN) match UI; scope honest; locales preserved | Copy audit; fa/ar/de translation pending | GO WITH LIMITATIONS (translation DECISION REQUIRED) |

Overall: **READY WITH DOCUMENTED LIMITATIONS** for onboarding with rebuildable/demo data under operator supervision; **production customer data BLOCKED** on P1-01 drill + data-handling authorization; **paid collection BLOCKED** on provider + terms + Finance approval. Strictest blocker governs: no path in this batch authorizes real customer activation.
