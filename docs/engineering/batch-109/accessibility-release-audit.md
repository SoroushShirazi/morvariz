# Accessibility Release Audit (Batch109)

Landmarks (aside/nav/main/dialog), `aria-current`, `aria-expanded`, named icon buttons, 44px+ targets, focus-visible outlines, Escape/scroll-lock/focus-restore in drawers, form labels, `role=status`/`alert` on async states, reduced-motion kill-switch + route-motion gate. Keyboard: all nav + tabs + dialogs operable; Studio Escape-cancels armed tools; measurement inputs are native inputs.

Known limits (P2, documented): Studio canvas interactions are pointer-first (keyboard equivalents for 3D picking are Post-V1); search result lists lack arrow-key roving (Tab works); data-dense tables rely on scroll regions with sticky headers where provided. No blocking a11y defects found in V1 flows.
