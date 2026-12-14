# Known Limitations (Batch 66)

1. No browser-rendered verification for any new UI (stepper, links, pills, panels, review lists) — tsc + build + class-reuse only. Same standing limitation as Batch65.
2. Lifecycle stepper derives position from status only (no event archaeology): Cancelled shows no trail (origin unknowable); revise loops (Accepted→Submitted) show the current state honestly, not the path taken.
3. Related-inventory panel shows reservations only (promised/remaining); movements history lives in the pre-existing CaseMaterialsSection; procurement has no case link in the domain model, so no case↔PO panel was built (documented, not faked).
4. Board start action covers only note-free starts; block/complete stay on the case workspace (notes required by design).
5. View-all links drop the board `kind=Rework` filter (the queue has no kind filter) — the link target is the status-filtered superset, labeled honestly.
6. Upcoming/mine case numbers fall back to short ids when the case is outside the 200-window (same convention as the board).
7. Approval reason gating is client-side convenience; the server 3–1000 rule remains authoritative (ErrorBox path kept).
8. Studio `?assetId=` ignores unknown/non-model ids (empty state, no error invented).
9. No new backend code means no new backend coverage in this batch; confidence rests on the re-run 370-suite green plus the HTTP regression tests from Batch64/65.
10. Pre-existing tree dirt (Batch47–65) preserved untouched; Batch66 net effect: 7 newly-modified tracked files (Cases, Desk, Shipments, Procurement, Production, PortalOrder, ui.tsx), 2 new i18n keys ×4, 0 `src/` lines, 12 docs. No commits/pushes; no production/pilot claims.
