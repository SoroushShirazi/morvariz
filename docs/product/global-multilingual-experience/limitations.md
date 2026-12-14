# Known Limitations (MP06)

Backend user-facing text: FluentValidation messages, domain `Errors.*` details, email/SMS bodies, PDF labels/money/dates remain English (stable `code` + localized Problem `title` is the contract; clients must never parse English text). No `.resx`/RequestLocalization — by design, frontend-owned display + stable codes.
Content: lesson bodies EN with honest badge; AR/DE bodies untranslated; manufacturer TechDocuments keep original wording + provenance (never overwritten).
Calendars: ar forced Gregorian (business policy; Hijri explicitly out). Time zone is a separate display pref, never inferred from language; org `timeZone` free-text field not wired to display prefs (documented gap).
Search: server `q` params pass through unchanged; no transliteration/normalization layer (byte-faithful exact matching kept for identifiers; documented in MP03).
Currency: no conversion by language; no Intl currency formatting (keeps `{amount} {CODE}` spreadsheet-safe); localized numeric input parsing not implemented (server validates canonicals).
Fonts: no new downloads; date-picker native inputs (no custom Jalali picker — native inputs render per browser locale).
