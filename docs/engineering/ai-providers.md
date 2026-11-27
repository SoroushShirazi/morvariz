# AI provider reliability and budget contract

Scope: `LocalDeterministicAiProvider`, `OllamaAiProvider`,
`OpenAiCompatibleAiProvider`, `CopilotService`, `EfAiBudgetGuard`, and the API
problem mapping. Clinical redaction and fail-closed output validation are the
separate safety boundary documented in [ai-safety.md](ai-safety.md); provider
fallback must not bypass it.

## Provider contract

`IAiProvider.CompleteAsync` accepts an `AiCompletionRequest` containing an
allowlisted use case, a system prompt, already minimized/redacted user content,
a character bound, tenant/correlation IDs, and a cancellation token. It returns
`AiCompletionResponse` with provider/model identity, character counts, and a
truncation flag. Providers do not read business records, choose tools, mutate a
case, or retry mutating operations. Grounded facts come only from copilot tools,
and both request and response remain subject to `AiRedaction`,
`AiClinicalGuard`, and `AiOutputValidator`.

| Provider | Network boundary | Credential/configuration |
|---|---|---|
| `local-deterministic` | No network and no model call | Default; bounded deterministic text |
| `ollama` | `POST api/chat` to loopback HTTP only (`localhost`, `127.0.0.1`, `[::1]`) | `Ai:OllamaBaseUrl`, `Ai:OllamaModel`; non-loopback and HTTPS Ollama URLs are rejected |
| `openai-compatible` | `POST chat/completions` to the configured HTTP(S) endpoint | `Ai:OpenAiCompatibleBaseUrl`, `Ai:OpenAiCompatibleModel`; Bearer key is environment-first |

For hosted composition, `MORVARIZ_AI_API_KEY` takes precedence over
`OPENAI_COMPATIBLE_API_KEY`. The configuration-key property remains only for
backward-compatible/local test hosting; production secrets belong in an
environment secret store, not source or `appsettings`. External composition
also requires explicit per-question consent. No provider writes prompts,
responses, API keys, request URLs, or transport exception objects to logs.

### Timeout and cancellation

`Ai:ProviderTimeoutSeconds` (default 15, valid range 1–60) is the strict
per-call composition cap. Each HTTP provider creates one linked token that
covers sending the request and reading/parsing the response. The older
provider-specific HTTP timeouts remain transport backstops, not substitutes for
this cap.

- Expiry of the per-call timer throws `AiProviderException` with
  `provider-timeout`.
- Cancellation supplied by the caller remains `OperationCanceledException`
  with the caller token; it is not relabelled as an outage or timeout.
- Copilot propagates caller cancellation rather than returning a stale answer.
  A disconnect normally writes no HTTP response.
- The deterministic provider also observes cancellation and clamps degenerate
  response bounds.

The copilot may keep its already verified deterministic answer **only after a
model/output failure**. That fallback is visible through `limit.provider` and
an audit `providerFailure=<code>` marker; it is not a silent success. Provider
selection/output cannot bypass clinical or output validation. Budget, prompt,
and audit infrastructure failures are not relabelled as provider failures.

## Typed failure matrix

Provider messages contain safe static diagnostics only. They deliberately do
not attach transport/parsing exception instances, whose URLs or inner messages
can contain sensitive material. `GlobalExceptionHandler` allowlists the code
again for any provider exception that escapes a direct caller, logs no provider
exception object, and emits RFC 9457 `application/problem+json` instead of an
unclassified 500.

