# Remaining Navigation Issues (Batch107)

1. Search lacks arrow-key roving selection (Tab + Enter work; `role=listbox`/`activedescendant` not implemented). Low priority.
2. Pins/recents are device-local (no backend pref store). By design; revisit only if a server pref endpoint appears.
3. Recent-modules section not built (see favorites-and-recents-design for rationale).
4. Rail tooltips are native `title` (no delay/styling control). Acceptable; custom tooltips deferred (focus-trap risk).
5. `overview` labeled "Governance" in EN labels map (pre-existing naming; IA group is Workspace) — cosmetic, untouched to avoid breaking tests.
6. Drawer motion ignores `prefers-reduced-motion` for x-slide (opacity still instant under global kill-switch; slide is 280ms). Minor.
7. Mobile bottom-nav second slot falls back to Cases when neither users.read nor tasks.read — permission-correct, UX-debatable.
