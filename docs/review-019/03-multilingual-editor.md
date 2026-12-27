# 03 — Multilingual Editor (EN / AR / DE) — CR-019 Access

**Draft reviewed:** `tools/social-studio/content/drafts/2026-12-30-case-room-019-access.json`
**Persian source of truth:** `texts.fa` in the same file + `cr-019-access` in `Morvariz-Content-Studio/00-Brand-System/templates/case-room-data.cjs` (lines 1004–1128) + `briefFa`.
**Scope:** `texts.en/ar/de` (`text`, `altText`, `hashtags`), `disclaimers.en/ar/de`, and per-asset `altText`s where relevant.
**Files edited by this review:** this report only.

## Verdict

| Locale | Score | Publishable as-is? | Blocking issue |
|---|---|---|---|
| EN | **7 / 10** | Needs the replacements below | Summary altText drops the cover question; "finance fields / finance actions" jargon; one approval/recording conflation; disclaimer wording diverges from caption |
| AR | **6 / 10** | **No** | Summary altText contains Persian "اتاق پرونده" in Arabic script (+ tatweel in "لـ"); para 2 drifts from the source ("guessing" instead of tracing a change); disclaimer is ungrammatical/pleonastic |
| DE | **7 / 10** | Needs the replacements below | Summary altText drops the cover question + jargon ("synthetischer Demofall", "geteilte Zugänge"); "Konto" antecedent missing in para 1; CTA "arbeitsreicher Zeitraum" is stilted; disclaimer "synthetische Demodaten" |

Hashtags: **3 per locale in all four locales**, all match `brand.json` `hashtagPattern`, none banned, no old brand names. No changes needed.

Claims check: no guarantee/warranty language, no live-tracking or invented feature claim, no AI-slop superlatives, no old brand references (only "Morvariz" + generic `#DentalLab`). The product statement in para 3 (own account, role-scoped sections, separate release/finance permissions, clinic account limited to the portal) matches the Persian source and the CR-019 "در Morvariz" slide; it does not overclaim.

Terminology check (source → target):

| Persian source term | EN | AR | DE | Status |
|---|---|---|---|---|
| ترخیص / ثبت ترخیص (quality release) | release decision | قرار الإفراج / تسجيل الإفراج | Freigabe / Freigabeentscheidung | EN/AR/DE use the correct "quality release" sense (not "discharge", not "delivery"). Keep. |
| حساب مشترک | shared login / shared account | حساب مشترك | gemeinsam genutztes Konto | EN says "shared logins" in caption but "shared logins" in altText; DE "gemeinsame Zugänge" should be "gemeinsam genutzte Konten" |
| حساب پذیرش | reception login | حساب الاستقبال | Annahmekonto | DE currently has no "Konto" antecedent before "dasselbe Konto" |
| نقش و دسترسی | role-based access | الأدوار والصلاحيات | Rollen und Zugriffsrechte | OK |
| پرتال کلینیک / بخش‌های داخلی لابراتوار | portal / lab's internal sections | البوابة / الأقسام الداخلية للمختبر | Portal / interne Laborbereiche | EN "internal workspace", AR "مساحة العمل الداخلية", DE "interner Laborbereich" all drift slightly; unify |
| اتاق پرونده (Case Room) | Case Room | **غرفة ملفات الحالة** (established in AR CR-008) | Case Room | AR summary altText currently uses the Persian string — must fix |
| پروندهٔ نمایشی / دادهٔ ساختگی | demonstration case / fictional | ملف حالة تجريبي / بيانات افتراضية | Demo-Fall / frei erfunden | Keep house wording |

**Sync note:** the draft's `texts.en/ar/de.text` are byte-identical to `caption.en/ar/de` in `case-room-data.cjs` (lines 1118–1120). Any caption replacement must be applied in both files or the draft will drift from the template. `altText` and `disclaimers` exist only in the draft; the AR disclaimer string is shared verbatim by all 19 case-room drafts, so fixing it should be done repo-wide, not only here.

---

## EN — 7 / 10

**What works:** natural, economical English; "release decision" is used consistently in the correct quality-release sense; the demonstration sentence matches house style ("This is a demonstration case, and the details shown are fictional."); Sie/du-neutral CTA is fine; 3 hashtags correct.

