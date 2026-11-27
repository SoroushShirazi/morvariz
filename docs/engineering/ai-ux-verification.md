# AI + UX hardening — verified results

Every claim below is backed by an executed command in this repo. Nothing here
was inferred from reading code.

## AI actually answers with a real model

Configuration proven in this environment (Development, loopback only):

- Ollama 0.40.18 at `http://127.0.0.1:11434`; model `qwen2.5:1.5b` (Q4_K_M).
- API env: `Ai:Provider=ollama`, `Ai:OllamaModel=qwen2.5:1.5b`,
  `Ai:ProviderTimeoutSeconds=45`.
- Measured on the GTX 1650: **345 prompt tok/s, 73 tok/s generation** (the 3B
  variant does not fit the 4 GiB card and falls back to ~0.9 tok/s — unusable,
  which is why 1.5b is the documented local choice).

### The defect that made AI look broken

`CopilotService` treated a **successful** composition as a budget denial: the
branch for `composed.Text != null` wrote `budgetDenyReason` instead of
`answer = composed.Text; engine = Engine()`. Every real model answer was
discarded and the deterministic draft was shown, with the audit row marked
"denied". Merged shape from two workstreams had inverted the contract.

Fixed: success assigns the model text and the honest engine record; the
fallback branch only adds the visible `limit.provider` notice.

Second real defect: the "must have sources" guard rejected legitimate meta
answers (capabilities/navigation) and honest "nothing recorded" answers with
`ai-ungrounded-answer`. Now: the model composes only when at least one
verified, permission-filtered **source** exists and the intent is not meta;
everything else is the deterministic, already-grounded draft. The UI no longer
mislabels those valid answers as "No grounded answer".

### Proof

- `tests/DentalLab.UnitTests/CopilotToolGroundingTests.cs` — navigation answers
  carry safe `/org/...` sources; capability listings are meta (no sources).
- `tests/DentalLab.IntegrationTests/CopilotReliabilityTests.cs` — 7/7 pass at the
  real HTTP boundary: provider down → 503, timeout → 504, budget → 429 (provider
  never called), rate limit → typed 429, knowledge empty → 404, capability →
  200 deterministic without a provider call, case-grounded question → model
  wording + real sources + `engine.provider = openai-compatible`.
- `frontend/e2e/ai-live.spec.ts` (opt-in `E2E_LIVE_AI=1`) — against the running
  app + real Ollama: grounded case question returns
  `engine.provider = ollama`, `engine.model` contains `qwen2.5`, non-empty
  sources, non-template answer (42 s end-to-end); meta question stays
  deterministic; and the Copilot **UI** shows the live model and a real answer
  with no false "ungrounded" banner (screenshot `screenshots/strict/live-ai-ui.png`).

## UX: whole app swept, strictly

`frontend/e2e/sweep-{auth,cases,ops,admin}.spec.ts` — **192/192 pass** on
desktop-1280, fa + en, against a real backend and isolated DB. Each route
asserts: no console errors, no raw i18n keys, fa is RTL, page not blank.

Real fixes made from sweep evidence:

| Finding | Fix |
|---|---|
| `/automations` help text contained raw `automation.approve-gate` / `ai.approve-actions` in all four locales | Rewritten in human language (fa/en/ar/de) |
| `/subscription` for an unprovisioned org fired four subresource calls that all 404'd | Dependent reads wait for the tenant (`useApi` path becomes null); the pre-provisioning empty state is unchanged |
| Mobile drawer groups are collapsible, so the shell spec's ">10 links" assumption was wrong | Spec expands each group and then validates every rendered label |
| Mobile has no sidebar by design | 403 spec asserts bottom-nav chrome on mobile, sidebar on desktop |
| Fake-id detail routes echoed one 404 per subresource | Documented as evidence via an explicit `allowNotFound` flag; every other console error still fails the gate |
| `/roles` and `/partners` print literal scope identifiers | Documented product decision: admins copy the exact string; only that token shape is allowed there |

## Gate results

```
dotnet build DentalLab.slnx -v q -m:1        → 0 errors, 209 warnings (pre-existing)
dotnet test tests/DentalLab.UnitTests        → 797 passed / 0 failed
integration (copilot + task invariants)      → 9 passed / 0 failed
npm run verify (frontend)                    → encoding, i18n (4968 keys ×4),
                                               permissions (140 ×4), tsc: clean
playwright sweep (4 specs, desktop)          → 192 passed / 0 failed
playwright shell-hardening (desktop+mobile)  → 15 passed / 0 failed
playwright strict-pass (desktop+mobile)      → 7 + 2 passed
playwright ai-live (opt-in, real Ollama)     → 3 passed
```

## Honest limits

- The live-AI spec needs a local Ollama; CI runs it only with `E2E_LIVE_AI=1`.
- Ollama runs a loopback model only — no external provider is enabled, so the
  external-consent path remains code-verified, not exercised against a cloud.
- Sweep visited detail routes with a nonexistent id (not seeded records), so a
  record-populated detail page is covered by the journey specs instead.

## Installed-build verification (1.1.7)

Everything below ran against the installer's own output at
`%LOCALAPPDATA%\Programs\DentalLabOS`, Production profile, port 5199, database
upgraded in place from 1.1.6 (M136 to M137).

| Probe | Command | Result |
| --- | --- | --- |
| Install / upgrade | `Morvariz-Setup-1.1.7.exe /VERYSILENT` over 1.1.6 | exit 0, PostInstall 0, data preserved |
| Version + schema | `Invoke-RestMethod /api/v1/info` + SQL | `1.1.7+1d7eccd`, `M137_Licensing` |
| Licence surface | `GET /api/v1/license/status` | 200 (unmanaged org = writable, no row) |
| API journey | `node tools/journey-probe.mjs` | 52 steps, 0 failures |
| Installed UI | `playwright.installed.config.ts e2e/installed-ui.spec.ts` | 5 passed, 1 skipped (mobile project) |
| Installed journeys | `e2e/installed-deep.spec.ts` | 4 passed: wizard create, submit+accept, 60 routes x 4 locales, dialog focus |
| Live model | copilot ask on a case | `engine=ollama/qwen2.5:1.5b`, 4 sources, Persian answer |

### Defects found by these probes and fixed

- Case header printed the raw `case.created` action; activity labels now use the
  shared four-locale map (commit `403de05`).
- Five surfaces (CAD/CAM, presentation, job pack, review room, workflow) kept
  their own action switch with a raw-code fallback; `case.task-created` leaked
  into Persian UI. All now fall back to the shared map, and the audit map gained
  the missing `reassigned` verb (`717bf4a`).
- The assets type filter listed MIME strings, including a 70-character OpenXML
  type, in every locale. It now reads `DOCX - Document` using the localized
  kind labels.
- Intake cleared itself after a successful submit with no confirmation, so a new
  case looked lost. The success line now names the number and links to the
  record (parallel commit `7899938`), and the installed probe asserts it.

### Measured reliability gap (fixed in `1d7eccd`)

The model server is a separate process. During this session it died and the
copilot returned `503 ai-provider-unavailable` - correct fail-closed behaviour,
but AI stayed off until restarted by hand. `Start-DentalLab.ps1` now starts the
runtime when it is installed and the port is idle, and the local-AI setup is
documented in `docs/operations/local-setup.md`. A machine without the runtime
still gets the typed error, never a fabricated answer.
