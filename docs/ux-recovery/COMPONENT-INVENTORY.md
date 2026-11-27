# Component inventory

| Component | Owner | Props contract | Notes for this cycle |
| --- | --- | --- | --- |
| Page | ui.tsx | title, eyebrow?, description?, actions?, children | Used by all 7 new pages |
| Section | ui.tsx | title, hint?, action?, anchor? | One per concern per page |
| Pill | ui.tsx | tone, children | Status + kind chips |
| StatusText | ui.tsx | code | Server enum → localized |
| Button | ui.tsx | children, onClick, type?, disabled?, form? | Primary only; no className |
| SecondaryButton | ui.tsx | native button props | Secondary + danger-adjacent |
| Dialog | ui.tsx | title, onClose, wide?, children | Conditional-mount; no `open` |
| Field/TextInput/Select/TextArea | ui.tsx | native + label wrapper | Validated forms |
| SegmentedControl | ui.tsx | label, options, value, onChange | Buckets use plain buttons (multi-option tablist overkill) |
| Pager | ui.tsx | page, pages, size, prev/next labels, handlers | Adopted by lists |
| Empty/Skeleton/ErrorBox/Loading | ui.tsx | children/error/onRetry | Every new surface |
| Timeline | ui.tsx | items{key,title,meta?,tone?} | Instance history |
| useApi/useMutation | useApi.ts/ui.tsx | path / run(action, refresh?) | Only data pattern |
| Popover/PopoverItem | ui.tsx | label, icon / selected, onSelect | Role-context selector |
| CommandPalette | layout.tsx | dests, labels, commands | Unchanged; global search is a page |
| NotificationBell | layout.tsx | onAction? | Unchanged |
| ShellControls/TopBar/SidebarBody | layout.tsx | extended with optional membershipId/roles | Role-context lives here |

No new shared components were created; no competing systems introduced.
