# Feature 43 — UI/UX Verification

## Surface

`/org/{orgId}/enterprise` — the existing Enterprise center, extended with:

1. **Branch-scope context** — a pill in the page header: "Branch scope" for
   scoped members (data limited to their branch) vs "Organization-wide (all
   branches)". Never color-only; text states the scope.
2. **Branch transfers tab** — pending inbox: case id, From → To branch, reason,
   requested time, status pill; actions **Accept and move** and **Decline**
   (reason dialog, min length, cancel). The Pending hint states the case does
   not move until accepted. Empty state: "No transfers are awaiting receipt."
3. **Cross-branch capacity tab** — date window (from/to + Apply), per-branch
   rows with active cases, active workcells and scheduled allocations;
   `No capacity` pill when both are zero; a note states "no targets or
   rankings" and the as-of time.
4. **Finance tab** — existing per-branch slices plus a **Consolidated branch
   statements** block: per-branch invoiced/paid/outstanding/invoice count,
   currency-separated organization totals, a truncation note when the read is
   capped, and the as-of timestamp.

## Verified workflows (browser, real backend)

- Overview renders seeded branch rows + the org-wide scope pill.
- Transfers: a real Pending A→B transfer is visible with its reason; accepting
  removes it from the inbox and moves the case (verified end-to-end with the
  integration test's data model).
- Capacity renders real branch rows (active cases, workcell count, allocations).
- Consolidated statements render real invoice/payment numbers with org totals.
- Persian RTL: transfers tab renders the translated title/content (screenshot).
- Tablet 768 and mobile 390 captures of the same page.

## Screenshots (genuine Playwright captures, asserted state before each shot)

`evidence/`:
- `enterprise-overview-en.png` — scope pill + branch rows.
- `enterprise-transfers-en.png` — pending transfer with actions.
- `enterprise-capacity-en.png` — per-branch capacity rows.
- `enterprise-finance-en.png` — consolidated statements + org total.
- `enterprise-transfers-fa.png` — Persian RTL transfers.
- `enterprise-tablet-en.png` — 768 px.
- `enterprise-mobile-en.png` — 390 px.

## Accessibility & responsive

Semantic buttons with `aria-pressed` for tabs, labeled date inputs, reason
dialog matches the shared accessible pattern, tabular numerals (`tnum`) for
counts/money, min 44 px touch targets, text-based scope indication (not color),
RTL handled by the shared shell.

## Known visual issues

None blocking. The Enterprise center keeps its existing information density;
the new tabs follow the established SecondaryButton tab pattern.
