# Batch76 — Mobile Route Coverage Matrix (A1)

Legend: O = fully mobile-optimized · R = responsive (usable) · P = partially
responsive (known issue, documented) · N = not verified on mobile this batch.
Desktop behavior unchanged everywhere (full suite green).

| # | Route | Class | Notes |
|---|---|---|---|
| 1 | Landing `/` | R | Existing 320–1440 overflow specs; no Batch76 change. |
| 2 | Login/Register/Password/Confirm | R | Single-column centered cards; shell.spec 320–1280. |
| 3 | Dashboard (Home) | R | Existing responsive grids; no new defects found. |
| 4 | Cases | O | 1-col line editor (Batch76); cards; URL filters; Apply in reach. |
| 5 | Case 360° (`cases/:id`) | P | Scroll-fade nav (Batch76); dense sections scroll; detail drawers unchanged. |
| 6 | Case submission (wizard) | R | 1-col steps on phones (Batch76 fix is the line editor). |
| 7 | Production | O | Aligned `md` stage picker + queue; 44px kind filter. |
| 8 | Task details (queue links) | R | Card rows; anchor deep-links into CaseDetail (unchanged). |
| 9 | Workbench | R | Card queues verified in mocked suite (existing). |
| 10 | Notifications | R | Expandable card rows verified (existing). |
| 11 | Finance + ledger | R | Cards + bounded tables; CSV export reachable. |
| 12 | Invoice detail drawer | N | Drawer pattern shared with verified drawers; not separately driven. |
| 13 | Procurement | N | Uses shared Section/dialog/table patterns; no table-scroll audit flag. |
| 14 | Inventory | O | Balances dual-mode cards (Batch76); forms stack. |
| 15 | Quality (Home QC) | R | Home sections stack; QC record verified mocked (Batch72). |
| 16 | Design approvals | R | CaseDetail section; approve/reject buttons 44px (shared). |
| 17 | Support Desk | R | Cards + stacked filters; dashboard counts link. |
| 18 | Clinics / Clinic 360° | R | Cards + timeline verified (Batch72 mocked). |
| 19 | Portal (`/portal/*`) | R | 2-col stats (Batch76); cards; note form single-column. |
| 20 | Asset Library | R | Grid + list toggle; preview/download mocked-verified. |
| 21 | Upload/preview | R | Drag-drop + picker; mobile file input native. |
| 22 | 3D Studio | O | Tools drawer, scrollable toolbar, active preset, fullscreen, touch mapping, focus ring; canvas verified at 390 (mocked). |
| 23 | Equipment | O | Filters stack; pills wrap; queue/schedule single-col; verified 390 real. |
| 24 | Maintenance (in Equipment) | O | Queue/schedule/docs sections verified mocked + real. |
| 25 | Governance/Overview | R | Dual-mode tables verified (existing specs). |
| 26 | Members | R | Dual-mode verified (existing + Batch72 mock). |
| 27 | Roles/permissions | P | Matrix kept desktop-dense w/ horizontal scroll; expand on phones is future work (documented, not broken). |
| 28 | Invitations | R | Cards verified mocked (existing). |
| 29 | Leave approvals | R | Stacked form + list (existing). |
| 30 | Audit Explorer | R | Date/actor/kind/id filters wrap; table scrolls (dense forensic table, deliberate). |
| 31 | Org settings/account | R | Single-column forms verified (existing). |
| 32 | Search/Command palette | O | Bottom-sheet on mobile; equipment group; Ctrl+K + Escape verified mocked. |
| 33 | Release/Ops | N | Read-only status pages; shared patterns; not driven. |

Count for the "20 improvements" target uses only O rows with Batch76 changes
plus the 15 Pillar-B items; R rows are reused-verified, not counted.
