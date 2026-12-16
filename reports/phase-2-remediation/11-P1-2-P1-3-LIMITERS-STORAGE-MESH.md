# 11 — P1-2 / P1-3: rate-limit wiring, storage outage mapping, bounded mesh reads

## P1-2 — named limiter policies, attached to the costly endpoints

### Defect

Limiter policies were attached with string literals (`RequireRateLimiting("uploads")`).
A typo compiled, attached **no** policy metadata, and silently disabled the
brake: the limiter only sees endpoint metadata after routing, so a mismatched
name is indistinguishable from "no limiter". Several of the highest
per-request-cost endpoints (LLM-backed AI, report execute/export, import
execute, intake analyze) had no brake at all.

### Fix

`src/DentalLab.Api/RateLimiting/RateLimiting.cs`

```csharp
public const string Uploads   = "uploads";    // 30/min per IP
public const string Expensive = "expensive";  // 60/min per IP
```

Applied to every ingress that pays for buffering or remote compute:

| Policy | Sites | Endpoints |
|---|---|---|
| `Uploads` | 5 | asset upload, branding asset upload, document-intelligence upload, catalog import upload, portal upload |
| `Expensive` | 17 | 6× AI, 2× analytics report execute/export, automation run, copilot, import execute, intake analyze, 2× integration sync, 3× knowledge assistant |

Total named sites: **22** across 12 endpoint files. Literal policy names
remaining in `src/DentalLab.Api/Endpoints`: **0** (grep proof).

Ordinary business reads deliberately stay unthrottled — the limiter is a flood
brake, not an authorization control.

### Verification

`tests/DentalLab.IntegrationTests/RateLimiterWiringTests.cs` asserts endpoint
**metadata** (which only exists when `RequireRateLimiting` matched a registered
policy), plus the wire values of the constants:

```text
$ dotnet test tests/DentalLab.IntegrationTests --filter FullyQualifiedName~RateLimiterWiringTests
Passed! - Failed: 0, Passed: 24, Skipped: 0, Total: 24
```

* `Policy_Constants_Keep_Their_Wire_Values`
* `Endpoint_Carries_Expected_Rate_Limit_Policy` (theory over the covered routes)
* `Ordinary_Business_Read_Has_No_Rate_Limit_Policy`

The 429 behaviour itself is proven over real HTTP by the pre-existing
`RateLimitTests` and `M36OtpRateLimitTests`, both inside the 1025-test
integration suite that passed on this mission.

## P1-3 — storage outage masked as 5xx; unbounded mesh reads

### 3a. Upload write failure

`DigitalAssetService.UploadAsync` called `files.StoreAsync(...)` with no
exception boundary: an `IOException`/`UnauthorizedAccessException` from the
storage root escaped as an unhandled 500 with no stable problem code.

Now:

```csharp
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
{
    return Result<AssetDetails>.Fail(Errors.DependencyUnavailable("file storage"));
}
```

→ stable `dependency-unavailable` → HTTP 503, localized `errDependency`, and a
retryable signal instead of an opaque 500.

Mesh consumers that read a stored object no longer report a **storage outage**
as a missing file: a genuine missing key is still the store's not-found above;
a failed read stream is now `dependency-unavailable`.

### 3b. Unbounded mesh reads

Five call sites copied an arbitrary stream into a `MemoryStream` with
`CopyToAsync` — memory use bounded only by what the store returned, not by the
declared asset size:

* `MeshAnalysisService.cs:304`
* `ModelComparisonService.cs:493`
* `PrecisionMeasurementService.cs:293`, `:749`
* `ReviewService.cs:935`

They now use `MeshIo.ReadBoundedAsync(stream, (int)MeshLimits.MaxFileBytes, ct)`
(`src/DentalLab.Application/Mesh/MeshIo.cs`):

* `Stream.Length` is never consulted (metadata can lie);
* bytes are counted while streaming with an 81,920-byte rented buffer;
* the cap is enforced one byte past the limit;
* over-cap input fails with a `validation` error, not an OOM.

### Verification

```text
$ dotnet test tests/DentalLab.UnitTests --filter FullyQualifiedName~MeshIoBoundedReadTests
Passed! - Failed: 0, Passed: 5, Skipped: 0, Total: 5
```

* `Empty_stream_returns_an_empty_array`
* `Exact_cap_stream_is_read_completely`
* `One_byte_over_cap_fails_with_validation`
* `Understated_length_cannot_smuggle_bytes_past_the_cap`
* `Cancelled_token_throws_operation_canceled`

The Studio regression suite (`studio.spec.ts`, 11/11) exercises the real
analysis, comparison, measurement and review paths against stored meshes after
the change.

## Status

* P1-2 wiring: **FIXED** — 24/24 wiring tests, constants pinned.
* P1-3 upload outage mapping: **FIXED by inspection + compile**; a deliberate
  storage-outage injection test does not exist — **NOT TESTED** for the 503
  response itself.
* P1-3 mesh bounds: **FIXED** — 5/5 bounded-read tests, Studio 11/11.
