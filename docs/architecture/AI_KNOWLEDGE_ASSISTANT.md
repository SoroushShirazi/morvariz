# Phase 27 — AI Knowledge Assistant

## 1. Scope and boundaries

The Knowledge Assistant is a read-only knowledge-discovery layer over the
existing Phase 24 document-intelligence corpus and the controlled
technical-document registry. It does **not** create a second document
repository, conversation engine, ingestion pipeline, or Copilot.

- **Copilot (Phase 21)** remains the single conversational/orchestration surface.
  Phase 27 registers one typed tool with the existing registry.
- **Document Intelligence (Phase 24)** remains the source of extracted page
  blocks, processing runs, verification records, relationships, and asset
  versioning. Phase 27 reads those rows through a bounded store query.
- **Knowledge Management (Batch85)** remains the owner of document identity,
  revisions, steps, links, review, approval, release, supersession, and audit.
- **Phase 27** owns retrieval, evidence selection, answer status, citation
  resolution, conflict presentation, and answer feedback.

No clinical decision, manufacturing approval, source verification, hold
release, NCR closure, or source mutation is performed.

## 2. AI truthfulness

This deployment has **no configured generative model, embedding model, vector
store, OCR service, or external network AI provider**.

| Capability | Status |
|---|---|
| Deterministic keyword retrieval | Implemented |
| Exact phrase/identifier preservation | Implemented |
| Page/section/revision-aware evidence | Implemented where MP24 extracted it |
| Controlled-document step evidence | Implemented |
| Citation resolution with authorization recheck | Implemented |
| Revision comparison | Implemented via MP24 text comparer |
| Semantic/vector search | **Unavailable** (no embedding provider) |
| Generative answer synthesis | **Unavailable** (no model provider) |
| Claim-to-evidence entailment scoring | **Unavailable** |
| Trained model confidence | **Not produced** |

The answer is a structured evidence response, not generated prose. The
frontend labels the method and states “No generative model”.

## 3. Trust and source states

Two source families are returned:

1. **Extracted documents** (`documents.DocumentProfiles`) — MP24.
   - Verified only when `VerificationState = HumanVerified` and not superseded.
   - `IsSuperseded`, processing state, declared revision, content hash, page and
     section are preserved.
   - Verification confirms document identity/content per MP24; it is not
     clinical or manufacturing approval.
2. **Controlled documents** (`knowledge.TechDocuments` / `TechDocRevisions`).
   - Verified only when the current revision is `Verified` **and** the document
     is `Approved` or `Released`.
   - Restricted documents remain invisible without `knowledge.manage`,
     `knowledge.verify`, or `knowledge.approve`.
   - Only the current revision is used for answering; revision comparison is a
     separate explicit operation.

Unverified sources are shown only as unverified evidence. `VerifiedOnly`
removes them; if no verified source remains, the answer is `insufficient`.

## 4. Retrieval pipeline

1. Require `knowledge.read`.
2. Validate query length (2–500) and source kind
   (`all | document | controlled-document`).
3. Extract up to 8 distinct terms. Command words in English/Persian/Arabic/
   German are removed as complete tokens; identifiers such as `ZR-100` are
   preserved.
4. For extracted documents:
   - with `assets.read` + `assets.download`: query current-run text blocks per
     term, tenant-scoped, pinned to `DocumentProfile.CurrentRunId`, joining the
     live asset;
   - with `assets.read` only: use MP24 metadata search and withhold snippets;
   - without `assets.read`: document sources are omitted.
5. For controlled documents: search current-revision step text per term, then
   title matches. Non-current revisions are excluded from answering.
6. Rank by number of matched terms, exact phrase, verification, title match,
   then title. Ranking is not authority.
7. Group search hits by source; cap at 20. Answer evidence is capped at 6.
8. Build answer status, conflicts, limitations and related sources.

### Answer status

| Status | Meaning |
|---|---|
`grounded` | At least one verified, non-superseded excerpt; no partial/unverified evidence.
`partial` | Verified evidence plus unverified, superseded or partially extracted evidence.
`unverified-only` | All matching evidence is unverified/superseded.
`insufficient` | No authorized evidence excerpt; no answer is invented.
`content-permission-required` | Matching document metadata exists but snippets need `assets.download`.

## 5. Citations

Stable formats:

- `doc:{documentId:N}:{blockId:N}` — exact current-run text block.
- `doc:{documentId:N}` — document metadata only.
- `tdoc:{docId:N}:{revisionId:N}:{stepId:N}` — controlled-document step.
- `tdoc:{docId:N}:{revisionId:N}` — controlled-document revision metadata.

Resolution rechecks authorization on every request:

- document: `knowledge.read` (citation) + `assets.read`; excerpt additionally
  requires `assets.download`; asset must exist, belong to the same organization,
  and the block must belong to the profile’s current run;
