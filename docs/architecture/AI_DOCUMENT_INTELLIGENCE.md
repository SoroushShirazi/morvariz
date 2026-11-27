# AI Document Intelligence

Status: **implemented with known limitations** (MP24). The capability is an
additive, provenance-preserving document layer over the existing `DigitalAsset`
storage, asset version chain, case attachments, Knowledge Platform and durable
job queue. It does not create a second file repository, a second knowledge
repository, a second search platform, or a second chat interface.

## Engine truth

| Question | Answer |
|---|---|
| Is an LLM used? | **No.** No provider, model, credential, or network call. |
| Is OCR used? | **No.** Image/scanned-only documents are stored and previewable but explicitly `Unsupported` (`ocr-unavailable`). |
| Are embeddings or semantic search used? | **No.** Search is SQL keyword search over metadata and the current run's extracted text. |
| Are classifications AI-generated? | **No.** Strong-phrase deterministic rules only; the result stays `Proposed` until human confirmation. |
| Is a document verified because it was uploaded? | **No.** Verification is an explicit `knowledge.verify` human action pinned to the exact asset hash. |
| Is the latest revision inferred from upload order? | **No.** Only declared revision + explicit verification are shown; the UI/API states the official latest revision cannot be proven. |
| Can a later processing run overwrite human corrections? | **No.** A decided field is never re-proposed or overwritten. |
| Is a removed/archived file deleted by document intelligence? | **No.** Document rows never own or delete original bytes. |

## Reuse map (verified in source)

| Existing capability | Reused for | Not duplicated |
|---|---|---|
| `Domain.Files.DigitalAsset` + `IFileStore` | original bytes, SHA-256, tenant-keyed storage key, soft delete | document tables never store bytes or paths |
| `DigitalAsset.SupersedesAssetId` / `Version` | asset version chain and supersession | no second version counter |
| `DigitalAssetService` | upload, authorization, download, org checks | no second upload path |
| `CaseAssetLink` | explicit case relationship | no second case-document table |
| `TechDocument` / `TechDocRevision` / `TechDocLink` | knowledge revision identity and target links | no second manufacturer/product catalog |
| `Manufacturer` / `KnowledgeProduct` | exact-name / exact-code relationship candidates | no second product directory |
| `IJobQueue` / `JobRunner` | asynchronous `document.process` jobs | no second queue |
| `IAuditWriter` / outbox | document audit events | no second audit log |
| `PermissionCatalog` | `assets.read/upload/download`, `knowledge.manage/verify` | no new permission strings |
| `ICopilotTool` / `CopilotToolRegistry` | `CopilotDocumentsTool` | no second chat interface |
| `LocalFileStore` MIME allowlist + sniffing | PDF/TXT/DOCX/image/CAD acceptance | no bypass of file validation |

## Persisted model (additive `documents` schema)

| Table | Responsibility | Source or derived |
|---|---|---|
| `DocumentProfiles` | logical document identity per asset version, lifecycle, classification, declared revision, current run, quality summary | derived view; original identity remains `AssetId` |
| `DocumentProcessingRuns` | append-only run history (asset hash, method, engine/version, policy, result, error category) | derived |
| `DocumentTextBlocks` | page-aware extracted text for one run (`PageNumber`, `Ordinal`, section) | derived |
| `DocumentMetadataCandidates` | field candidates with original text, source line, page, method and review status | derived; never authoritative until human decision |
| `DocumentRelationships` | explicit/candidate/confirmed relationships with basis and evidence page | derived + explicit DB links |
| `DocumentVerifications` | human decision pinned to exact asset + hash + declared revision | human record |
| `DocumentClassificationReviews` | append-only classification history | human record |
| `DocumentQualityChecks` | technical checks per run (`PASS/WARNING/ERROR/NEEDS_REVIEW/NOT_SUPPORTED/NOT_ASSESSED`) | derived |

Migration: `20261108125901_M99_DocumentIntelligence` (additive only; no historical
migration was edited). Every table carries `OrgId`; all eight entities have a
fail-closed EF tenant filter. The store also pins `OrgId` explicitly
(`IgnoreQueryFilters` + predicate), so a missing ambient scope cannot return
cross-tenant rows.

## Processing pipeline

1. Upload streams through `DigitalAssetService` → `IFileStore` (allowlist, size,
   signature sniff, SHA-256, tenant key). The original is never rewritten.
2. A `DocumentProfile` is created and an idempotent job
   `document.process:{documentId}:{hash}:{attempt}` is enqueued.
3. `DocumentProcessingJobHandler` opens an explicit tenant scope and calls
   `DocumentProcessingService`; the queue's retry/dead-letter semantics are reused.
