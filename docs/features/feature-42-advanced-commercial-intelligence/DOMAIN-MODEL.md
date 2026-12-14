# Feature 42 — Domain Model

All entities live in `src/DentalLab.Domain/Commercial/Commercial.cs` (schema `commercial`, M119). Tenant == `OrgId`; clinic/item/list links are Guid references re-checked by services (ADR-0008: no cross-schema FKs). Money is `decimal` (`decimal(19,4)`).

## Entities

| Entity | Table | Purpose | Key invariants |
|---|---|---|---|
| `PriceRule` | `commercial.PriceRules` | Percentage/fixed adjustment | Active + validity window + scope match; layered on the resolved base, never replaces it |
| `Contract` | `commercial.CommercialContracts` | Clinic-scoped commercial agreement | Number unique per org; version counter; transition table in `CommercialRules.IsValidContractTransition` |
| `ContractLine` | `commercial.CommercialContractLines` | Per-item term (unit price and/or discount %) | One row per (contract, item); only editable while Draft |
| `ContractVersion` | `commercial.CommercialContractVersions` | Immutable amendment snapshot | Unique (contract, version); appended on create/amend |
| `Discount` | `commercial.CommercialDiscounts` | Conditional reduction | Stacking policy ∈ {None, BestOnly, All}; min amount/quantity; scopes |
| `NegotiatedPrice` | `commercial.NegotiatedPrices` | Explicit agreed price | Only `Approved` rows participate; supersession closes overlaps; half-open validity |
| `CommercialPriceHistory` | `commercial.CommercialPriceHistory` | Append-only effective-price facts | Half-open `[ValidFrom, ValidTo)`; written by every effective-price mutation; zero-length rows hidden |
| `PriceChangeRequest` / `PriceChangeLine` | `commercial.PriceChangeRequests/Lines` | Controlled bulk price change | Status machine; old+new prices captured; idempotent apply |
| `CommercialApproval` | `commercial.CommercialApprovals` | Decision record for changes/negotiations | No self-approval for restricted operations; immutable decision trail |
| `ApprovalPolicy` | `commercial.CommercialApprovalPolicies` | Threshold rules | Four dimensions; strictest threshold wins |
| `OrgPriceListAssignment` | `commercial.OrgPriceListAssignments` | Clinic → list assignment | No overlapping active assignments per clinic; half-open window |

## Status vocabularies

`CommercialStatuses` (Active/Archived), `ContractStatuses` (Draft/Active/Suspended/Expired/Terminated/Archived), `NegotiatedStatuses` (Proposed/PendingApproval/Approved/Active/Expired/Superseded/Rejected), `PriceChangeStatuses` (Draft/Submitted/Approved/Rejected/Scheduled/Applied/Cancelled), `ApprovalStatuses` (Pending/Approved/Rejected/Cancelled/Superseded), `DiscountStacking` (None/BestOnly/All), `ApprovalDimensions` (price-change-percent, price-change-absolute, negotiated-deviation-percent, discount-percent).

## Pure rules (`CommercialRules`)

- `RequiresApproval(policies, dimension, value)` — strictest enabled threshold.
- `PercentageDifference(old, new)` — null on a zero base.
- `Overlaps(aFrom, aTo, bFrom, bTo)` — half-open interval overlap.
- `IsValidContractTransition(from, to)` — the contract state machine.

## History interval maintenance

When a new effective price is written for (org, item, clinic): every open or overlapping row is closed (`ValidTo = new ValidFrom`, or zero-length when fully superseded), then the new open row is inserted. Rows are never updated except for interval closure, and never deleted.
