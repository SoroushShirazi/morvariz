# Feature 42 — Database & Migrations

## Migration M119 (`20261110193947_M119_CommercialIntelligence`)

Additive only. Creates schema `commercial` with 12 tables:

`PriceRules`, `CommercialContracts`, `CommercialContractLines`, `CommercialContractVersions`, `CommercialDiscounts`, `NegotiatedPrices`, `CommercialPriceHistory`, `PriceChangeRequests`, `PriceChangeLines`, `CommercialApprovals`, `CommercialApprovalPolicies`, `OrgPriceListAssignments`

plus one additive column `billing.InvoiceLines.CommercialSnapshotJson` (`nvarchar(max)`, nullable).

No drops, no destructive changes, no data modification. Rollback = drop the 12 tables + drop the column.

## Constraints & indexes

- `IX_CommercialContract_Org_Number` unique (org, number).
- `IX_CommercialContractVersion_Contract_Version` unique.
- `RowVersion` concurrency tokens on PriceRule, Contract, Discount, NegotiatedPrice, PriceChangeRequest, CommercialApproval, ApprovalPolicy, OrgPriceListAssignment.
- Query indexes on (org, status, validFrom) for rules/discounts, (org, clinic, item, status) for negotiations, (org, item, validFrom) for history, (org, clinic, validFrom) for assignments, (targetKind, targetId) for approvals.

## Verification

- Generated against the design factory (`DENTALLAB_DESIGN_CONNECTION`), applied to **both** test databases (`DentalLabOs_Test_Mp26` integration, `DentalLabOs_Test_E2E` browser).
- `dotnet ef migrations has-pending-model-changes` → **No changes have been made to the model since the last migration.**
- Integration tests reset the `branding` and `commercial` schemas via Respawn (added to `TestInfrastructure`).
- Production/dev data untouched; `DentalLabOs_Dev` was never targeted.

## Historical integrity guarantees

History rows are append-only; the only updates ever applied are interval closures. Issued invoice lines store their provenance JSON but their amounts always come from the accept-time case snapshot (A1) — a later price change, contract amendment or service rename can never rewrite an issued invoice.
