# Feature 38 — UX-VERIFICATION.md

Verified in real Chrome (desktop 1280×800 + mobile 390×844, EN + FA).

| Check | Result |
| --- | --- |
| Wizard steps (Patient → Restorations → Files → Review) | step pills, per-step save, back navigation preserves input |
| Tooth chart | 32 permanent buttons + 51–85 details; FDI 21 selects and fills text field; `aria-pressed`; text input remains (accessible alternative) |
| Conditional implant | hidden by default for Crown; toggle shows system/component fields + scope note; values persist per unit |
| Unit instructions | per-line notes field; shown in review summary and case detail; independent per unit |
| Files | multi-upload, list with download, failed-upload error path (existing component) |
| Validation | invalid FDI blocks with per-unit error list; entered data preserved; server 422 surfaces via ErrorBox |
| Submit | real `Submitted` status, case link, duplicate warnings; retry-safe |
| History/revision | event list with actor scope, revision list with own reason, revision form gated by status; terminal lock message |
| RTL (fa) | `dir=rtl`, Persian labels, FDI codes stay LTR identifiers, timeline order oldest-first |
| Mobile 390px | no horizontal overflow (`scrollWidth-clientWidth ≤ 1`), touch targets ≥36px, dialogs fit |
| Accessibility | labeled fields, error association per unit, focusable chart buttons, status announcements via `role=status` |

Screenshots: see `screenshots/` (7 files). No mockups; all captures from the
running stack with synthetic `F38-*` data.
