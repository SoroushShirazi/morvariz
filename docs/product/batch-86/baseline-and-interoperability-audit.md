# Batch86 — Baseline & Interoperability Audit (Phase 0)

## Repository state at start

- HEAD `bacb410` (detached), 288 dirty entries (Batch84+85 work preserved).
- Only foreign `:5173` (17168, calm-wolf) listening; verified, never touched.
- No commits, pushes, resets, or destructive ops. Dev read-only always.

## Real integration inventory (source-verified, 3 parallel audits)

**Formats (actual):** browser parse STL/OBJ/PLY/GLB (+ local GLTF);
server allowlist 9 types (`FileStorageOptions`, `appsettings.json`)
with magic-byte sniffing (`SniffStl/Obj/Ply/Glb`), size cap 200MiB,
tenant-keyed keys, SHA-256. No exports, no server mesh parsing.
Provenance preserved. STL round-trip exercised in `studio.spec.ts`.

**Jobs/outbox (reuse, don't duplicate):** `IJobQueue.EnqueueAsync`
(JobType + PayloadJson + TenantId + IdempotencyKey, UQ tenant+key,
at-least-once, `IJobHandler` discovery by JobType) — the seam for any
future async connector. `Outbox*` is in-process domain events only
(`audit.recorded` sole prod event). No external publish.

**Files:** upload needs `assets.upload` + org/tenant/case checks;
download needs `assets.download`, streamed, no public URLs; blind 404s.
Portal routes separate and case-scoped.

**Network:** zero `HttpClient`/webhook/callback code in `src/`;
senders are non-outbound by design (file inbox, logging, disabled).
`integrations.read/manage/revoke`, `imports.execute` are dead-seam
permission strings (Batch49 baseline); `webhooks.manage` stays dead
(no unauthenticated callbacks by design).

**Vendors/SDKs/hardware:** zero implementation anywhere
(exocad/3Shape/DICOM/ISO18618/HL7/MQTT/firmware/telemetry: no hits).
Batch84 docs record the honest position: no schema access, no SDK,
no credentials, no hardware → all External/License required.

**Registry/equipment:** `Equipment` has no manufacturer field; links
are Guid refs (ADR-0008). Handoff `TaskId` is the existing link point
between pinned asset versions and production tasks.

## Decision (P0 first)

Vendor-neutral registry + capability-declared connectors; exactly two
connector kinds: **FileBased** (real local validation/manifests, no
external calls) and **TestAdapter** (loopback, labeled SIMULATED,
never a fake external id). Synchronous safe execution + durable
`IntegrationJob` log (idempotent submit, attempt-counted retry);
no second broker, no background scheduling, no outbound fetching,
no secret storage. CAD/CAM API, DICOM, ISO-conformance, live device
telemetry: classified Blocked with reasons, not built.
