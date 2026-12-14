# API Versioning — Partner External API

Base path: `/api/v1/partner/v1` (`PartnerV1Endpoints.MapPartnerV1`,
`src/DentalLab.Api/Endpoints/PartnerEndpoints.cs:241`). Group tag
`PartnerV1`, rate-limited by the `partner-api` policy (`RateLimiting.cs`).

## Version contract per route (all `GET` unless noted)

| Route | Scope | Service method | Errors |
|---|---|---|---|
| `GET /clinics` | `partner.cases.read` | `PartnerApiService.ListClinicsAsync` | 401 no/bad key, 403 scope/entitlement |
| `GET /cases?clinicId=&status=&page=` | `partner.cases.read` | `ListCasesAsync` (page size 50) | 401/403, 404 unknown clinic |
| `GET /cases/{caseNumber}` | `partner.cases.read` | `GetCaseAsync` | 401/403, 404 unknown case |
| `GET /handoffs?caseNumber=` | `partner.handoffs.read` (+ `cases.read` inside) | `GetHandoffAsync` | 401/403, 404 no handoff |
| `GET /shipments/{shipmentNumber}` | `partner.shipments.read` | `GetShipmentAsync` | 401/403, 404 unknown shipment |
| `GET /catalog/items` | `partner.catalog.read` | `ListCatalogAsync` (50) | 401/403 |
| `GET /invoices?clinicId=` | `partner.invoices.read` | `ListInvoicesAsync` (drafts filtered) | 401/403, 404 unknown clinic |
| `POST /callbacks/shipment-tracking` | `partner.shipments.read` | `CallbackService.RecordTrackingAsync` | 401/403, 404/409 validation |

Auth is `X-Api-Key` header only. Failures are `problem+json` via
`ProblemFactory` (`code` property asserted in `PartnerApiContractTests`).

## Backward-compatibility rules

- Additive only: new fields/routes, never rename/remove in v1.
- `PartnerEventTypes.SchemaVersion = "v1"` constant; event names match
  `^[a-z]+(\.[a-z]+){1,2}$` (`PartnerContractTests`).
- `System.Text.Json` web defaults: unknown fields ignored
  (`Unknown_Fields_Are_Ignored_For_Forward_Compatibility`).
- Decimals keep precision (`InvoiceStatus_Preserves_Decimal_Precision`);
  dates round-trip (`CaseStatus_RoundTrips_With_Web_Casing`).

## Lifecycle

- Supported: `v1` only. No deprecated version exists.
- Unknown versions (e.g. `/api/v1/partner/v2/clinics`) fall through routing
  and return `404` problem (`PartnerV1_Unsupported_Version_Returns_404_Problem`).

## Contract tests

- `tests/DentalLab.UnitTests/PartnerContractTests.cs` — serialization,
  precision, event/scope naming invariants.
- `tests/.../PartnerApiContractTests.cs` — wire auth/scope/isolation,
  `OpenAPI_Contains_Partner_Paths_And_Matches_Routes` (`/openapi/v1.json`),
  rate-limit `429` + `Retry-After` + `rate-limited` code.
