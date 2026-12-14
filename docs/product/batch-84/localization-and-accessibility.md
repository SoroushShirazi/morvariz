# Batch84 — Localization & Accessibility (EN verified, FA structure)

- New keys ×4 locales: 6 portal/line (`shadeSystem`, `implantSystem`,
  `implantComponentRef`), 8 ops (`opsOperations`, `op*`, `opsObservation*`),
  6 equipment (`calibration*`), 3 inventory
  (`manufacturer*`, `expiryDate`). EN verified rendered (mocked + real).
- Chart/table RTL behavior unchanged (Batch83-verified primitives);
  `dir="ltr"` on tooth codes, hashes, dates.
- Touch targets ≥36px on all new controls; native inputs/selects/buttons
  only; no fake urgency or completion percentages anywhere new.
- Not claimed: FA/AR/DE linguistic review, screen-reader audit,
  physical-device checks (in risks).