**Findings (below 9):**
1. Para 1: "recorded a release decision … who had actually approved it" mixes recording with approving. Source: "the name of the person who made the decision was not known." → "whose decision it was".
2. Para 2: "Shared logins do more than blur names." is a slogan the source does not make ("مشکل فقط یک رمز مشترک نبود" = the problem was not just a shared password) and "blur names" is copywriter phrasing.
3. Para 2: "pricing lists … finance fields stay open" — plural "pricing lists" and product-internal "finance fields" do not match "لیست قیمت" (price list) and "تغییر عددهای مالی" (change financial figures); "release decisions" loses "ثبت" (recording).
4. Para 2: "reconstruct who changed what" is slightly consultant-speak; source is "trace where a change came from".
5. Para 3: "own login" vs "own account"; "finance actions" is vague; "stays inside the portal rather than the lab's internal workspace" shifts "فقط به پرتال می‌رسد" (can reach only the portal) and "بخش‌های داخلی" (internal sections).
6. Para 5: "so the team can review its roles" shifts the actor from the lab manager to the team and drops "یک بار" (once).
7. Summary altText: drops the cover question "کلید کار دست کیست؟" and the key motif; calls a carousel a "dossier"; repeats "ten … ten visual exhibits"; "synthetic demo case" is jargon and diverges from the caption's "demonstration case / fictional".
8. Disclaimer: "synthetic demo data" is AI/tech jargon and inconsistent with the caption wording; use "fictional demo data".

### EN replacements

`texts.en.text`
```text
A new technician needed the design file, so a colleague handed over the reception login. The next day that same account recorded a release decision for a job, and nobody could tell whose decision it was.

The problem was not just a shared password. When roles are unclear, anyone who signs in with that account can view the price list, record a release decision and change financial figures. Later, the team has to trace where a change came from.

Each person needs their own account, with a role that opens only the sections their work requires. Release decisions and financial decisions each require their own permission, and a clinic account can reach only the portal, not the lab's internal sections.

This is a demonstration case, and the details shown are fictional.

Send this to the lab manager so they can review the roles once before the next busy season.
```

`texts.en.altText`
```text
Ten-slide Case Room carousel, case CR-019: “Who holds the key to the job?” A demo case about the risks of shared logins and the roles that keep each area separate.
```

`disclaimers.en`
```text
This carousel uses fictional demo data and contains no real patient information.
```

`texts.en.hashtags` — unchanged: `["#Morvariz", "#CaseRoom", "#DentalLab"]`

---

## AR — 6 / 10

**What works:** the caption reads as competent Modern Standard Arabic, not translated Persian; "الإفراج" is used in the established quality-release sense; no Persian-specific letters (ی ک پ چ گ) or ZWNJ inside the caption body; 3 hashtags correct; CTA "قبل موسم الضغط" is idiomatic. The caption's own disclaimer sentence (para 4) is the house-standard wording and is fine.

