# File Upload & Viewer Review (Batch103)

Selection → type/size pre-check (UX only; backend authoritative) → sequential POST (one file per request; no invented progress) → error slot per file → refresh → preview (FilePreviewDialog) / download naming preserved. Object URLs revoked (Studio export + previews). Permission-aware (case/asset ownership; portal own-scope). Formats: allowlist-driven (image/pdf/stl/obj/ply/zip/txt); no invented formats; 3D validation = renders + measurement metadata, never claimed as format certification. No private-URL exposure (same-origin `/api` only).
