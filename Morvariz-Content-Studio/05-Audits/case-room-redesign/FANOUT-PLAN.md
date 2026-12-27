# CASE ROOM — 20-agent redesign fan-out (ownership map)

Goal: redesign all 18 CASE ROOM episodes (180 slides) with obsessive precision,
zero detectable AI-template feel, anti-slop captions, and deliberate font choices.
Final delivery path chosen by the user: **upload-ready packs** (no Meta token).

## Freeze rules (all agents)

- Shared files are READ-ONLY for subagents: renderer, zine style, data files,
  drafts, calendar, existing slide JPGs, fonts. No git commit/push. No secrets.
- Each agent writes ONLY its owned output path below. No other writes.
- Integration (applying specs to renderer/data, re-render, re-validate, rebuild
  packs) is done by the main agent after all reports return.

## Assignments

| Agent | Scope | Owned output |
|---|---|---|
| 01 | CR-001 version — نسخهٔ سوم را کی دید؟ | `ep-01-cr-001-version.md` |
| 02 | CR-002 impression — قالب برگشتی | `ep-02-cr-002-impression.md` |
| 03 | CR-003 urgent — سفارش ۱۷:۵۰ | `ep-03-cr-003-urgent.md` |
| 04 | CR-004 shade — رنگ A2 که A1 شد | `ep-04-cr-004-shade.md` |
| 05 | CR-005 release — ترخیص با یک هشدار | `ep-05-cr-005-release.md` |
| 06 | CR-006 delivery — تحویل بی‌امضا | `ep-06-cr-006-delivery.md` |
| 07 | CR-007 invoice — فاکتور بی‌شاهد | `ep-07-cr-007-invoice.md` |
| 08 | CR-008 stock — قفسهٔ خالی | `ep-08-cr-008-stock.md` |
| 09 | CR-009 equipment — دستگاهی که خوابید | `ep-09-cr-009-equipment.md` |
| 10 | CR-010 price — قیمت را بعد از کار گفتیم | `ep-10-cr-010-price.md` |
| 11 | CR-011 rework — دوباره‌کاری که شمرده نشد | `ep-11-cr-011-rework.md` |
| 12 | CR-012 count — انبارگردی آخر ماه | `ep-12-cr-012-count.md` |
| 13 | CR-013 newtech — تکنسین جدید، پروندهٔ قدیمی | `ep-13-cr-013-newtech.md` |
| 14 | CR-014 status — کلینیک زنگ می‌زند: کارم کجاست؟ | `ep-14-cr-014-status.md` |
| 15 | CR-015 shift — تحویل شیفت | `ep-15-cr-015-shift.md` |
| 16 | CR-016 signature — امضای پایین فرم | `ep-16-cr-016-signature.md` |
| 17 | CR-017 files — فایلی که فقط در گوشی توست | `ep-17-cr-017-files.md` |
| 18 | CR-018 finale — پرونده‌ای که فردا هم هست | `ep-18-cr-018-finale.md` |
| 19 | Font system (Lalezar / Shabnam / Estedad / Vazirmatn specimens) | `font-system.md` + `specimens-font/` |
| 20 | Anti-slop QA + Instagram/upload-pack audit (22 Oscar signals) | `qa-antislop-and-pack.md` |

All paths are under `Morvariz-Content-Studio/05-Audits/case-room-redesign/`.

## Main-agent integration (after reports)

1. Apply font-system recommendation to `case-room-zine-style.cjs`.
2. Apply per-episode specs to `case-room-data*.cjs` / renderer motifs where needed.
3. Re-render all 180 slides, re-check overflow, rebuild drafts.
4. Run `validate.mjs` + `slop-audit.mjs` on all 18 drafts (zero errors/warnings).
5. Re-stage, rebuild review page, export upload packs to `04-Upload-Packs/`.
6. Commit and push; verify raw image URLs.
