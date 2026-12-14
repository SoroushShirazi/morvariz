# Method-Level Service Handbook (Batch101 — implementation-read exemplars)

`InventoryService.ReserveAsync(ctx,itemId,locationId,qty,caseId?,taskId?,opKey?,note?,lot?,expiry?,ct)`: why — race-safe stock hold with traceability; callers: reservation endpoints + case/task flows (RequireCaseTaskRefs); reads items/locations/movements/reservations; writes Reservation + Reserve movement in Serializable tx; perm `inventory.reserve` + writable + lot-received rule + availability check; RowVersion conflict → 409 with opKey re-read; audit `inventory.reserved`; tests: inventory suites + concurrency tests.
`FinanceService.RecordPaymentAsync(...)`: see responsibility catalog; callers: payment endpoints; writes Payment + invoice status in one UoW; idempotent replay by key; overpayment rejected (no silent credit); tests: finance suites.
`MembershipService.AcceptAsync(token,user,pw,ct)`: why — invitation redemption; single-accept via invitation RowVersion + email uniqueness; writes user/membership/roles(+portal scope); tests: M04 race suite (incl. B97-FLAKE-01 watch).
`PartnerApiService.*`: scope→entitlement→narrow DTO; read-only; tests: PartnerPlatformTests + SaaS denial test.
`SaasTenantService.EnsureProvisionedAsync`: idempotent registry + Draft subscription; tests: SaasPlatformTests.
Remaining significant methods follow the same documented shape (Batch100 handbook); full per-method prose for all ~500 methods is explicitly out of scope — coverage levels reported honestly in the verification matrix.
