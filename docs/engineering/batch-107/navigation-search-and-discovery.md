# Navigation Search & Discovery (Batch107)

Separate from global record search (Ctrl+K palette — preserved, untouched).

- Scope: module names only — translated `labels[key]` + raw key substring, case-insensitive.
- UI: dedicated `role=searchbox` input in sidebar + drawer top; results replace the group tree, each hit shows label + group context line.
- Keyboard: type to filter, `Escape` clears + blurs (restores tree), `Enter` follows the first hit implicitly via normal link focus/Tab; arrow-key roving not added (links remain Tab-reachable — documented limitation, see remaining issues).
- Empty state: `t.navNoResults` with `role=status`.
- i18n: `navSearch` + `navNoResults` in fa/en/ar/de.
- Evidence: `desktop-en-search.png`, `mobile-en-drawer-search.png`; mocked spec asserts filtering (`case` → Cases visible, Production hidden) and Escape restore.