| Condition | Stable code | Direct-provider behavior | API status if uncaught | Copilot behavior |
|---|---|---|---:|---|
| Connection refused/reset, DNS/transport I/O failure | `provider-unavailable` | `AiProviderException` | 503 | Verified template + visible provider limitation + audit marker |
| Other non-success status not listed below | `provider-unavailable` | `AiProviderException`; response body is not echoed | 503 | Same visible fallback |
| Per-call timeout | `provider-timeout` | `AiProviderException` | 504 | Same visible fallback |
| Malformed JSON or unsupported successful body | `provider-malformed-response` | `AiProviderException`, not `JsonException`/500 | 502 | Same visible fallback |
| Missing/blank completion | `provider-empty-response` | `AiProviderException` | 502 | Same visible fallback |
| HTTP 429 | `provider-rate-limited` | `AiProviderException` | 429 | Same visible fallback; retry later |
| HTTP 401/403 | `provider-unauthorized` | `AiProviderException`, no credential detail | 502 | Same visible fallback; operator checks configuration |
| Model output rejected by safety validator | `provider-rejected` audit marker | Input is not returned as completion | Not a direct provider API code | Drop model text, retain verified template + visible limitation |
| Caller cancellation | HTTP cancellation semantics | `OperationCanceledException` | No response on an aborted request | Propagated, not converted to provider success/failure |
| Provider composition disabled | `disabled` budget reason | No provider call | Not applicable | Verified template + budget limitation |
| Cap exhausted/truncated usage scan | `daily-cap` or `monthly-budget` | No provider call | Not applicable | Verified template + budget limitation and audit reason |

There is currently no automatic retry loop. This avoids multiplying provider
load and budget consumption; the client can present the stable code without an
indefinite spinner.

## Budget model

The effective policy is the `Ai` section bound to `AiPolicyOptions`:

- `AiEnabled=false` is the kill switch; provider composition is skipped.
- `DailyRequestCap` defaults to 500 per organization per UTC day. Counting uses
  `ai.copilot-asked` audit totals, so it limits copilot requests rather than
  claiming to meter provider tokens.
- `MonthlyInputCharBudget` defaults to 5,000,000 characters per organization
  per UTC month. It sums the metadata `inputChars=` marker; prompts and
  payloads are not read from audit data.
- Monthly scans use at most 40 pages of 500 rows. If the scan cannot prove the
  complete count, it fails closed with `monthly-budget` rather than
  undercounting.

`CheckAsync` is an advisory early deny only. Before a real provider call,
`TryReserveAsync` performs the check and creates a five-minute hold in one
atomic per-organization operation. Holds include both a daily request count and
monthly estimated input characters. All scoped `EfAiBudgetGuard` instances in
the process share the same gates and holds. Live holds are never evicted to save
memory: forgetting one would reopen the overspend race. `ReleaseAsync` uses the
same gate, so concurrent reserve/release operations cannot lose updates. The
hold is released after the corresponding audit row is saved; failed saves leave
it to expire, a fail-closed temporary over-count instead of an under-count.

**Atomicity boundary:** this ledger prevents overspend among concurrent callers
within one API process. It is not a distributed reservation system. Multiple
API replicas require a shared transactional reservation ledger before a
cross-instance no-overspend guarantee can be claimed. Likewise, character
budgets are an application cost guard, not a substitute for limits configured
at the provider account.

## Verification

Use an isolated test database only; the reliability suite itself uses loopback
or fake transports and no external provider:

```powershell
$env:DentalLab_TestConnection = 'Server=localhost;Database=Morvariz_W3B_3_AiProv;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;'
dotnet build -m:1
dotnet test tests/DentalLab.IntegrationTests -m:1 --filter "FullyQualifiedName~AiProviderReliability"
dotnet test tests/DentalLab.IntegrationTests -m:1 --filter "FullyQualifiedName~OllamaProvider|FullyQualifiedName~AiCopilot"
dotnet test tests/DentalLab.UnitTests -m:1
```

The reliability suite covers provider-down, HTTP status mapping, strict
Ollama/OpenAI-compatible timeouts, propagated cancellation, malformed/empty
responses, transport reset, secret-free failures and API logs/problems,
exhausted budgets, daily and monthly concurrent reservation races, multiple
scoped guards, balanced concurrent releases, visible copilot fallback, and
local-provider bounds.