**Findings (below 9):**
1. **Blocking:** `texts.ar.altText` contains the Persian string "اتاق پرونده" in Arabic script (U+067E) — a Persian artifact in an Arabic text. The established Arabic name for Case Room is **غرفة ملفات الحالة** (used in AR CR-008). It also carries an unnecessary tatweel in "لـ«" (U+0640), the same class of kashida artifact the AR CR-003 revision removed. The altText also drops the cover question and mirrors the brief's "ten visual exhibits" rather than the FA summary altText.
2. Para 2: "وعند البحث عن سبب الخطأ يضطر الفريق إلى التخمين" says the team is forced to *guess* when looking for the *cause of the error*. Source: "بعد هم تیم باید دنبال این بگردد که تغییر از کجا آمده" = afterwards the team has to trace where the change came from. This is a meaning shift, not just style.
3. Para 2: "قرارات الإفراج والحقول المالية" loses "تسجيل" (recording) and "تعديل الأرقام المالية" (changing financial figures); "الحقول المالية" is UI jargon.
4. Para 2 opening: "المشكلة لا تتوقف عند كلمة مرور مشتركة" is acceptable idiom but softer than the source; "لم تكن المشكلة مجرد كلمة مرور مشتركة" is closer and more direct.
5. Para 1: "بيانات دخول الاستقبال" → "بيانات دخول حساب الاستقبال" (source says the reception *account*'s password; also sets up "بذلك الحساب").
6. Para 3: "لكل شخص حسابه الخاص" states a fact where the source says "هر نفر باید حساب خودش را داشته باشد" (must have); and "مساحة العمل الداخلية" drifts from "الأقسام الداخلية". "لقرار الإفراج والقرارات المالية صلاحيات مستقلة" is fine but "ولكل من … صلاحياته المستقلة" is more precise for "مجوز جدا دارند".
7. Para 5: "قبل موسم الضغط" is fine but "قبل موسم الذروة" is the more neutral MSA collocation; "مرة واحدة" restores "یک بار".
8. Disclaimer: "أُعدّت هذه الشرائح من بيانات تجريبية اصطناعية ولا تتضمن أي معلومات مريض حقيقية." — "تجريبية اصطناعية" is pleonastic (demo + synthetic) and "معلومات مريض" lacks the preposition/idafa ("معلومات عن مريض" / "معلومات حقيقية عن المرضى"). It is also less natural than the Arabic disclaimer sentence already used in the caption body.

### AR replacements

`texts.ar.text`
```text
احتاج فني جديد إلى فتح ملف التصميم، فأعطاه زميله بيانات دخول حساب الاستقبال. في اليوم التالي سُجّل قرار إفراج عن العمل من الحساب نفسه، ولم يعد واضحًا من اتخذ القرار فعلًا.

لم تكن المشكلة مجرد كلمة مرور مشتركة. فعندما لا تكون الأدوار واضحة، يبقى الاطلاع على قائمة الأسعار وتسجيل قرار الإفراج وتعديل الأرقام المالية متاحًا لكل من يدخل بذلك الحساب، ثم يجد الفريق نفسه مضطرًا لتتبع مصدر التغيير.

يجب أن يكون لكل شخص حسابه الخاص، ودوره لا يفتح إلا الأقسام التي يحتاجها عمله. ولكل من قرار الإفراج والقرارات المالية صلاحياته المستقلة، وحساب العيادة لا يتجاوز البوابة إلى الأقسام الداخلية للمختبر.

هذا ملف حالة تجريبي، وبياناته افتراضية ولا تتضمن بيانات حقيقية لمريض أو عيادة.

أرسل هذا المنشور إلى مدير المختبر ليراجع الأدوار مع فريقه مرة واحدة قبل موسم الذروة.
```

`texts.ar.altText`
```text
عرض من عشر شرائح من «غرفة ملفات الحالة» (CR-019): بيد من مفتاح العمل؟ ملف تجريبي عن خطر الحسابات المشتركة والأدوار التي تفصل كل قسم عن الآخر.
```

`disclaimers.ar`
```text
أُعدّت هذه الشرائح ببيانات تجريبية ولا تتضمن أي معلومات حقيقية عن المرضى.
```

`texts.ar.hashtags` — unchanged: `["#Morvariz", "#DentalLab", "#صلاحيات_الوصول"]`

---

## DE — 7 / 10

**What works:** consistent Sie-form, calm and factual tone matching the revised DE house style (CR-001–CR-018); "Freigabe" is used throughout in the established quality-release sense (not "Lieferung"/"Versand"); "Laborleitung", "Annahme", "Konto", "Berechtigungen" are the right register; the demo sentence uses the established "Personen und Angaben sind frei erfunden"; 3 hashtags correct.

**Findings (below 9):**
1. Para 1: "bekam kurzerhand die Zugangsdaten der Annahme" — "kurzerhand" adds a casual nuance the source does not have; more importantly "der Annahme" is not an account, so the next sentence's "über dasselbe Konto" has no antecedent. Use "die Zugangsdaten des Annahmekontos". "gebucht" is acceptable; "erfasst" is the more neutral house verb for recording on a case.
2. Para 2: "Gemeinsame Zugänge verwischen mehr als nur Namen." is a copywriter aphorism, not in the source, and "verwischen" is vague. Source: "Das Problem war nicht nur ein gemeinsames Passwort."
3. Para 2: "Solange Rollen fehlen" = roles are missing; source is "وقتی نقش‌ها روشن نباشند" = roles are not clear → "Solange die Rollen nicht geklärt sind".
4. Para 2: "Finanzfelder" is UI jargon; "Finanzzahlen" is natural and matches "تغییر عددهای مالی". "Bei einer Rückfrage muss das Team erst rekonstruieren, wer was geändert hat" — "rekonstruieren" is Latinate/consultant register and "Bei einer Rückfrage" narrows "بعد هم" (later). → "Später muss das Team erst mühsam nachvollziehen, woher eine Änderung kam."
5. Para 3: "die ihre Arbeit verlangt" → "erfordert" (collocation); "Freigabe und Finanzentscheidungen haben eigene Berechtigungen" loses the "each their own" force of "جدا دارند" → "Freigaben und Finanzentscheidungen haben jeweils eigene Berechtigungen"; "ein Klinikzugang bleibt im Portal und kommt nicht in den internen Laborbereich" is colloquial ("kommt nicht in den") and uses "Zugang" where the source says "حساب" (account) and "Konto" is used elsewhere → "ein Klinikkonto hat nur Zugriff auf das Portal, nicht auf die internen Laborbereiche."
6. Para 4: "Dieser Fall ist eine Demonstration" is stiff; house style is "Demo-Fall" (or "Dies ist ein Demo-Fall; Personen und Angaben sind frei erfunden.").
7. Para 5: "vor dem nächsten arbeitsreichen Zeitraum" is stilted/nominal and drops "یک بار" (einmal) → "damit sie die Rollen einmal durchgeht, bevor die nächste arbeitsreiche Phase beginnt."
8. Summary altText: drops the cover question; "geteilte Zugänge" → "gemeinsam genutzte Konten" (matches caption); "Rollenrechte" → "Rollen" (and Zugriffsrechte if desired); "synthetischer Demofall" is social-science jargon; "zehn … zehn visuellen Belegen" repeats "zehn"; use "Bildbelegen" or drop.
9. Disclaimer: "nutzt synthetische Demodaten" is tech jargon; "beruht auf Demodaten" is natural, and the "fictional" nuance is already carried by para 4 ("frei erfunden").

### DE replacements

`texts.de.text`
```text
Ein neuer Techniker brauchte die Designdatei und bekam die Zugangsdaten des Annahmekontos. Am nächsten Tag wurde über dasselbe Konto eine Freigabe für einen Auftrag erfasst, und niemand konnte mehr sagen, wer sie tatsächlich erteilt hatte.

Das Problem war nicht nur ein gemeinsames Passwort. Solange die Rollen nicht geklärt sind, stehen Preislisten, Freigabeentscheidungen und Finanzzahlen jedem offen, der sich mit diesem Konto anmeldet. Später muss das Team erst mühsam nachvollziehen, woher eine Änderung kam.

Jede Person braucht ihr eigenes Konto und eine Rolle, die nur die Bereiche zugänglich macht, die ihre Arbeit erfordert. Freigaben und Finanzentscheidungen haben jeweils eigene Berechtigungen; ein Klinikkonto hat nur Zugriff auf das Portal, nicht auf die internen Laborbereiche.

Dies ist ein Demo-Fall; Personen und Angaben sind frei erfunden.

Leiten Sie diesen Beitrag an die Laborleitung weiter, damit sie die Rollen einmal durchgeht, bevor die nächste arbeitsreiche Phase beginnt.
```

`texts.de.altText`
```text
Zehnteiliges Case-Room-Dossier (CR-019): „Wer hält den Schlüssel zum Auftrag?“ Ein Demo-Fall über die Gefahr gemeinsam genutzter Konten und Rollen, die jeden Bereich trennen.
```

`disclaimers.de`
```text
Dieses Karussell beruht auf Demodaten und enthält keine echten Patientendaten.
```

`texts.de.hashtags` — unchanged: `["#Morvariz", "#DentalLab", "#Zugriffsrechte"]`

---

## Per-asset altTexts

The ten per-asset `altText` strings are Persian only (`assets[].altText`), because the draft currently has `locales: ["fa"]` and asset-level alt text has no locale map. There is therefore **no EN/AR/DE asset altText to review or replace**, and this desk makes no edit request for them. A spot-check against the CR-019 source slides (cover, scene, evidence, compare, root, cost, rule, Morvariz, bench, closing) found no contradiction with the Persian slide data — including "ترخیص" and "پرتال" usage. If the draft is ever expanded beyond `fa`, ten localized asset altTexts per locale will need to be authored from the same slide content; do not machine-translate the Persian ones.

## Application notes

Hashtags are unchanged everywhere. Changed fields in the draft: `texts.en/ar/de.text`, `texts.en/ar/de.altText`, `disclaimers.en/ar/de`. `texts.*.text` must also be mirrored into `caption.*` in `case-room-data.cjs` (lines 1118–1120). The AR disclaimer replacement should also be propagated to the identical `disclaimers.ar` string in the other 18 case-room drafts / the template that generates them.
