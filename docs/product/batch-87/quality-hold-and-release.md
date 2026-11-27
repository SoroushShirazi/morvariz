# Batch87 — Quality Hold & Release Management (implemented, minimal)

`QualityHold`: explicit scope (Case | Task | Asset | Shipment, one
record each, same-org validated), reason, Active → Released (release
note required, `quality.override`). Duplicate active holds on one
scope conflict; history is preserved, never deleted. No org-wide,
case-category, or inventory-wide holds exist — the scope enum makes
broader holds unrepresentable.

Enforcement is exactly one authorized gate: export-package creation
refuses held cases (tested), so held product cannot leave through
the integration channel while held. All other force stays human:
holds are visible in genealogy and the holds list, and release is an
explicit audited decision. Silent bypass is impossible (no path
skips the check); silent auto-release does not exist.
