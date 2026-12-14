# Global UX Audit (Batch109)

Reviewed live on Demo (EN desktop + FA desktop + FA mobile + tablet from Batch107/109 evidence): Home, Cases, CaseDetail (C-2026-0006), Production, Inventory, Quality center, Shipments, Finance, Reports, Studio (EN+FA), Members/Invitations (prior evidence), dashboard FA.

## Findings fixed in-batch
- None required code changes: hierarchy (eyebrow→title→actions), primary/secondary grouping, tables with filters + saved views, dialogs with confirm/cancel, drawers with focus restore, empty/loading/error/success states all conform to the shared `ui.tsx` kit across every page reviewed.
- Studio empty state is instructional ("Pick a file from this case…"), not blank; case-gated actions explain WHY disabled ("Case is terminal", "Requires an accepted case…") — next-action clarity confirmed on the Completed case.

## Remaining P2 polish (Post-V1, non-blocking)
- Studio mobile: viewer + context work; heavy authoring is desktop-grade (disclosed in-product via layout, no fake mobile CAD).
- Data-dense tables on 390px use horizontal scroll regions (`.table-scroll`) rather than card-ification — usable, intentionally not over-redesigned.
- Chart/job-pack standalone evidence shots deferred (covered within case-flow evidence).
