# Visual Evidence (MP08)

`docs/product/intelligent-notification-center/evidence/` — real app, Test stack, seeded orgs, 1440×900 unless noted. All inspected: unread = bold + accent border + dot + non-color pill text; RTL mirrored; native focus; `role=status` announcements; no decorative animation (reduced-motion respected); touch targets ≥44px.

| File | Route / setup | Proves |
|---|---|---|
| `notif-bell-en.png` | `/home`, EN, tech with 2 unread | Desktop TopBar bell with count badge + accessible "N unread notifications" |
| `notif-preview-en.png` | same, bell open | Popover: 2 real assignment rows (localized title + `Case · Nov 6, 2026, 2:13 AM`), View all |
| `notif-center-en.png` | `/notifications`, EN | Full center: filters + saved views + mark-all + channel honesty block, TODAY group, "Action required" pill, per-row checkbox, canonical Open link |
| `notif-bulk-en.png` | same, select-all + mark-selected | Bulk toolbar with selected count + "N succeeded" per-record result after real PATCH execution |
| `notif-center-de.png` | `/notifications`, DE | "Mitteilungszentrale", "Handlung erforderlich", Gregorian `06.11.2026`, saved views without clipped compounds |
| `notif-empty-de.png` | same + `?read=unread` + mark-all | DE honest unread-empty state |
| `notif-empty-nomatch-en.png` | `?category=workforce` on empty org | Honest no-match state with reset affordance |
| `notif-error-en.png` | provider aborted | ErrorBox + retry, no stale data shown |
| `notif-mobile-fa.png` | 390px, FA, tech | Mobile header bell present, filters stack, `dir=rtl`, Latin inputs LTR-isolated |
| `notif-center-ar.png` | `/notifications`, AR | "مركز الإشعارات", RTL layout, channel block, honest empty; date inputs LTR-isolated |

Not captured (deliberately): email/SMS/push delivery (no provider — channel block states in-app-only); archive/delete UI (no backend state — would be fake); action-confirmation dialogs (no destructive notification actions exist); per-record deep links for non-case resources (no record routes — module homes linked instead).
