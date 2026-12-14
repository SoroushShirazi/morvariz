# UAT-11 Organization & Branch Access (actors: owner / scoped members)

Steps: org-wide access → branch-limited access → unauthorized branch attempt → cross-org attempt → file access → search → reports.
Expected: branch = routing scope (never isolation bypass); cross-org blind-404; files/search/reports org-pinned.
Actual: EXECUTED (batch97 E2E-10 live 403/404 + backend isolation suites).
