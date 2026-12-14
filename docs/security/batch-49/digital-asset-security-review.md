# Digital Asset, Upload, and File-Processing Security Review

Classification: VERIFIED | POTENTIAL (AV scanner — decision-gated)

Lifecycle verified stage-by-stage (`DigitalAssetService` + `LocalFileStore` + endpoints):

1. Request: auth + `assets.upload` (staff) or `portal.read` + own-clinic scope (portal); suspended-org writes blocked.
2. Validation: allowlist (9 types) BEFORE bytes land; empty/size (`MaxBytes` streaming 80KB loop, over-cap → temp deleted + 422); SHA256 while writing; magic-signature sniff AFTER close, BEFORE atomic `File.Move` (mismatch → temp deleted + 422). Spoof proven rejected (`DentistPortalTests` junk-PNG 422; `SecurityAssuranceTests` staff spoof 422).
3. Storage: key NEVER user-controlled (`{tenant:N}/{yyyyMM}/{guid:N}{ext-from-contenttype}`); `TryResolve` rejects `..`/rooted/cross-tenant prefix + `GetFullPath`-under-root; traversal filename sanitized (`FileNameSanitizer`: strips dirs/control chars, trunc 180; proven `../../evil.png` → safe stored name).
4. Metadata: SHA256 duplicate → 409 (orphan bytes deleted); successor-exists → conflict; `Version=(superseded?.Version??0)+1`; immutable version chain for comparison/approval binding.
5. Background: no asset background processing exists (no parser worker to exhaust).
6. Preview/render: server renders nothing except invoice PDF (local SkiaSharp, no user fonts); 3D parsing is client-side three.js (see §9).
7. Download: `assets.download` + org + `IsDeleted` blind-404 + case-attachment link check; portal adds own-case scope; `Results.Stream(enableRangeProcessing:false)` attachment disposition; no public URLs; storage keys + uploader identity never exposed to portal (tests assert absence).
8. Versioning: `supersedesAssetId` explicit; new version never auto-attaches; pin/approval binds exact `AssetId+Version`.
9. Deletion: bytes first, then soft-delete SQL (never dangling pointers); no hard-delete path.

POTENTIAL (P2, DECISION REQUIRED): no antivirus/malware scan — allowlist + sniffing only (acknowledged in QA audit). Scanner must tie verdict to exact asset version/checksum and define quarantine behavior; needs Product + infra approval. No quarantine behavior claimed.
Do NOT assume MIME validation alone suffices — it doesn't; the sniff + caps + isolation above are the actual controls.
