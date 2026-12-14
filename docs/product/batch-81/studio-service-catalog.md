# Batch81 — Studio Service Catalog (condensed)

## StudioService (`Application/Studio`, ports: IStudioStore-ish via Cases/Files)

| Method | R/W | Perms | Org/case scope | Writes |
|---|---|---|---|---|
| ListAsync | R | design.read | case blind-404; asset must belong to case | none |
| CreateAsync | W | design.upload + suspended guard | same + finite/±1e6 coords, label rules, server-computed distance, degenerate 422 | measurement row + history + audit |
| RenameAsync | W | design.upload + suspended guard | Get+CaseId match (blind 404) | update + history + audit; 409 on concurrency |
| DeleteAsync | W | design.upload + suspended guard | same | delete + history + audit; bytes untouched |

Callers: StudioEndpoints only. No other producers. No consumers besides
Studio page + case detail measurement displays.

## DigitalAssetService (files used by Studio)

Upload (sniff/allowlist/version-chain/sanitize), ListForCase, Get,
Download (stream, no public URL), Delete (bytes-first, idempotent),
Attach/Detach (idempotent-safe, history). All org/case-scoped with
blind 404s; suspended blocks writes only. Callers: AssetEndpoints,
PortalEndpoints (clinic-scoped wrappers), CaseDetail/Assets/Studio
frontends.

## CaseNoteService (review substrate)

Create (Message/Decision/Approval + optional replyTo + optional
case-linked attachmentAssetId), List. Append-only; no edit/delete
endpoints exist. Callers: CaseDetail notes, Studio review notes.

## Dependency map (Studio page)

`Studio.tsx` → `ModelViewport` (props only) → three.js; `studio/`
pure modules (formats, meshAnalysis, alignment); API: cases,
attachments, files/content, measurements, notes, members, inventory
read-only filters. No service-to-service calls from the frontend.
Backend: Studio ↔ Cases (case existence) + Files (asset links);
no Equipment/Procurement coupling (verified absent, by design).
