# Desktop Sidebar UX Specification (Batch107)

- Placement: logical flow — `aside` first in flex row, `border-e`; LTR renders left, RTL renders right. Width `272px` expanded (`w-[272px]`), `76px` rail; `transition-[width]` only (no transform on links — jitter guard).
- Brand header: badge + app name + workspace caption; collapse chevron at inline-end, mirrored in RTL (`rtl:rotate-180`).
- Dedicated nav search (`role=searchbox`, `t.navSearch`) BELOW brand, distinct from global Ctrl+K palette (both kept; palette button retained under the search).
- Pinned section (`t.navPinned`, max 6, star toggle per row, `aria-pressed`) above groups; hidden in rail.
- Groups: heading button (`aria-expanded`, chevron mirrors in RTL) + flat link list. Active link: `is-active` + accent-soft fill + bold + `aria-current="page"` (NavLink) + 3px inline-start rail.
- Footer: avatar initial + org name + role + sign-out; sticky bottom, nav list scrolls.
- Collapsed rail: icons only, `title` + `aria-label`, active rail preserved, footer collapses to avatar + icon sign-out.
- Tablet (768–1280): rail is breakpoint-forced (`!wideScreen`); expand/search dead-ends hidden (`canExpand=false`); topbar hamburger opens the drawer.
