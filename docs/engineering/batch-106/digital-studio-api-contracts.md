# Digital Studio API Contracts (Batch106 — new + existing, verified)

NEW: `POST /cases/{id}/attachments/{assetId}/role` + `SetLinkRoleRequest{role?}` (perm `assets.upload`; 200/404/422; no body on success). CHANGED (additive): `GET /cases/{id}/attachments` items gain nullable `role` (verified all 3 frontend consumers + 2 backend test sites updated; mocked specs unaffected — additive field). UNCHANGED: upload/download/delete/attach/detach, measurements CRUD, notes, handoffs, preflight. No EF entities on the wire; no filesystem internals exposed; blind-404 preserved.
