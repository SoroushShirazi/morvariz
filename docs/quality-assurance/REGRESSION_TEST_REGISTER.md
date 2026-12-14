# Regression Test Register

| Trigger | Suite to re-run | Gate | Status |
|---|---|---|---|
| Any auth change | UnitTests + auth.spec + confirm-journey + login-validation | green | READY |
| Any automation change | blueprint spec + dashboard/workflow specs touching automations | green | READY |
| Any landing/entry change | landing + landing-theme + shell + locale | green | READY |
| Any i18n change | check:i18n + affected locale journeys | 0 problems + green | READY |
| Any API contract change | IntegrationTests + affected e2e files | green | READY |
| Full-suite landing | all 120 specs, desktop+mobile | triaged, zero unexplained red | IN_PROGRESS |

Rule: fix → targeted re-run → record here → only then claim VERIFIED.
