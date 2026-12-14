# Access Scopes

Catalog: `PartnerScopes` (`PartnerEcosystem.cs:21`). No admin scope exists
by design; enforcement is server-side per request.

## Scope table

| Scope | Meaning | Routes / service methods |
|---|---|---|
| `partner.cases.read` | Read clinics and cases | `GET /clinics`, `GET /cases`, `GET /cases/{n}` (`ListClinicsAsync`, `ListCasesAsync`, `GetCaseAsync`) |
| `partner.orders.submit` | **Reserved** — no endpoint | None (catalogued only) |
| `partner.orders.read` | **Reserved** — no endpoint | None (catalogued only) |
| `partner.handoffs.read` | Read design-handoff status | `GET /handoffs` (`GetHandoffAsync`) |
| `partner.shipments.read` | Read shipments + tracking callback | `GET /shipments/{n}`, `POST /callbacks/shipment-tracking` |
| `partner.catalog.read` | Read catalog items | `GET /catalog/items` (`ListCatalogAsync`) |
| `partner.invoices.read` | Read issued invoices | `GET /invoices` (`ListInvoicesAsync`) |

## Handoff dual-scope rule

`GET /handoffs` resolves with `handoffs.read`, but `GetHandoffAsync`
internally calls `GetCaseAsync`, which requires `cases.read`. A handoff
consumer therefore needs **both** scopes granted.

## Central enforcement

`PartnerV1Endpoints.Partner()` calls `PartnerAuth.ResolveWithIdentityAsync`
with the route's required scope before any service call; each
`PartnerApiService` method re-checks `HasScope` and additionally gates on
the `api.access` SaaS entitlement (`RequireApiAccessAsync`). Scope denials
are logged as redacted `ScopeDenied` activity.

## Edges tested

Cases-only key denied `GET /invoices` with 403 (`Scope_Enforcement`
contract test); unknown scopes rejected at register/decide time
(`Unknown scope` validation); orders scopes asserted present-but-unused
(`Orders_Scopes_Remain_Reserved_Without_Endpoints`).
