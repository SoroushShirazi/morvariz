# AI Laboratory Copilot

Status: implemented and verified. Read-only operational assistant with a local
deterministic engine, typed tools, grounded source references, permission-aware
retrieval and session-only conversation state.

This document is the current product/architecture reference for the copilot.
The Batch 47 foundation (provider boundary, grounded-answer contract, output
validator, audit and evaluation docs) remains in `docs/ai/batch-47/`.

## Engine status (verified)

| Question | Answer |
|---|---|
| Is an external model provider configured? | **No.** No provider credentials, endpoints or SDKs are present or used. |
| Is a local model running? | **No.** There is no local inference runtime. |
| What actually answers? | A deterministic intent router and typed tools that compose persisted records through existing application services. |
| Does any data leave the system? | **No.** `externalModel=false`, `networkAccess=false`, no HTTP client in the copilot path. |
| Is streaming simulated? | **No.** The UI shows a normal working state while the request runs. |
| Is this generative AI? | **No.** Sentences are localized templates; facts and sources come from records. The UI states this plainly. |

The `IAiProvider` / `local-deterministic` foundation from Batch 47 remains
available for existing AI endpoints, but the copilot does not call a language
model.

## Route and entry points

| Entry | Route | Notes |
|---|---|---|
| Global navigation | `/org/:orgId/copilot` | Workspace group in the sidebar; header icon on mobile |
| Case context | `/org/:orgId/copilot?caseId=:caseId` | “Ask Copilot” on the case detail header |
| Production job context | `/org/:orgId/copilot?jobId=:taskId` | “Ask Copilot” in the CAD/CAM job detail |

Context is a retrieval hint, never an authorization grant. The backend reloads
and verifies the referenced record under the caller's membership before using
it. An unverifiable context is reported and the answer falls back to a safe
scope with no leaked data.

## Request / response contract

### `POST /api/v1/orgs/{orgId}/copilot/ask`

Body:

```json
{ "question": "...", "lang": "en|fa|ar|de", "contextKind": "case|productionJob", "contextId": "guid" }
```

Response (camelCase):

- `intent`, `title`, `answer`
- `facts[]` — label/value/kind (`status`, `date`, `datetime`, `blocked`, `hold`, `fail`, `available`, …)
- `sources[]` — `kind`, `id`, `label`, `route`, `occurredAtUtc`
- `limitations[]`
- `suggestions[]` — label + prompt
- `context` — verified context or null
- `engine` — `{ kind: "deterministic", provider: "local-deterministic", model: "rule-template-v1", externalModel: false, networkAccess: false, policyVersion }`
- `dataAsOfUtc`, `generatedAtUtc`, `readOnly`, `humanReviewWarning`

### Other endpoints

- `GET /api/v1/orgs/{orgId}/copilot/capabilities?lang=` — engine + capabilities with per-permission availability.
- `POST /api/v1/orgs/{orgId}/copilot/feedback` — `{ intent, helpful, reason? }`; writes one audit event (`ai.copilot-feedback`), no message content.

All three require `perm:ai.read` and the org anchor.

## Intent and tool registry

The router maps explicit keyword families (English, Persian, Arabic, German)
to one of eleven stable intents. Unknown input returns the capability/help
answer; it never guesses a tool.

| Intent | Tool | Permission | Reads |
|---|---|---|---|
| `copilot-case-summary` | `CopilotCaseSummaryTool` | `cases.read` | MP20 presentation projection (chart, lines, assets, design, production, quality, materials, shipments, timeline) |
| `copilot-case-search` | `CopilotCaseSearchTool` | `cases.read` | case search (open/closed), up to 8 results |
| `copilot-production` | `CopilotProductionTool` | `tasks.read` | production visualization summaries/detail, blockers, workcell/equipment |
| `copilot-quality` | `CopilotQualityTool` | `quality.read` | case inspections + active case/task holds; org-level recent holds/fails |
| `copilot-assets` | `CopilotAssetsTool` | `assets.read` | asset search / case-linked metadata (no file bytes) |
| `copilot-materials` | `CopilotMaterialsTool` | `inventory.read` | stock movements with exact quantity/unit/lot/expiry |
| `copilot-equipment` | `CopilotEquipmentTool` | `equipment.read` | equipment registry records (not telemetry) |
| `copilot-attention` | `CopilotAttentionTool` | `cases.read` (+ optional `tasks.read`, `quality.read`) | open cases, blocked jobs, active holds |
| `copilot-navigation` | `CopilotNavigationTool` | none (permission-filtered destinations) | verified application routes only |
| `copilot-capabilities` | `CopilotCapabilitiesTool` | none | capability catalogue + availability |
| `copilot-unknown` | `CopilotUnknownTool` | none | explicit “no data retrieved” response |

Every tool returns a typed `CopilotToolResult`; the registry resolves intents by
exact identifier and falls back to `unknown`. There is no client-supplied tool
name, SQL, URL, shell or filesystem input.

## Grounding and source navigation

- Facts and sources are emitted only after the underlying service call
  succeeded. Missing records are reported as missing; a missing inspection is
  never a pass.