- controlled document: `knowledge.read`; restricted visibility is rechecked;
  revision and step must belong to that document.

Cross-tenant and revoked sources return `available=false` without content.
Invalid citations are rejected as validation errors. No URL is constructed from
untrusted text; routes are server-generated.

## 6. Conflicts and revisions

Deterministic conflict signals only:

- `declared-revision-difference` — same normalized document number appears with
  multiple declared revisions;
- `same-revision-different-content` — same document number + declared revision
  but different content hashes;
- `mixed-verification` — verified and unverified excerpts both match.

No “newest wins”, manufacturer hierarchy, or numeric-value winner is invented.
Numeric comparisons across sources are not automated; the responsible human
must verify applicability.

Revision comparison delegates to the existing MP24
`DocumentIntelligenceService.CompareAsync` (textual line diff + field/hash
differences) and discloses that extraction noise is not a verified technical
change.

## 7. Permissions and tenant isolation

- Endpoint authorization: `perm:knowledge.read`.
- Required for document sources: `assets.read`; snippets: `assets.download`.
- Restricted controlled documents: `knowledge.manage` / `knowledge.verify` /
  `knowledge.approve` (same rule as existing Knowledge Management).
- Every store query pins `OrgId`; EF global filters remain in place.
- No client-supplied organization id is trusted by the service; the route org
  must equal the membership context.
- Feedback is stored under the authenticated org/membership; input cannot
  select another membership.
- Audit records metadata only (term count, status, evidence/conflict counts,
  duration); no document text or prompts.

## 8. Data model

Additive migration `M102_KnowledgeAssistant`:

`knowledge.KnowledgeAnswerFeedbacks`

| Column | Meaning |
|---|---|
| FeedbackId | PK |
| OrgId | Tenant |
| MembershipId | Author |
| QueryText | Bounded copy of the question (≤500) |
| AnswerStatus | One of the five contract statuses |
| Category | Helpful/NotHelpful/MissingSource/OutdatedSource/IncorrectCitation/PossibleConflict/MisleadingSummary |
| Comment | ≤1000, optional |
| CitationIdsJson | Snapshot of up to 10 citation ids |
| CreatedAtUtc | UTC |
| RowVersion | Concurrency token |

Indexes: `(OrgId, CreatedAtUtc)` and `(OrgId, MembershipId, CreatedAtUtc)`.

Feedback never changes source verification, citations, or model state; there is
no training pipeline.

## 9. API

All routes require authentication and `knowledge.read`.

| Method | Route | Purpose |
|---|---|---|
| GET | `/api/v1/orgs/{orgId}/knowledge-assistant/capabilities` | Engine/method/limitations |
| POST | `.../knowledge-assistant/search` | Authorized source search |
| POST | `.../knowledge-assistant/ask` | Evidence answer |
| GET | `.../knowledge-assistant/citations/{citationId}` | Authorized citation resolution |
| POST | `.../knowledge-assistant/compare` | MP24 revision comparison |
| POST | `.../knowledge-assistant/feedback` | Persist answer feedback |

Search/ask body: `{ query, sourceKind, verifiedOnly, manufacturerId, productId }`.
Compare body: `{ leftDocumentId, rightDocumentId }`.
Feedback body: `{ query, answerStatus, category, comment, citationIds }`.

## 10. Copilot integration

`CopilotKnowledgeAssistantTool` registers intent
`copilot-knowledge-assistant` with permission `knowledge.read`. Routing is
explicit and runs before generic document discovery when the question asks what
a source states (`according to`, `what does … state`, `citation`, `source says`,
Persian/Arabic/German equivalents). The tool uses the same authorized service
and returns only bounded facts/sources; there is no direct SQL, filesystem,
network, or mutation tool.

## 11. Frontend

Route: `/org/:orgId/knowledge-assistant`.

The workspace provides question/search composer, source-kind/verification/
manufacturer/product filters, grouped source results, status-labelled evidence,
citation resolution, conflicts, related sources, revision comparison, feedback,
empty/error/loading states, mobile layout and RTL. It uses the existing design
system and localization dictionary. No control is decorative.

## 12. Known limitations

- No semantic/vector retrieval or embeddings.
- No generative model; answers are verbatim evidence excerpts.
- No automatic claim entailment; citations are provenance-validated, not
  semantically verified.
- Only current controlled-document revisions answer questions; historical
  revision text is reachable through existing document detail/compare flows.
- Manufacturer/product filters apply only to explicitly linked extracted
  documents; free-text names and controlled documents are not filtered.
- Page metadata exists only where MP24 extraction provided it.
- Tables are extracted as line/table-row text; cell structure may be partial.
- No persisted conversation history exists in this deployment; feedback is the
  persisted user signal. The Copilot remains session-only.
- No OCR: scanned documents without a text layer are unsupported.
- Source verification/approval remains a human action in existing workflows.
