# Encoding policy

**Every text file in this repository is UTF-8, without a BOM.**

This is not cosmetic. The Persian UI once shipped completely broken because
`frontend/src/i18n/strings.ts` had been saved as UTF-8 bytes that were then
decoded as Windows-1252 and written back as UTF-8. The result was valid UTF-8,
so TypeScript, Vite, ESLint and the i18n key-parity check all stayed green while
every Persian letter rendered as Latin-1 gibberish.

## Rules

| Area | Rule |
| --- | --- |
| All text files | valid UTF-8, no replacement characters (`U+FFFD`) |
| `frontend/**` | UTF-8 **without** BOM |
| Backend, migrations, `dotnet ef` output | UTF-8; a BOM is tolerated (the tool writes one) |
| Binary assets | declared `binary` in `.gitattributes` (no text conversion) |
| Line endings | LF in the repository, handled by `core.autocrlf` / `.gitattributes` |

## Enforcement

```powershell
cd frontend
npm run check:encoding   # fails on invalid UTF-8, BOM in frontend/, mojibake, empty dictionaries
npm run verify           # encoding + i18n key parity + typecheck
```

`npm run build` runs `check:encoding` first, so a corrupted dictionary can never
reach a production bundle.

`npm run fix:encoding` strips BOMs from `frontend/**` (content is unchanged).

## Recovering a corrupted dictionary

The damage is a reversible byte round-trip **only** when the original bytes were
UTF-8 decoded as Windows-1252:

```powershell
cd frontend
node scripts/fix-mojibake.mjs src/i18n/strings.ts
npm run check:encoding
npm run check:i18n
```

The repair refuses to write when the result is not valid UTF-8 or loses Persian
content. If bytes were already replaced with `U+FFFD`, the original characters
are gone; restore from Git history instead.

## Editor setup

`.editorconfig` at the repository root sets `charset = utf-8`. Visual Studio,
VS Code, JetBrains IDEs and most editors honor it. In VS Code:

```json
{ "files.encoding": "utf8", "files.autoGuessEncoding": false }
```

`files.autoGuessEncoding` is the usual culprit: it "helpfully" re-decodes a
UTF-8 file containing Persian as Windows-1252, and the next save writes the
damage to disk.