4. `CompositeDocumentParser` (Infrastructure) performs bounded local extraction:
   - **PDF**: PdfPig `ContentOrderTextExtractor`, per-page text, 300-page and
     500k-character bounds, encrypted/malformed handling, no-text-layer detection.
   - **DOCX**: `System.IO.Compression` + hardened XML reader (DTD prohibited,
     entity expansion disabled, 2k entries / 64 MiB expansion / 20 MiB XML limits),
     paragraphs, headings and table rows.
   - **TXT**: UTF-8/BOM-aware, bounded, key/value lines preserved separately so
     metadata provenance does not depend on paragraph merging.
   - **Image / ZIP / CAD**: explicit unsupported result; no fake OCR.
5. Blocks and candidates are persisted. Classification only fills an unclassified
   or deterministic slot; a human classification is never overwritten.
6. Metadata candidates are extracted by explicit regex rules. Dates are normalized
   only for unambiguous ISO forms; ambiguous dates keep the original and a null
   normalized value.
7. Exact manufacturer-name and product-code/name matches become **Proposed**
   relationships. Case links, Knowledge revision links and TechDoc targets are
   recorded as **explicit database** relationships.
8. Quality checks and a deterministic extractive summary are stored. The summary
   is labeled `extractive-first-blocks-v1`, never "AI summary".
9. Supersession is read from the existing asset chain; the newest upload is not
   labeled the official latest revision.

## Format capability matrix (executed)

| Format | Accepted | Format validation | Preview | Text extraction | OCR | Metadata fields | Table extraction | Keyword index |
|---|---|---|---|---|---|---|---|---|
| PDF (text layer) | yes | `%PDF` sniff + PdfPig parse | existing authorized PDF viewer | yes, per page (`pdf-text-v1`) | no | yes | no (approximate text only) | yes |
| PDF (encrypted) | yes | parse rejected | yes (if viewer supports) | no (`password-protected`) | no | no | no | no |
| PDF (scanned only) | yes | parse detects no text layer | yes | no (`no-text-layer`) | **no** | no | no | no |
| TXT / UTF-8 | yes | no-NUL sniff | text via extracted panel | yes (`text-utf8-v1`) | no | yes | n/a | yes |
| DOCX | yes | ZIP/OPC signature + bounded XML | download only | yes (`docx-text-v1`) | no | yes | rows only (approximate) | yes |
| PNG / JPEG | yes | signature sniff | existing image viewer | no | **no** | file metadata only | no | no |
| ZIP | yes | ZIP signature | download only | no | no | no | no | no |
| STL/OBJ/PLY/GLB | yes | structural sniff | existing 3D studio | no (not a document) | no | no | no | no |
| XLSX / PPTX / TIFF / Office legacy | no | n/a | n/a | no | no | no | no | no |

`application/vnd.openxmlformats-officedocument.wordprocessingml.document` was added
to the existing allowlist with the same ZIP signature check used for
`application/zip`. No other content type was widened.

## Classification and review

- Families/subtypes come from the existing domain vocabulary (enums in
  `Domain.Documents`), not free text. Unknown is explicit.
- Rules require strong phrases ("instructions for use", "safety data sheet",
  "calibration certificate", …) or exact source metadata. A generic word never
  classifies a document.
- Every candidate records `Method`, `SourceKind`, `OriginalValue`,
  `NormalizedValue` (nullable), `SourceText` and `PageNumber`.
- Human decisions (Accept/Correct/Reject) are append-only in effect: the decided
  candidate and its review metadata remain, and a later run skips that field.
- Classification review is separate from field review and from source
  verification. Each has its own endpoint and permission.
- A human classification closes the matching open family/subtype proposal so the
  evidence panel does not keep showing a decision that was already made.

## Version intelligence

Four distinct concepts are stored/displayed separately:

- **Asset version** — `DigitalAsset.Version` + `SupersedesAssetId` (existing).
- **Declared document revision** — text declared by the source (`Revision: 3`).
- **Processing version** — run `Method` + `Engine` + `EngineVersion` + policy
  version (`mp24-policy-1`).
- **Human verification** — an exact asset/hash snapshot.

Conflict detection (surfaced, never auto-resolved):

- same document number with different declared revisions
  (`declared-revision-conflict`);
- same declared revision with different content hashes
  (`same-revision-different-content`).

Comparison is deterministic block/line LCS (`block-line-lcs-v1`); above 1,200
lines it degrades to a bounded set diff (`block-set-diff-v1`) and says so. Results
are transient (`persisted: false`) and the UI labels them as a review, not an
approved report. Metadata differences (declared revision, document number,
family, subtype, hash) are shown separately.

## Search and retrieval

- Engine: the application database (SQL Server) — no external search service.
- Metadata search: title, filename, document number, manufacturer name, product name.
- Content search: `DocumentTextBlocks` restricted to `profile.CurrentRunId`, so a
  stale run never reappears.
- Ranking is explicit: exact identifier/title > title > document number > entity >
  filename > content. Verification/recency do not automatically outrank source
  identity.
