# 3D Geometry and Parser Security Review

Classification: VERIFIED | INFORMATIONAL

Server side (authoritative): NO mesh parsing server-side — `StudioService` stores only validated points (`IsFinite`, `|p|<=1e6`, label ≤80, server-recomputed `Distance()`, distinct-points, concurrency mapping). Store is thin (`IgnoreQueryFilters+Where(OrgId)`). No STL/OBJ/PLY/GLB parser, no `Process` isolation need, no worker to exhaust, no unit reinterpretation (measurements are explicit points; geometry semantics unchanged by this batch).

Client side (rendering only): three.js `STL|OBJ|PLY|GLTFLoader` (`Studio.tsx:184-237`, `formats.ts`, `ModelViewport.tsx`); malformed files fail in the user's own browser context (no server impact). Sniff gates what reaches the client (binary STL exact `len==84+50*facets`, `facets<=10M`; ASCII `solid…facet` head; OBJ `v /f ` window; PLY header window; GLB `glTF/v2/len==file.len` + size cap).

INFORMATIONAL residual risks (accepted, documented): no client parse timeout/size pre-check beyond the 200MB server cap; no WebGL resource tracking (obsolete resources rely on three.js disposal); cross-origin model loading not applicable (same-origin bundle, no remote fetch of models). Any future server-side mesh analysis must add: facet caps, non-finite rejection, integer-overflow-safe allocation, streaming + timeouts, cancellable workers, version-pinned inputs — as a new milestone, not this batch.
