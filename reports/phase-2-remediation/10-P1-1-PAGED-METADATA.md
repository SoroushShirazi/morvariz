# 10 — P1-1: paged list responses did not echo the paging that was applied

## Defect

Most list endpoints returned `{ items, total }` and enforced a page size
ceiling silently. A caller sending `page=0&pageSize=5000` was served page 1 with
50 rows but could not know it: the response carried neither the applied `page`
and `pageSize` nor the enforced `max`. Clients therefore rendered the wrong page
number, kept requesting sizes the server would never honour, and could not
disable "rows per page" options above the ceiling. `PortalEndpoints` did not even
normalise `page`/`pageSize` at the edge, so the echoed values would have been
raw.

## Contract

`src/DentalLab.Api/Query/Paged.cs`

```csharp
public static class Paged
{
    public const int DefaultPage = 1;
    public const int DefaultSize = 50;
    public const int DefaultMax = 200;

    public static (int Page, int PageSize) Of(int page, int pageSize,
        int max = DefaultMax, int @default = DefaultSize);

    public sealed record Envelope<T>(
        IReadOnlyList<T> Items, int Total, int Page, int PageSize, int Max);

    public static Envelope<T> Of<T>(IEnumerable<T> items, int total,
        int page, int pageSize, int max = DefaultMax);
}
```

Wire shape (System.Text.Json web defaults):

```json
{ "items": [...], "total": 12, "page": 1, "pageSize": 50, "max": 200 }
```

* `page`/`pageSize` are the **effective** values, never the raw query values.
* `max` is the ceiling the server enforces, so clients can stop guessing.
* Lazy projections are materialised exactly once (asserted by test).
* The record is named `Envelope`, not `Page`, because a record member cannot
  repeat its enclosing type name while the wire member must stay `page`.

Additive only: existing clients that read `items`/`total` are unaffected.

## Endpoints converted

Default profile — `max: 200`, default size `50`:

| File | Responses |
|---|---|
| `CaseEndpoints.cs` | 6 (cases, my cases, tasks, tickets, pending inspections, identity tasks) |
| `CrmEndpoints.cs` | 2 (clinics, catalog) |
| `FinanceEndpoints.cs` | 1 |
| `GovernanceEndpoints.cs` | 1 (audit query) |
| `ImportEndpoints.cs` | 1 |
| `InventoryEndpoints.cs` | 3 |
| `PortalEndpoints.cs` | 1 (my cases — edge normalisation added) |
| `ProcurementEndpoints.cs` | 3 |
| `ShipmentEndpoints.cs` | 1 |
| `WorkbenchEndpoints.cs` | 1 |

Total `Paged.Of(...)` envelope call sites: **20**.

Custom-shaped responses keep their extra fields and now carry `page`, `pageSize`
and `max = Paged.DefaultMax`:

| File | Responses |
|---|---|
| `AssetEndpoints.cs` | 1 |
| `NotificationEndpoints.cs` | 1 |
| `InventoryCenterEndpoints.cs` | 4 (counts profile: max 200, default 25) |

Total anonymous-metadata sites: **6**.

Structured page records that already travelled through the service layer:

* `IntakeQueuePage` — gained `Max = 100`; the service echoes the same
  `page`/`pageSize` it applied (`IntakeReviewService.cs:55-57`).
* `WorkflowInstancePage` — gained `Max = 100`; both constructors pass the
  applied page/pageSize (`WorkflowIntelligenceService.cs:93`, `:186`).

## Truthfulness audit

Every converted handler normalises **before** calling the service, and the
service clamp was checked for each source:

| Service | Clamp | Edge profile used |
|---|---|---|
| `CaseService`, `ProductionService`, `SupportDeskService` | max 200, default 50 | same |
| `CrmService` | max 200, default 50 | same |
| `FinanceService`, `InventoryService`, `NotificationService`, `WorkbenchService` | max 200, default 50 | same |
| `DigitalAssetService` | max 200, default 50 | same |
| `ImportJobStore`, `ProcurementStores`, `ShipmentStores` | no service clamp (edge governs) | same |
| `EfAuditReader.QueryAsync` | no clamp (edge governs) | same |
| `InventoryCountService` | max 200, default 25 | same (counts handler uses `max: 200, @default: 25`) |
| `WorkflowIntelligenceService` | max 100, default 25 | edge `max: 100` |
| `IntakeReviewService` | max 100, default 30 | contract record echoes applied values |
| `PortalService.SearchMyCasesAsync` | max 200, default 50 | same |

Because the edge always converts an out-of-range value first, the service never
re-clamps to a different value than the echo.

## Executable verification

```text
$ dotnet test tests/DentalLab.IntegrationTests --filter FullyQualifiedName~PagedMetadataTests
Total tests: 42 — all Passed
```

Includes: envelope echoes applied paging (0/5000 → 1/50), custom max honoured,
lazy projection enumerated once, wire-shape pinned by serializing and reading
`items/total/page/pageSize/max`, and the edge/service profile parity checks for
inventory counts and workflow intelligence.

Runtime probe against the isolated stack (real HTTP, real token):

```text
GET /orgs/{org}/cases?page=0&pageSize=5000   -> 200 keys=items,total,page,pageSize,max page=1 pageSize=50 max=200 rows=1
GET /orgs/{org}/cases?page=3&pageSize=25     -> 200 page=3 pageSize=25 max=200 rows=0
GET /orgs/{org}/tasks?page=2&pageSize=100    -> 200 page=2 pageSize=100 max=200 rows=0
```

`frontend/e2e/cases.spec.ts` (23/23) and `frontend/e2e/inventory-paging.spec.ts`
(1/1) pass against the new envelope, proving the added fields did not break
existing consumers.

## Status

**FIXED** for every paged list response in the API. **NOT TESTED**: no client
currently reads `max` to hide oversized page-size options; the UI keeps its own
fixed choices. The metadata is available and truthful for that follow-up.
