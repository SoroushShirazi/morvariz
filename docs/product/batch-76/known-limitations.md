# Batch76 — Known Limitations

1. Reports numeric tables kept scrollable (deliberate; dense content).
2. Desktop-only TopBar search stays 36px (pointer context; documented).
3. Palette nested scrollers unchanged (usable; structural rework deferred).
4. No orthographic camera (would be a new projection system).
5. No orientation cube (active-preset indicator instead).
6. No transform Z-roll/scale, no camera sync in compare split, no NURBS —
   existing scope preserved, not implied.
7. Atlas/UV mapping, texture support: unchanged (never claimed).
8. Multi-viewport compare = 3 RAF loops while open (documented cost).
9. Frame-rate/memory numbers not measured (structural work only).
10. No physical-device testing (emulation only).
11. Mobile-390 coverage limited to new specs (full gate desktop-only in this batch).
12. No new unit-test runner (repo has none; browser-level proofs used).
13. Pre-existing untracked `AddNotificationCenter` migration untouched.
