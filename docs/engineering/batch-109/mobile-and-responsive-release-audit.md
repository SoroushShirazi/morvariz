# Mobile & Responsive Release Audit (Batch109)

Viewports evidenced: 1440 desktop (EN+FA), 834 tablet (rail+hamburger+drawer), 390 mobile (EN+FA home/drawer/bottom-nav + FA tech). Studio on mobile: viewer + case context + review operate; heavy authoring panels remain desktop-comfortable (no fake mobile CAD; no blocked modal either — tools simply need the width).

Tables use `.table-scroll` regions; forms stack; dialogs/drawers are viewport-safe; touch targets ≥44px; safe-area insets on bottom nav; scroll-lock + focus restore verified in drawer specs. No horizontal overflow in any evidence shot. No critical action hidden behind chrome (Studio primary actions all reachable at 1440 and usable at 834; at 390 the scene explorer stacks above the viewport — verified pattern from responsive shell specs).
