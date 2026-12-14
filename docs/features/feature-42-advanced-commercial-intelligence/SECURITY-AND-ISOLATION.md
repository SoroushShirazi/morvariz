# Feature 42 — Security & Isolation

## Permissions

No new permission strings. Reused: `pricing.read`, `pricing.manage`, `pricing.approve`, `finance.read` (+ `audit.read` for audit surfaces). `MembershipContext.Has` (owner bypass) is the single gate; every endpoint re-checks in the service (defense in depth).

## Organization isolation

- All 12 commercial tables carry `OrgId` with **fail-closed tenant query filters** on the DbContext; stores additionally pin `OrgId` explicitly (`IgnoreQueryFilters` + org predicate, M04 convention).
- Every service method re-checks `entity.OrgId == ctx.OrgId`; foreign ids answer **404** — existence never leaks.
- The pricing engine only receives already-resolved, org-scoped inputs; it can never read another tenant.
- Verified by `CommercialTests.CrossOrg_Isolation_ReturnsNotFound_ForForeignRecords` (item, contract, clinic, history, assignment probes all 404 across two organizations).

## Sensitive information

- Commercial surfaces are staff-only (`pricing.read`); portal/clinic memberships cannot reach them (verified by `CommercialTests.Permissions_MemberWithoutPricingRights_IsDenied`).
- The pricing breakdown (including excluded rules/discounts) is returned only behind `pricing.read`.
- Portal users never receive negotiated terms, contracts, or internal margins; the portal price-visible surfaces keep the A1 snapshot rule.

## Separation of duties

- Self-approval is blocked for negotiated pricing and price changes (`RequestedByMembershipId != decider`).
- Rejections require a reason; decisions are immutable records.
- Suspended organizations block all commercial writes (`EnsureWritableAsync`).

## Negative tests (all green)

Unauthorized reads/mutations → 403; cross-org id probes → 404; member without `pricing.*` → 403 for evaluate/create-discount/create-policy; self-approval → 403; rejected changes cannot be applied → 409; overlapping contracts/assignments → 409.
