# Favorites & Recents Design (Batch107)

Shipped (P2, minimal): pinned modules.

- Star toggle on every expanded-mode row (`aria-pressed`, `pinModule`/`unpinModule` labels); Pinned section above groups; max 6; deduped; removable.
- Persistence: `navPins` JSON array of module keys (never record IDs, never personal data) in user-scoped prefs; malformed JSON → `[]`, unknown keys dropped; never blocks startup.
- Cross-device: device-local by design (documented; no backend pref endpoint exists and none was created for this).
- Recents: NOT implemented — deliberately. Recent *modules* add little over pins+search, and recent *records* would risk leaking private case IDs through nav history. Documented as out of scope (see remaining issues).
