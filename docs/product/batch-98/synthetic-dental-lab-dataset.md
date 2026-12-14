# Synthetic Dental-Lab Dataset (Batch98 — Test_E2E only, `PILOT98-*`)

Created 2026-11-05 via `pilot98_seed.mjs` (staff API chain on `:5299`, Test_E2E):

- Org `PILOT98 Lab PILOT98-<ts>` — `9688b12b-125e-4086-80c5-08df3b14ebff`
- Branches: `PILOT98 HQ` (`108ad246-…`), `PILOT98 North` (`b8329b5c-…`)
- Clinic `PILOT98 Clinic` (`81e7ee13-…`) + liaison contact + roster dentist
- Catalog item `PILOT98 Crown` (Crown/unit/USD 80) + case `C-2026-0001` (tooth 11, A2, qty 1) Submitted→Accepted, events persisted
- Supplier `PILOT98 Supplier` (`05405ddd-…`) + explicit `Approved` decision with evidence text

Lifecycle: created by script, namespaced `PILOT98-*`/synthetic refs (`P98-SYNTH-*`), confined to `DentalLabOs_Test_E2E`, left in place (no cleanup script — never delete data you cannot prove you own; Test_E2E resets only via approved `setup-e2e-db`/Respawn). No real patients, no real clinics, no prod contact. Related flows (invite-accept, portal, billing, receiving) covered by batch97 live specs, referenced not duplicated.
