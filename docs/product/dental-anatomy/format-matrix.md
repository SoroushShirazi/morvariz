# Numbering format matrix + odontogram capability matrix (MP12)

## Canonical catalog (52 positions)

FDI is stored. Universal and Palmer are derived. Wire keys are lowercase.

| FDI | Dentition | Arch | Q | Pos | Kind | Universal | Palmer |
|---|---|---|---|---|---|---|---|
| 11 | permanent | maxilla | 1 | 1 | incisor | 8 | 1┘ |
| 12 | permanent | maxilla | 1 | 2 | incisor | 7 | 2┘ |
| 13 | permanent | maxilla | 1 | 3 | canine | 6 | 3┘ |
| 14 | permanent | maxilla | 1 | 4 | premolar | 5 | 4┘ |
| 15 | permanent | maxilla | 1 | 5 | premolar | 4 | 5┘ |
| 16 | permanent | maxilla | 1 | 6 | molar | 3 | 6┘ |
| 17 | permanent | maxilla | 1 | 7 | molar | 2 | 7┘ |
| 18 | permanent | maxilla | 1 | 8 | molar | 1 | 8┘ |
| 21 | permanent | maxilla | 2 | 1 | incisor | 9 | └1 |
| 22 | permanent | maxilla | 2 | 2 | incisor | 10 | └2 |
| 23 | permanent | maxilla | 2 | 3 | canine | 11 | └3 |
| 24 | permanent | maxilla | 2 | 4 | premolar | 12 | └4 |
| 25 | permanent | maxilla | 2 | 5 | premolar | 13 | └5 |
| 26 | permanent | maxilla | 2 | 6 | molar | 14 | └6 |
| 27 | permanent | maxilla | 2 | 7 | molar | 15 | └7 |
| 28 | permanent | maxilla | 2 | 8 | molar | 16 | └8 |
| 31 | permanent | mandible | 3 | 1 | incisor | 24 | ┌1 |
| 32 | permanent | mandible | 3 | 2 | incisor | 23 | ┌2 |
| 33 | permanent | mandible | 3 | 3 | canine | 22 | ┌3 |
| 34 | permanent | mandible | 3 | 4 | premolar | 21 | ┌4 |
| 35 | permanent | mandible | 3 | 5 | premolar | 20 | ┌5 |
| 36 | permanent | mandible | 3 | 6 | molar | 19 | ┌6 |
| 37 | permanent | mandible | 3 | 7 | molar | 18 | ┌7 |
| 38 | permanent | mandible | 3 | 8 | molar | 17 | ┌8 |
| 41 | permanent | mandible | 4 | 1 | incisor | 32 | 1┐ |
| 42 | permanent | mandible | 4 | 2 | incisor | 31 | 2┐ |
| 43 | permanent | mandible | 4 | 3 | canine | 30 | 3┐ |
| 44 | permanent | mandible | 4 | 4 | premolar | 29 | 4┐ |
| 45 | permanent | mandible | 4 | 5 | premolar | 28 | 5┐ |
| 46 | permanent | mandible | 4 | 6 | molar | 27 | 6┐ |
| 47 | permanent | mandible | 4 | 7 | molar | 26 | 7┐ |
| 48 | permanent | mandible | 4 | 8 | molar | 25 | 8┐ |
| 51 | deciduous | maxilla | 5 | 1 | incisor | E | A┘ |
| 52 | deciduous | maxilla | 5 | 2 | incisor | D | B┘ |
| 53 | deciduous | maxilla | 5 | 3 | canine | C | C┘ |
| 54 | deciduous | maxilla | 5 | 4 | molar | B | D┘ |
| 55 | deciduous | maxilla | 5 | 5 | molar | A | E┘ |
| 61 | deciduous | maxilla | 6 | 1 | incisor | F | └A |
| 62 | deciduous | maxilla | 6 | 2 | incisor | G | └B |
| 63 | deciduous | maxilla | 6 | 3 | canine | H | └C |
| 64 | deciduous | maxilla | 6 | 4 | molar | I | └D |
| 65 | deciduous | maxilla | 6 | 5 | molar | J | └E |
| 71 | deciduous | mandible | 7 | 1 | incisor | O | ┌A |
| 72 | deciduous | mandible | 7 | 2 | incisor | N | ┌B |
| 73 | deciduous | mandible | 7 | 3 | canine | M | ┌C |
| 74 | deciduous | mandible | 7 | 4 | molar | L | ┌D |
| 75 | deciduous | mandible | 7 | 5 | molar | K | ┌E |
| 81 | deciduous | mandible | 8 | 1 | incisor | P | A┐ |
| 82 | deciduous | mandible | 8 | 2 | incisor | Q | B┐ |
| 83 | deciduous | mandible | 8 | 3 | canine | R | C┐ |
| 84 | deciduous | mandible | 8 | 4 | molar | S | D┐ |
| 85 | deciduous | mandible | 8 | 5 | molar | T | E┐ |

Conversions: permanent Q1 `9-n`, Q2 `8+n`, Q3 `25-n`, Q4 `33-n`; deciduous Q5 `5-off`,
Q6 `4+off`, Q7 `15-off`, Q8 `14+off` (letters A–T, case-insensitive). Palmer bracket marks
quadrant; deciduous uses A–E. `01` rejected via canonical-form check. Whitespace trimmed.

Tests: `ToothNumberingTests` 207/207 (52 canonical + 52 Universal + 52 Palmer + 52 round-trips
+ arch/kind + rejections + trim + case-insensitive + key stability).

## Odontogram capability matrix

| Capability | Desktop | Tablet | Mobile | Keyboard | Localized | Verified |
|---|---|---|---|---|---|---|
| Full chart, quadrants, patient R/L | Yes | Yes | Yes (h-scroll) | Roving + arrows/Home/End | FA/AR/DE/EN | Real E2E + evidence |
| Dentition permanent/deciduous | Yes | Yes | Yes | Tab list | Yes | Mock 3/3 + real E2E |
| Notation FDI/Universal/Palmer | Yes | Yes | Yes | Tab list | Yes | Mock + real E2E |
| Chart/table views | Yes | Yes | Yes | Yes | Yes | Mock + real E2E |
| Single-tooth select + details | Yes | Yes | Yes | Enter/Space | Yes | Real E2E 2/2 |
| Active/cancelled/empty/selected states + legend | Yes | Yes | Yes | Focus ring + pressed | Yes | Evidence (12 PNGs) |
| Unmapped warning | Yes | Yes | Yes | N/A | Yes | Integration |
| Prosthesis group verbatim (no inference) | Yes | Yes | Yes | N/A | Yes | Evidence (14+15) |
| Case files with scan roles (case-level) | Yes | Yes | Yes | N/A | Yes | Evidence (upper.stl) |
| Add-item (Draft + cases.update) + Workbench link | Yes | Yes | Yes | Yes | Yes | Real E2E |
| Deep link ?addLine=1&tooth= | Yes | Yes | Yes | N/A | N/A | Implemented (manual) |
| Multi-select / surfaces / 3D mapping | No | No | No | N/A | N/A | Explicit non-goals |
