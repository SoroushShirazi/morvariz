# RTL/LTR (MP02)

All new UI inherits the shell's logical-property system: Recent section (start-aligned rail, mirrored), clear button (inline-end), Account workspace/org sections (standard flow), Home strip (flex-wrap, FwdArrow mirrors — verify in FA shot). New strings in all 4 locales (fa/en/ar/de) with native phrasing. No hardcoded strings; `t[key]` label lookups reuse the existing Dict. German long labels fit (selects wrap naturally). No new directional icons (reuse of existing set).
