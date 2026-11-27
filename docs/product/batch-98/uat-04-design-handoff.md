# UAT-04 Design Handoff (actor: reviewer/tech, `design.review`/`production.assign`)

Steps: verify source version → run handoff preflight → confirm files + review context → explicit confirm → production association → history check; duplicate submit prevented (idempotent).
Expected: exact version retained; no duplicate handoff rows.
Actual: TRACED (ProductGenealogyTests, handoff specs) + HUMAN (confirm click). Live preflight exercised in workbench mocked specs.
