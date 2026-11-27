# Morvariz — Word Forensics (field-text proof, corrects prior claims)

Source file: `C:\Users\sydev01\Downloads\DentalLab_OS_500_Phase_Master_Plan_FA.docx`
(58,283 bytes). Method: opened as ZIP, parsed `word/document.xml` (809,752 bytes,
UTF-8, contains Arabic-block bytes) with explicit UTF-8 end-to-end into
`docx-full2.txt` (715,692 bytes), then transliterated Persian chars to Latin
(`docx-tr.txt`, 451,900 bytes, 3,141 non-empty lines from 3,190 paragraphs).
All comparisons below are **field-text-only** (paragraph-number prefixes like
`P85` stripped before compare). A prior script compared prefixes and falsely
reported intra-group differences; that bug is corrected here.

## 1. Document structure (exact)

- `TABLES: 0`. One tracking-template Heading1 at the end
  (`Phase ID | Capability | Status | ... | Next action`) — a header row only,
  no per-phase table rows.
- 50 capability Heading1 lines: `ghablit 01` … `ghablit 50`, each followed by
  exactly one intro paragraph (the group-specific requirement).
- 510 Heading2 phase lines: `faz 001` … `faz 510`, contiguous, no gaps,
  no duplicates (script-verified: `phases with titles: 510`, `missing: none`).
- Group ranges (corrected — prior notes saying `G01=001–009` and
  `G50=490–510` were wrong):
  G01 001–010, G02 011–020, G03 021–030, G04 031–040, G05 041–050,
  G06 051–060, G07 061–070, G08 071–080, G09 081–090, G10 091–100,
  G11 101–110, G12 111–120, G13 121–130, G14 131–140, G15 141–150,
  G16 151–160, G17 161–170, G18 171–180, G19 181–190, G20 191–200,
  G21 201–210, G22 211–220, G23 221–230, G24 231–240, G25 241–250,
  G26 251–260, G27 261–270, G28 271–280, G29 281–290, G30 291–300,
  G31 301–310, G32 311–320, G33 321–330, G34 331–340, G35 341–350,
  G36 351–360, G37 361–370, G38 371–380, G39 381–390, G40 391–400,
  G41 401–410, G42 411–420, G43 421–430, G44 431–440, G45 441–450,
  G46 451–460, G47 461–470, G48 471–480, G49 481–490, G50 491–500,
  X 501–510 (independent, see §3).
- Aspect order inside every group of 10 (from Heading2 titles):
  1 requirements (`niazmndi ha v pzirsh`, R), 2 domain (`damnh v ghvanin`, D),
  3 database (`ditabis v migration`, B), 4 backend/API (A), 5 frontend/UX (F),
  6 integration (`ikparchgi`, I), 7 security (`amnit`, S),
  8 language/mobile (`zban v mvbail`, L), 9 tests (`tst v shvahd`, T),
  10 ops/release (`amliat v antshar`, O).

## 2. Template vs group-specific (field-text-only counts)

For phases 001–500 each phase carries exactly 5 labelled paragraphs:

| Field | Distinct texts | Finding |
|---|---|---|
| `jziiat mkhts ghablit` (capability-specific detail) | 1 per group (50 distinct total, each repeated 10× inside its group) | **Group-specific, aspect-independent.** E.g. G36 repeats the dispatch-lifecycle sentence in 351–360; G50 repeats the release-center sentence in 491–500. |
| `hdf` (goal) | 1 per aspect position (10 distinct total, each repeated 50× across groups) | **Pure template.** R-goal identical in 001/011/…/491; D-goal identical in 002/012/…/492; etc. |
| `khrvji` (output) | 1 per aspect position (10 distinct total, each repeated 50×) | **Pure template**, same repetition pattern as `hdf`. |
| `maiar pzirsh` (acceptance) | 1 global (same sentence in all 500 phases) | **Universal template:** real data + controlled errors/authZ + UI/API harmony + passing tests. |
| `mdrk bstn faz` (evidence to record) | 1 global (same sentence in all 500 phases) | **Universal template:** file/class/endpoint/route + migration + test names/results + review note. |

