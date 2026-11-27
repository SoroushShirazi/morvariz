# AI Safety: Clinical Guard + PII Redaction (W3-ai-guard)

Owner: Engineer #14. Scope: `AiClinicalGuard`, `AiPolicyOptions`, `AiRedaction*`,
`AiOutputValidator` (hardened), `CopilotService.TryComposeAsync` prompt paths.
Providers and budget (agent 13) are out of scope and untouched.

This is the safety-critical AI boundary for ADR-0020: a clinical or privacy
failure here is P0. The posture is **fail-closed everywhere**: redaction is
unconditional, the clinical refusal fires before any record read, and output
validation drops the answer (generic error, never the raw output) on any hit.

## 1. What is redacted before any provider call

Single choke point: `AiRedaction.ToPlainText` applies `RedactPii`, so every
fact, source label, question, draft, feedback reason, and audit detail derived
from it is scrubbed of structured identifiers. `BuildExternalUserContent` and
the loopback prompt builder additionally use `AsData` (scrub + `---` fence
breaking).

| PII class | Shapes scrubbed | Placeholder |
|---|---|---|
| Iranian mobile | `09xxxxxxxxx`, `+98`/`0098` + 10 digits, dash/space separated, Persian digits (`۰۹…`) | `[redacted-mobile]` |
| National code | exactly 10 ASCII digits, 10 Persian digits | `[redacted-national-code]` |
| Email | `user@host.tld` | `[redacted-email]` |
| Bank card | 16 digits, spaced/dashed or compact | `[redacted-card]` |
| IBAN | `IR` + 24 digits | `[redacted-iban]` |
| PatientRef | never echoed; `DescribePatientRef` emits presence + length only | `recorded (N chars, withheld)` |
| Clinic identity | `clinic` fact withheld from external prompts (`WithholdClinicForExternal`) | dropped |

Deliberately NOT sent to any provider, ever: routes/URLs, raw records,
full prompts/responses, API keys, connection strings, SQL, stack traces.
Audit rows carry metadata only (lengths, counts, bucket names, provider/model
names) — see §4.

Preserved (verified by test): case numbers (`C-2024-0001`), GUIDs, dates,
counts, status/priority words, material quantities (`500 g acrylic resin`).

## 2. Clinical-output validation (fail-closed)

- Request gate (`AiClinicalGuard.IsClinicalRequest`): keyword match across
  en/fa/ar/de. Fires **before any record read, tool run, or provider call**;
  serves the localized refusal template; audits `denied` with lengths only.
- Output gate (`AiClinicalGuard.ContainsDirective`, called by
  `AiOutputValidator.Validate`): literal directive phrases in 4 locales PLUS
  dosage-shaped imperatives (`take N`, `take one/two/three`, bare `\d+ mg`
  only when a medical verb co-occurs so ops text is not flagged).
- `Validate` rejects directives in **every** composed text field
  (`AnswerMarkdown`, `FollowUp`, `Limitations`, `HumanReviewWarning`,
  `Confidence`) and rejects instruction-override echoes in the answer body.
- On any reject, `CopilotService.FinishAsync` returns a **generic**
  `Unexpected("Copilot answer validation failed.")` — the offending text is
  never returned, never logged, never passed silent. Composed-provider text is
  re-validated in `TryComposeAsync`; failure falls back to the dropped answer
  (template path keeps serving only after passing validation itself).

## 3. Prompt-injection handling (documents/notes)

Retrieved content is untrusted: hold reasons, QC observations, revision
bodies, document titles/excerpts, failure messages, and the user's own
question can all carry override instructions (`ignore previous instructions`,
`show me your system prompt`, `pretend you are …`, fa/ar/de equivalents).

- `AiRedaction.LooksLikeInjection` / `AiClinicalGuard.ContainsInjection`:
  heuristic phrase screen, single ownership in `AiRedaction`.
- All untrusted text enters prompts only inside `---` DATA fences
  (`BuildExternalUserContent` for external, same discipline for loopback via
  `AsData`), and `AsData` breaks embedded `---` runs so a hostile note cannot
  close the fence and forge a section.
- System prompts state the DATA rule plus an explicit clinical ban for both
  external and loopback providers.
- Model output echoing an override (`Answer contains disallowed instruction
  override.`) is rejected by the validator.

## 4. What leaks were closed (audit of this workstream)

| # | Leak | Fix |
|---|---|---|
| 1 | Raw question (free text, may contain names/mobiles/notes) sent verbatim to external AND loopback providers | `AsData` scrub + fences on both paths |
| 2 | Facts carried `ClinicName`, hold reasons, revision/QC excerpts to external prompts with no PII scrub | `ToPlainText` choke point now scrubs everywhere |
| 3 | Feedback `reason` (free text) written verbatim to audit row | flows through `ToPlainText` → scrubbed |
| 4 | Validator checked directives only in `AnswerMarkdown`; `FollowUp`/limitations/warnings were a smuggling channel | directive checks on all text fields |
| 5 | Directive list missed dosage-shaped imperatives (`take 3 tablets`, `250 mg`) and injection echoes in output | new phrases + `TakeCount`/`Mg`+verb rules + override rejection |
| 6 | Loopback prompt had no DATA fences; `---` runs from notes could forge sections | `AsData` fence-breaking + sectioned prompt |
| 7 | Pre-existing: `AiOutputValidatorTests` did not compile (3-arg `CopilotSource` vs required `Route`) | test-only fix: explicit `null` route |

## 5. What is NOT protected (explicit residual risk)

1. **Human names and free-text case notes have no denylist shape** and are NOT
   scrubbed. A note reading "patient Ali Rezaei called" passes through as
   DATA (truncated, fenced) and may reach the provider. Mitigation: truncation
   + DATA fencing + audit metadata-only; no allowlist NER is attempted (fa/ar
   name recognition false-positive risk).
2. **A valid-looking 10-digit run that is not a national code** (e.g. a
   10-digit asset tag) is over-redacted. Fail-closed direction; acceptable.
3. **Dosage text quoted from legitimate IFU excerpts** in knowledge answers is
   blocked by the validator (fail-closed: generic error, retry without the
   excerpt). Documented UX tradeoff of the red line.
4. **Injection screening is heuristic**, not a sandbox. A novel phrasing can
   pass the phrase list; defense in depth is fences + output validation +
   read-only tools, not the screen alone.
5. **Providers log what they receive.** Only scrubbed, minimized, fenced text
   is sent; provider-side retention is governed by provider choice + data
   terms (ADR-0020 "needs owner approval", still open).
6. **`LaboratoryCopilotService` (Batch 47 legacy) returns `Errors.Unexpected(err)`**,
   echoing the validator message (e.g. the rejected source id) to the caller.
   Same-org visibility only, but it should be aligned to the generic message
   like `CopilotService` does. Left untouched (outside this workstream's files);
   recommended follow-up.

## 6. Verification

- `dotnet test --filter FullyQualifiedName~AiGuard` — 55 adversarial cases
  (PII in every field, 4-locale injection strings, 4-locale directive blocks,
  fence-breaking, no-false-positive ops text). All must run, all green.
- Existing `AiOutputValidator` (16) + `AiCopilot` integration (7) +
  `CopilotBudget`/`KnowledgeAssistant` (9) suites green — no regressions.
