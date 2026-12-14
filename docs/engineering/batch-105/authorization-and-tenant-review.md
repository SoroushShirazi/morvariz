# Authorization & Tenant Review (Batch105 — re-verified live)

Live E2E-10 (4/4 this batch): cross-org clinic/tenant/entitlement reads → blind 403/404. Backend cross-org suites green in 559. Branch = routing scope (never fragments OrgId). Portal = own-clinic ceiling enforced server-side. No global admin; no bypass; no frontend-only trust. No changes (nothing to fix).
