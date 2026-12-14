# Release Readiness Matrix + Incremental Release Strategy

Release gates per increment (READY only when ALL hold): primary workflow works end-to-end; backend + persistence verified; authZ correct; tenant isolation tested; errors handled; regression green; frontend build green; API tests green; localization complete; responsive acceptable; no P0/P1 open; docs available; config documented; rollback/recovery understood. Statuses: DEVELOPMENT → INTERNAL TESTING → READY FOR STAGING → STAGING VERIFIED → READY FOR RELEASE REVIEW → RELEASE APPROVED → RELEASED (human authorization required past review; ROLLED BACK / BLOCKED as needed).

## Increment R1 — Foundation & Authentication
Included: build/publish/health, register/login/OTP/refresh/logout, lockout/CSRF/rate-limit, session restore + gate routing, audit of auth events. Excluded: everything else. Deps: SQL Server 2019+, .NET 10 runtime. Migrations: M03–M05 equivalents (identity/org baseline). Config: Jwt signing key (env, ≥32 chars), OTP pepper, connection string. Security: as audited. Perms: anonymous auth endpoints + authenticated self. Tenant: pre-org identity, membership-bound post-login. Tests: M04/M35/M36 + Assurance auth subset. Acceptance: register→confirm→login→refresh→logout cycle + lockout + enumeration probes. Limitations: dev-inbox only outside approved email provider. Rollback: binary revert (+ DB untouched by this increment). Approval: staging smoke required.

## Increment R2 — Organization & Membership
Included: org create/transfer/branches, members/invitations/roles/skills/home layouts, audit + CSV export. Excluded: clinics, cases, SaaS. Migrations: identity/org/audit tables. Perms: users.*/roles.manage/branches.manage/audit.read|export. Tenant: OrgId filters + blind 404 (already tested incl. cross-tenant). Tests: M04 + Ent + Stabilization suspension suite. Acceptance: invite→accept→role→suspend/reactivate→revoke with TokenVersion invalidation. Limitations: no closure/deletion path. Rollback: binary revert; membership rows created during pilot window reviewed manually.

## Increment R3 — Clinics, Catalog & Pricing
Included: clinics/dentists/roster, portal clinic scope, catalog items, price lists + clinic overrides, onboarding/intelligence read models. Migrations: Crm/Catalog. Tests: M05 + portal scope suites. Acceptance: clinic create → dentist roster → portal visibility of own clinic only. Limitations: price overrides read-only display in item detail; no per-site config.

## Increment R4 — Case Intake & Management
Included: cases CRUD + lifecycle + revisions + notes + chart + preflight. Migrations: M06 + notes/timeline. Acceptance: draft→submit→accept→revise→complete/cancel with snapshots immutable. Limitations: post-accept edits via revisions only (by design).

## Increment R5 — Production Operations
Included: tasks lifecycle/deps/checklists/comments/bulk/saved views + support desk + queue/board views. Migrations: production/task tables. Acceptance: assignment/start/block/complete flows + concurrent-start conflict + cross-tenant blinds. Limitations: client-grouped workload windows disclosed.

## Increment R6 — QC, Rework & Approvals
Included: inspections (fail-needs-reason), idempotent rework, design approvals/pins, revision threads, Studio measurements. Migrations: approvals/revisions/studio. Acceptance: fail→rework→reinspect loop; exact-version binding. Limitations: no checklist catalog entity; no server mesh analysis.

## Increment R7 — Digital Assets & 3D
Included: validated uploads, version chains, attach/download, import center, points-only measurements, three.js viewer (desktop). Migrations: assets/files/import. Acceptance: spoof/traversal/cross-org probes; version integrity. Limitations: no AV verdict; client-only 3D; keyboard measurement path deferred.

## Increment R8 — Manufacturing Visibility, Inventory, Finance
Included: shipments lifecycle, equipment registry + maintenance, inventory ledger + reservations + transfers, procurement + receipt matching, invoices/payments/PDF/statements/forecasts. Migrations: dispatch/equipment/inventory/procurement/billing. Acceptance: handover→deliver POD, OpKey idempotency, payment race safety. Limitations: manual status only (no telemetry); lab A/R only (no SaaS).

## Increment R9 — Reports, Analytics, Ops
Included: dashboard panels, case/task analytics, demand outlook, supplier intel, ops health, release info, audit exports. Acceptance: counted-facts match server totals; truncation disclosed; no cross-org aggregation. Limitations: no new metrics; backup reported unverified.

## Increment R10+ (gated futures, NOT in initial scope)
Notifications engine, automation engine, SaaS billing/entitlements, external providers/devices/webhooks, AI product surface + external models, advanced/cross-org analytics, SSO, retention execution. Each requires its recorded decision + protocol + sandbox proof BEFORE any schedule. Never silently included because "routes exist" (permission strings ≠ systems; local AI ≠ provider).

Overall status today: R1–R9 READY FOR STAGING (pending staging proof + backup-drill witness per standing P1-01); R10+ BLOCKED BY DECISION. No increment claims production authorization — human approval per increment required.