- Snippets and page references require `assets.download`. A member with only
  `assets.read` gets metadata-only matching and no excerpt.
- No semantic search, embeddings, vector index or cross-document synthesis exists.

## Security and privacy

| Boundary | Implementation | Evidence |
|---|---|---|
| Org isolation | `OrgId` on every table + EF filter + explicit store predicate | integration tenant test; direct DB count with tenant B = 0 |
| Original file access | existing `assets.download` + org + soft-delete check | cross-tenant download 404 |
| Extracted text | requires `assets.download`; omitted from detail otherwise | restricted-context integration test; E2E UI note |
| Search snippets | only when `assets.download`; content matches skipped otherwise | restricted-context search test |
| Relationships to other modules | target permission checked; restricted Knowledge documents hidden | service code + target-existence check |
| Prompt injection | extracted text is data; no tool/action is derived from it; typed Copilot tool only | injection unit + integration + E2E |
| Parser safety | allowlist/sniff, bounded pages/chars/entries/expansion, DTD prohibited, no archive extraction | parser code + malformed/unsupported tests |
| External transmission | none; no provider configured, no network parser | no SDK/HTTP in pipeline |
| Audit | upload/register/queue/process/classify/review/verify/compare events, metadata only | `IAuditWriter` calls |

No malware scanner exists in this deployment. The documentation and API do not
claim malware scanning.

## Copilot boundary

`CopilotDocumentsTool` is registered in the existing typed `ICopilotTool` registry.
It requires `assets.read`, calls only `DocumentIntelligenceService`, returns at most
8 facts/sources, and adds the limitations "keyword-indexed text; no OCR, semantic
index or external model; candidates are not verified knowledge". There is no second
chat UI, no model call, and no unrestricted document storage access.

## Evidence

- Backend unit: `tests/DentalLab.UnitTests/DocumentIntelligenceRulesTests.cs`.
- Backend integration: `tests/DentalLab.IntegrationTests/DocumentIntelligenceTests.cs`
  (11 tests: PDF provenance/search, DOCX, unsupported image + original download,
  cross-tenant blindness, download-permission search, human-correction preservation,
  verification pinning, prompt injection, revision conflicts, Copilot, suspended org).
- E2E: `frontend/e2e/mp24-evidence.spec.ts`.
- Screenshots: `docs/evidence/documents/` (19 images; see its README).
- Migration: `src/DentalLab.Infrastructure/Persistence/Migrations/20261108125901_M99_DocumentIntelligence.cs`.

## Verification results

| Gate | Command | Result |
|---|---|---|
| Backend unit | `dotnet test tests/DentalLab.UnitTests/DentalLab.UnitTests.csproj --nologo -v q` | **367 passed**, 0 failed |
| Architecture | `dotnet test tests/DentalLab.ArchitectureTests/DentalLab.ArchitectureTests.csproj --nologo -v q` | **10 passed**, 0 failed |
| Integration | `dotnet test tests/DentalLab.IntegrationTests/DentalLab.IntegrationTests.csproj --nologo -v q` | **654 passed**, 0 failed (isolated `DentalLabOs_Test`; 11 MP24 tests) |
| Frontend typecheck | `npx tsc --noEmit` | clean |
| Frontend unit | `npm run test:unit` | **27 passed** |
| i18n parity | `node scripts/check-i18n.mjs` | **3,935 keys × 4 locales**, 0 problems |
| Frontend build | `npm run build` | succeeded (`DocumentIntelligence-CDxDTjeF`-family lazy chunk) |
| E2E | `npx playwright test e2e/mp24-evidence.spec.ts --project=desktop-1280` | **1 passed**; 19 screenshots |

No MP24 test was skipped. The E2E spec uses only the isolated Test database
(`DentalLabOs_Test`) and a real local file root.

## Known limitations

1. **No OCR.** Scanned/image-only documents are unsupported for text; the original
   remains stored, previewable and downloadable.
2. **No semantic search or embeddings.** Keyword search only.
3. **No XLSX/PPTX/TIFF/Office-legacy parsing.** No dependency was added without a
   verified need.
4. **PDF/DOCX table structure is approximate.** Table rows are preserved only where
   the format exposes them; cell/merged-cell semantics are not claimed.
5. **No page coordinates.** No bounding boxes or region highlights are invented;
   navigation is page-level only.
6. **No official latest-revision proof.** Declared revision and human verification
   are the only revision signals.
7. **No provider privacy path.** No external AI transmission exists to review.
8. **No malware scanner / legal retention claim.** These remain platform-level gaps,
   not document-intelligence claims.
9. **Bounded analysis.** PDF 300 pages/500k chars; DOCX 2k entries/64 MiB expansion;
   comparison 1,200 positional lines. Limits are disclosed in results.