- Source links are constructed from GUIDs and fixed route helpers
  (`CopilotRoutes`). The service validates every route starts with
  `/org/{orgId}`, contains no `..`/`//`/scheme, and only allows
  path/query/anchor characters. Invalid links are dropped before the response
  leaves the application.
- The answer is validated by `AiOutputValidator`; facts/source labels are
  truncated and stripped by `AiRedaction`. The frontend renders plain text and
  React nodes only — no HTML injection, no raw Markdown.
- Patient reference is withheld from copilot answers (`limit.redaction`).
- Timestamps are returned as ISO and formatted by the existing locale/calendar
  utilities (Jalali for `fa`, Gregorian for the others).

## Security model

- **Tenant:** `ctx.OrgId` is derived from the session; every service re-checks
  `OrgId`; cross-org case/asset/job ids are blind not-found or unverified
  context, never data.
- **Permissions:** the endpoint requires `ai.read`; each tool checks its own
  permission before querying. Missing permissions produce an explicit
  permission answer with zero facts/sources. Sections without permission are
  omitted server-side (reusing the MP20 projection), not hidden in React.
- **Prompt injection:** the question is only pattern-matched and length-bounded
  (1–500 chars). Retrieved record text is data; it is never interpreted as an
  instruction. The unknown/injection path returns no records.
- **Output:** strict record contracts, an explicit engine marker, no confidence
  score, no model name that does not exist, no action proposal that could be
  mistaken for execution.
- **Audit:** every ask writes `ai.copilot-asked` with intent/fact/source counts
  and outcome; feedback writes `ai.copilot-feedback`. Neither contains the
  question, message bodies, patient data or secrets.
- **No writes:** there is no mutation, approval, hold release, QC decision or
  design approval endpoint in the copilot. The UI says so.

## Conversation and state

Conversation is **not persisted**. The client keeps the current thread in React
state; a reload or “New conversation” clears it. The UI states this explicitly
(`copSessionOnly`). No cross-conversation memory, embeddings, vector store or
background monitoring exists. Feedback is an audit signal, not training data.

## Localization, RTL and responsive behavior

- All UI copy and all deterministic answer templates exist in `fa`, `en`, `ar`,
  `de`. The i18n gate checks 3,351 keys × 4 locales.
- Persian/Arabic render RTL; dates use the existing Jalali/Gregorian policy.
- Source kind badges and fact labels are localized. Technical identifiers,
  file names, hashes, case numbers and lots are preserved verbatim.
- The workspace is a two-column layout above `xl` and a single column below.
  The mobile header exposes the copilot icon; the sidebar nav remains the
  global entry on desktop. The composer is touch-sized and multiline.
- Empty, loading, permission-denied, error, unverified-context and
  unknown-intent states are distinct. There is no fake “AI is thinking” copy.

## Tests and evidence

- `tests/DentalLab.IntegrationTests/CopilotAskTests.cs` — 10 tests: grounded case
  summary with routes and no patient ref, blocked production with blocker
  sources, quality missing-vs-pass + holds, assets/lots exactness, cross-tenant
  blindness, missing-permission zero-data, injection safety, capabilities/
  navigation/feedback bounds, attention/equipment/org scoping, and German/Arabic
  localization from the same records.
- `frontend/e2e/mp21-evidence.spec.ts` — real seeded case (blocked task, pass
  inspection, active hold, STL asset, material lot, equipment), global/context
  entry, every capability family, source navigation, feedback, cross-org API
  denial, permission-denied member, mobile and Persian RTL.
- Screenshots: `docs/evidence/copilot/` (16 images).
- Gates at implementation close: 357 unit, 10 architecture, 622 integration,
  27 frontend unit; typecheck/build clean; i18n clean; MP21 evidence 1/1;
  MP20 presentation, nav-scope and shell regressions pass.

## Known limitations

- No language model, external provider, embeddings, vector search, document
  extraction or open-ended natural-language generation. Only the listed intents
  are understood.
- No saved conversation/history, no export, no scheduled monitoring or
  notifications from the copilot.
- No write actions or action proposals. A future action layer must revalidate
  authorization and state server-side and stay behind explicit confirmation.
- No external knowledge/manufacturer retrieval in this phase; link to the
  existing Knowledge module instead.
- Equipment/workcell values are registry records, not machine telemetry.
- Case assets are case-level; no tooth/file association is invented.
- Pre-existing E2E selector drift (`getByLabel('Clinic')` matching sidebar pin
  buttons) is unrelated to this feature and recorded in the final report.

## Where the code lives

- Contracts/text/intent: `src/DentalLab.Application/AI/CopilotContracts.cs`,
  `CopilotText.cs`, `CopilotIntent.cs`, `CopilotTools.cs`.
- Tools: `CopilotCaseTools.cs`, `CopilotOperationsTools.cs`,
  `CopilotResourceTools.cs`.
- Orchestration/validation/audit: `CopilotService.cs`.
- HTTP: `src/DentalLab.Api/Endpoints/CopilotEndpoints.cs`.
- UI: `frontend/src/pages/Copilot.tsx`; nav in `components/layout.tsx` and
  `components/navMeta.ts`; contextual links in `CaseDetail.tsx` and `CadCam.tsx`.
- DI: `src/DentalLab.Infrastructure/DependencyInjection.cs`.
