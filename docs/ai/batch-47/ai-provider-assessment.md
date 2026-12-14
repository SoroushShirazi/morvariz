# AI Provider Assessment

Classification: VERIFIED | PROPOSED | DECISION REQUIRED | EXTERNAL | UNSUPPORTED | ASSUMPTION

## Outcome

- DECISION REQUIRED — No external AI provider is approved. No sandbox, no API keys, no DPA, no retention/regional agreement, no pricing/rate-limit contract exists in-repo or in-docs.
- IMPLEMENTED — Provider-independent contracts + local deterministic provider only (`IAiProvider`, `LocalDeterministicAiProvider`, `rule-template-v1`). No network calls. No credentials in source.

## What was inspected (no provider assumed)

- VERIFIED — `appsettings.json` has no `Ai` section and no provider keys. `Directory.Packages.props` contains no AI SDK.
- VERIFIED — `src/` contains no `HttpClient` AI calls, no OpenAI/Anthropic/LLM references (functional), no token-usage tracking, no model config.
- VERIFIED — Only `LocalDeterministicAiProvider` is registered (`DependencyInjection.cs`): `AddSingleton<IAiProvider, LocalDeterministicAiProvider>`. External providers can implement `IAiProvider` later without touching Application/Domain/Api.

## Evaluation criteria (for a future approved provider — not claimed as satisfied)

If Product later approves a provider, the following MUST be evidenced before activation (each is currently UNSUPPORTED):

1. Official API availability + supported models + structured output / function calling (UNSUPPORTED — not evaluated against any live API).
2. Auth mechanism; secret storage in KeyVault/env only, never source (PROPOSED policy).
3. Data retention / training-use / re-identification policy + DPA + explicit authorization for any patient/customer data (DECISION REQUIRED).
4. Regional processing + data-residency mapping (DECISION REQUIRED).
5. Rate limits, token limits, pricing, reliability/SLO, sandbox availability, contractual terms (EXTERNAL — must come from vendor contract, never invented).
6. Exit strategy: prompt/template versioning + grounded-answer contract keep responses portable; provider swap = new `IAiProvider` implementation (PROPOSED).

## Guardrails already in code

- IMPLEMENTED — `AiOptions{MaxAnswerChars=4000, MaxSources=20, MaxFailuresTake=10, ProviderTimeoutSeconds=15}` bounds cost/latency even after a provider is added.
- IMPLEMENTED — `AiRedaction` minimization + `AiOutputValidator` bounds apply regardless of provider.
- IMPLEMENTED — No patient-identifying or contact PII may be sent externally without explicit authorization (see `ai-data-protection.md`); local provider never leaves the boundary.

## Recommendation

Keep `PROVIDER OR DATA POLICY REQUIRED` until Product + legal approve a specific provider, sandbox, DPA, retention schedule, and residency. Do not register for paid services or accept agreements in this batch.
