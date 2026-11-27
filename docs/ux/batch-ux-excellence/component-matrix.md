# Component Consistency Matrix

| Component | Contract | Usage | Verdict |
|---|---|---|---|
| Button / SecondaryButton | 44px min, busy-disabled, variants | Universal; correct | KEEP |
| TextInput / Select / Field | 44px inputs, label-above, error-adjacent | Universal; native `<select>` in CatalogItemDetail/Pricing/ClinicOverrides/Portal status — same styling class, functional | KEEP (unified styling confirmed; full swap deferred, no behavior gap) |
| SegmentedControl | roving tabindex, arrows/Home/End, RTL-aware | Cases filters, Queue tabs; ADOPTED by Login method switch this batch | KEEP, now canonical |
| Dialog / ConfirmDialog / ReasonDialog | focus trap, initial/restore focus, Escape | Destructive/notes flows | KEEP |
| Popover + PopoverItem | trigger restore, Escape | Command palette, menus | KEEP |
| ErrorBox / Empty / Skeleton / Field | role=status/alert, retry hooks | Universal per-section pattern | KEEP |
| Pill + StatusText | tone + code-mapped label (safe in native `<option>`) | Statuses everywhere | KEEP |
| Page / Section | title/eyebrow/description/actions | All pages | KEEP |
| Loading | Skeleton(3) alias | Route fallbacks | KEEP |

No duplicate component systems. No new components introduced. Login now consumes SegmentedControl instead of a hand-rolled tablist (one fewer pattern).
