# Backend + Database Review

## Architecture
Minimal-API host (`Program.cs`, 60+ `Map*` groups, thin handlers: Ctx→org-match→service→Results/Fail). Application
(~50 folders) + Domain (~35) + Infrastructure (EF/Files/Processing/Health/Identity/Outbox/Persistence). One
`OperationsDbContext` (~280 DbSets, fail-closed `HasQueryFilter(Org/Tenant==scope)` per root), `Identity` schema
separate; no cross-schema FKs (GUID refs checked by services — ref-check pattern). Ports (`ICaseStore/IAssetStore/…`)
+ `EfUnitOfWork` (concurrency→409, unique/deadlock→409). Validators explicit per-DTO (~210 registrations).

## Findings (from read-only audit)
1. `Paged.Of/Cap` exists but unwired (1 self-hit) — endpoints inline clamps; in-memory paging in EquipmentCenter;
   analytics 20k pulls. Action: call helper everywhere + ceilings.
2. `PortalCollabAnnotationResolveValidator` passed as DTO to `ValidationFilter` (copy-paste) — validation likely skipped.
3. Query-only lists lack `ValidationFilter` (sort/q raw; service allowlist assumed — confirm).
4. File downloads: filename from DB (sanitized at write) — confirm Content-Disposition/header-injection intent per endpoint.
5. Dense Cases↔Studio↔Comparison↔Reviews coupling; god services (Review ~2100, Commercial ~1580, Case ~1320 lines);
   duplicated guards (EnsureWritable/portal-ceiling/ToDetails); no cycles observed.
6. Owner bypass global at handler (`Has=IsOwner||Perms`); safety depends on service `RequireOperator` — correct today,
   fragile for new `/platform/*` (needs per-route test).
7. Branch service-only (no global filter) — forgetting predicate leaks cross-branch in-org.
8. Two-commit tails (asset+link then history) leave history gaps; bytes-first delete risks dangling rows on DB fail.
9. Serializable txs (inventory×5, SaaS, commercial, procurement) → 409s with no client retry; consider narrow scope +
   documented retry. Throw-vs-Result inconsistency (new throws need GlobalExceptionHandler mapping or become 500).
10. Outbox double-dispatch window (read-without-claim; tolerable iff consumers idempotent — audit/job/notification/delivery
    are; flag non-idempotent handlers); no SKIP LOCKED/single-flight except reports; 7 pollers need jitter/backoff config.
11. Validator/DTO drift (manual registration; new DTO unvalidated fail-open) — pin with test.
12. `NormalizeText` silent truncation vs hard-fail inconsistency.
13. Filestore: allowlist+size-before-commit+magic sniff (PNG/JPEG/PDF/ZIP/DOCX/STL/OBJ/PLY/GLB/3MF) + tenant keys +
    containment; no AV; config-added types bypass sniff (`_ => true`); full-mesh buffering ≤200MB/req (LOH/OOM);
    TXT sniff 12B; ZIP/3MF decompression limits in consumers; SHA verified on measure/compare not download; no retention sweeper.
14. Integrations: partner HMAC subscribe-once + rotation; webhook redacted timeline; senders fail-closed 503; SSRF on
    callback URLs unverified — confirm allowlist/egress.

## Domain/data integrity
Filtered uniques (membership active, case number, idempotency keys, active line tooth+item, handoff active, tokens,
national/mobile/email) + `RowVersion` on mutable roots; append-only audit with unique EventId + actor index (M130);
M135–M137 index hardening. Gaps: SaaS event table filters/indexes to verify; outbox/job poll columns covered — confirm
automation/report/webhook/SaaS cursors; no FKs → orphan GUIDs surface as blind 404s (recommend periodic orphan report);
Notification.SetRead RowVersion catch kept (correct); `RowVersion` absent by design on append-only rows.

## Workflows (as implemented)
Org/user/invite/roles (dentist=ceiling, owner transfer guarded, TokenVersion staleness); clinic/dentist (ToDetails with
pre-aggregated counts); case intake→submit→accept→reject→revise→draft→cancel→complete (idempotency-key+replay, snapshot
pricing, ExpectedRowVersion, immutable events, preflight+FDI chart derived); scan upload→attach(role)→measure(server
recalc+SHA+unit)→design brief/pin/revision→handoff exact-version→tasks→QC→release→finance(idempotent+invoice-touch)→
shipment→portal tracking; portal review (participation+asset-visibility gates); notifications idempotent per DedupeKey.

## Strengths / weaknesses
Strengths: per-request fresh membership/version/portal-scope; blind-404; idempotency+backstops; filtered uniques;
RowVersion+1205→409; outbox+durable jobs+dead-letter+redaction; sniff+tenant store+Kestrel alignment; append-only audit.
Weaknesses: the 14 findings above; performance/retention/poller/index follow-ups in PERFORMANCE report.

## Recommended improvements (prioritized)
P1: H1/H3 perm split + role backfill + tests; `Paged` wiring; M135–M137 apply+test; Uploads/Expensive enforcement + 429 tests.
P2: outbox claim/lease; mesh stream-parse + 503 mapping; EquipmentCenter push-down; validator-registration test; branch
helper/filter review; history single-UoW; poller jitter/backoff + index confirmation; orphan/sweeper/retention policy.
