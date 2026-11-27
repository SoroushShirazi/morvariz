# Phase 27 — AI Knowledge Assistant evidence

Runtime evidence was captured against an isolated API built from this worktree
and the dedicated database `DentalLabOs_Test_Mp26` (M102). The fixture creates a
new organization through the real API and adds:

- a synthetic verified PDF (`zirconia-ifu-r3.pdf`) with page 1 text, declared
  revision 3, manufacturer/product text, a sintering statement and a warning;
- a synthetic unverified PDF (`zirconia-ifu-r4.pdf`) with the same document
  number, declared revision 4 and a conflicting value;
- an approved/released controlled procedure with two verified steps.

No real patient, clinic, manufacturer or company document is used.

## Screenshots

11 genuine runtime screenshots are stored in this directory.

| File | Shows |
|---|---|
| `ka-overview-en.png` | Workspace, read-only notice, search scope, source/answer regions |
| `ka-nav-en.png` | Knowledge & integrations navigation entry |
| `ka-search-en.png` | Authorized source results with status, revision, page, excerpt, citation |
| `ka-answer-en.png` | Partial-support status, evidence cards, limitations |
| `ka-evidence-en.png` | Full evidence list with controlled-document and PDF sources |
| `ka-citation-en.png` | Citation resolution rechecked server-side |
| `ka-compare-en.png` | Textual revision comparison, added/removed/unchanged and field/hash differences |
| `ka-feedback-en.png` | Persisted answer feedback |
| `ka-insufficient-en.png` | Honest no-evidence state (no invented answer) |
| `ka-mobile-en.png` | Mobile layout at 390×844 |
| `ka-rtl-fa.png` | Persian RTL layout |

## Commands and results

| Command | Result |
|---|---|
| `dotnet build DentalLab.slnx --nologo -v q` | Build succeeded, 0 errors |
| Unit tests | **383 passed**, 0 failed, 0 skipped |
| Architecture tests | **10 passed**, 0 failed |
| Full integration suite on `DentalLabOs_Test_Mp26` | **673 passed**, 0 failed, 0 skipped |
| Phase 27 integration tests | **6 passed** |
| `npx tsc --noEmit` | No errors |
| `node scripts/check-i18n.mjs` | 4,329 base keys + assistant keys × 4 locales, 0 problems |
| Frontend unit tests | **27 passed** |
| Frontend production build | Success (pre-existing chunk-size warning only) |
| MP27 Playwright E2E | **1 passed**, 0 failed, 25.3s |

## Isolated E2E

Both servers must be started from this worktree:

```powershell
# API
$env:ASPNETCORE_ENVIRONMENT='Development'
$env:ConnectionStrings__Default='Server=localhost;Database=DentalLabOs_Test_Mp26;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;'
dotnet run --no-build --project src/DentalLab.Api --urls http://127.0.0.1:5311

# Web (separate shell)
$env:E2E_API_URL='http://127.0.0.1:5311/api/v1'
$env:E2E_WEB_PORT='5312'
npx vite --strictPort

# Test
$env:E2E_API_URL='http://127.0.0.1:5311/api/v1'
$env:E2E_WEB_URL='http://127.0.0.1:5312'
$env:E2E_DB_NAME='DentalLabOs_Test_Mp26'
npx playwright test e2e/mp27-evidence.spec.ts --project=desktop-1280
```

The spec refuses to run without explicit `E2E_API_URL`/`E2E_DB_NAME` and refuses
a database name that does not contain `test`. It creates data through the API,
waits for real document processing, verifies the PDF through the existing
verification endpoint, asks a real question, resolves a real citation, saves
feedback, compares two real revisions, exercises the insufficient-evidence
state, and captures mobile/RTL screenshots.

## Database isolation

M102 was applied only with an explicit connection:

```powershell
dotnet ef database update --project src/DentalLab.Infrastructure `
  --startup-project src/DentalLab.Api --context OperationsDbContext `
  --connection "Server=localhost;Database=DentalLabOs_Test_Mp26;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;"
```

`DentalLabOs_Dev` was not migrated or written to by these tests. The migration is
additive (`knowledge.KnowledgeAnswerFeedbacks`) and does not alter existing
knowledge/document tables.

## Integration tests verify

1. verified PDF text returns `grounded` evidence with declared revision, page,
   excerpt and a resolvable `doc:` citation;
2. `VerifiedOnly` excludes unverified documents; without it the status is
   `unverified-only`, never approved guidance;
3. cross-tenant search/ask/citation returns no content; feedback is org-scoped
   and does not change the document verification state;
4. approved/released controlled-document steps return verified `tdoc:`
   evidence with revision identity;
5. conflicting revisions and mixed verification are surfaced without choosing a
   value; a prompt-injection line in an unverified document does not become a
   verified statement;
6. the Copilot routes a source-state question to the knowledge assistant tool
   and returns bounded evidence sources.

## Honest limitations

- No generative model, embeddings, vector store, OCR or external AI provider.
- Answers are deterministic evidence excerpts; no generated summary.
- No automatic claim-to-evidence entailment; provenance is validated, not
  semantic implication.
- Keyword retrieval only; not semantic search.
- Page metadata exists only where MP24 extracted it; tables may be line-based.
- Only current controlled-document revisions answer questions.
- Manufacturer/product filters apply only to explicitly linked extracted
  documents; free-text names and controlled documents are not filtered.
- No persisted conversation history exists; feedback is persisted, sessions are
  not. No training occurs from feedback.
- The Development database and unrelated services were not modified.

Full design: `docs/architecture/AI_KNOWLEDGE_ASSISTANT.md`.
