# Navigation Accessibility Audit (Batch107)

- Landmarks: `aside` + `nav[aria-label=primary]` + `role=dialog aria-modal` drawer.
- `aria-current="page"` on active links (NavLink; mocked spec asserts).
- Group toggles: `aria-expanded` + named `aria-label` (expand/collapse + group title).
- Collapse control, pin toggles (`aria-pressed`), search (`role=searchbox` + label) all named.
- Drawer: autofocus close button, Escape, backdrop, scroll lock, focus restore to opener (More/menu tracked).
- Keyboard: all rows are real links/buttons; 44px+ targets; visible focus via accent outline.
- Reduced motion: global transition kill + route-motion `reduceMotion` gate respected (drawer motion remains — short, opacity/x only).
- Contrast: side ink on navy surfaces unchanged from approved shell tokens.
- Gap: search result list lacks arrow-key roving (Tab works); recorded in remaining issues.
