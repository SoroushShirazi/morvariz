# API Contracts (MP03)

No new endpoints, no changed contracts. Reused (all pre-existing, permission-guarded): 12 list/search endpoints (`/orgs/{id}/cases|clinics|catalog/items|tickets|invoices|assets|equipment|inventory/items|suppliers|partners|knowledge/documents`, `/workforce/courses`, `/inventory/receipts` untouched) plus the same `{items, total}` / bare-array envelope handling as the pages. Response envelope, validation, 403/401/422 semantics unchanged. This doc exists to record the deliberate no-backend-change decision, not a new contract.