So per phase: 1 group-specific paragraph + 4 template paragraphs (2 aspect-templates
+ 2 universal templates). No phase in 001–500 carries phase-unique prose beyond
its group intro. Supplementary per-phase acceptance detail therefore lives in
this repo's `PHASE_STATUS.md` group notes + `PHASE_INVENTORY_510.md` evidence
column — **not** attributed to the Word file.

## 3. Independent phases 501–510 (no 5-field template)

Phases 501–510 have Heading2 titles + exactly one plain paragraph each (no
`hdf/jziiat/khrvji/maiar/mdrk` labels; script-verified: `501-510 with 5-field
template: 0`). They are **not** part of G50 and must be counted separately:

- 501 `mmizi deployment` — doc deployment locations incl. hosted/self-hosted/desktop.
- 502 `PWA manifest` — manifest validity + installability.
- 503 `Service worker amn` — versioned cache/update/offline, never cache private data/API.
- 504 `ghta v vsl shbkh` — retry/honest errors, no full-offline claims without sync.
- 505 `tst Android/iOS` — home-screen/login/picker/camera/touch/keyboard limits.
- 506 `antkhab Windows packaging` — installer-vs-shell trade-off record.
- 507 `build v bsth Windows` — reproducible build, version, external config, health checks.
- 508 `nsb/artgha/hzf` — clean install/upgrade/uninstall + data/migration/recovery test.
- 509 `backup/restore` — real backup + restore drill from scratch, RPO/RTO, rollback.
- 510 `release package` — real artifact, checksum, version manifest, install guide, test report.

## 4. Review levels (honest split)

- **Extracted (100%):** all 510 Heading2 numbers+titles, all 50 group titles +
  intros, all 10 independent descriptions, all 5-field template texts — via
  script over `docx-tr.txt`. Artifact: `docs/execution/PHASE_INVENTORY_510.md`
  (510 rows) + `C:\Users\sydev01\AppData\Local\Temp\1\groups_full.txt` (local only).
- **Content-reviewed (deep read of transliterated Persian + repo mapping):**
  G01, G05, G08, G15, G22, G23, G26, G27, G29, G36, G40 and X501–510.
  These are the groups with implemented/tested behavior or prior verified PWA/
  installer work, where intro + template fields were read line-by-line and
  mapped to services/endpoints/UI.
- **Structure+intro only (identified, not deep-read):** the other 39 groups.
  Their titles + intros are extracted and their template fields confirmed by
  the distinct-count proof above, but no claim is made to have content-reviewed
  every sentence. Prior wording about "reviewing selected capabilities like
  Delivery and Command Center" is corrected to this list: Delivery=G36 and
  Command Center=G01 **are** in the deep-read set; the 39 others are not.
- **Implementation-verified:** only phases with status VERIFIED in
  `PHASE_INVENTORY_510.md` (177 phases: 171 in groups + 6 independent),
  each backed by behavior + tests + evidence in `TEST_EVIDENCE.md`. Nothing
  else is VERIFIED.

## 5. Ledger gaps admitted (repo-side, not Word-side)

- `PHASE_STATUS.md` G03 aspect line omits `B` (lists R,D,A,F,I,S,L,T,O only).
  Inventory assumes `023 (G03-B) = NOT_STARTED` (no prediction tables exist).
- `PHASE_STATUS.md` G32 lists no aspect line at all. Inventory assumes
  `311 (G32-R) = BLOCKED`, `312–320 = NOT_STARTED`. Both assumptions are
  flagged here and must be replaced by an explicit aspect line in
  `PHASE_STATUS.md` when G32 is worked.
- Transliteration is lossy by design ( Persian → Latin for structure work);
  exact Persian titles remain authoritative in the `.docx`. No Persian prose is
  quoted here as exact beyond transliteration; nothing non-existent is
  attributed to the file.
