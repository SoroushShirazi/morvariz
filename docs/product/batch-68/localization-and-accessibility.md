# Localization and Accessibility

## Locales (FA/EN/AR/DE, RTL/LTR)
- 44 new keys ×4 locales verified present (4 occurrences each): bell/center/recent/empty/
  mark actions/unread badge/open-record/unavailable/filter states/read-state/5 categories/
  10 event titles + 10 event hints + unknown fallback.
- Structured templates (no stored language): `eventCopy()` maps type → localized title/hint;
  unknown types render `notifTitleUnknown` + raw type in muted text (debugging aid, never crash).
- Timestamps via `formatDateTime` (locale-aware); unread badge via `tx()` plural-safe template.
- RTL proven by mocked browser test (fa inbox: `html[dir=rtl]`, Persian heading, Persian
  empty/error/retry strings, RTL layout).

## Accessibility
- Bell: labeled trigger (`{n} unread` / `Notifications`), `aria-haspopup/expanded` popover,
  Escape + outside-pointer close, focus return on close, 40px+ targets, badge `aria-hidden`
  (count duplicated in the label, not color-only).
- Inbox: labeled filters, `aria-expanded` rows, `aria-pressed`-style read pills are text
  (`Read` pill + explicit Mark buttons — no color-only semantics), `role=status` for
  unavailable records, `role=alert` errors with retry, skeleton/empty states with text.
- Keyboard: all actions are native buttons/links/selects; popover items reachable by Tab.

## Preferences (limitation, documented honestly)
No notification mute-preferences were added: no backend preference store exists, and a
device-local mute would silently break server paging honesty. Category + read-state filters
cover the need; muting is a documented non-goal for this batch.
