# Morvariz — Copy Tone Guide (Human, Colloquial, 4 Languages)

**Goal:** the product should read like a capable, friendly colleague — not a robot, not a spec sheet. Fully conversational tone per the product owner's decision, while keeping professional trust in medical/dental contexts.

**Scope:** all UI copy in `frontend/src/i18n/*` — applied phase by phase (1: main `strings.ts`, 2: center module files, 3: `errors.ts` + e2e selector sync).

---

## Hard constraints (never break these)

1. **Key names are frozen.** Never rename, add, or remove a key. The type system (`Record<keyof typeof fa, string>`) fails the build if keys drift.
2. **Placeholders stay.** `{n}`, `{count}`, `{name}`, `{0}`, `{total}`, `{window}`, `{lead}` etc. must remain exactly as-is inside the new text.
3. **No invented claims.** Never promise a capability, status, or automation the product does not have. Colloquial ≠ dishonest. "راحت شدی" is fine; "همهچیز خودکار انجام میشود" is not unless it is literally automatic.
4. **Keep domain terms.** Crown, zirconia, sintering, impression, framework, case, prescription, QC — keep precise dental/lab terminology in every language.
5. **Keep data labels.** Month/day names, units, material names, tooth numbers, status codes stay as-is.
6. **Quoting style:** single-quoted strings, matching the file's existing convention. If new text needs an apostrophe, use the same escaping the file already uses (or rephrase to avoid it).
7. **Protected labels:** never change the values of keys `userOrEmail`, `password`, `login`, `register`, `logout`, `currentPassword`, `newPassword`, `confirmPassword`, `changePassword`, `appearance`, `sendInvite`, `fontSize`, `pActiveCases`, `passwordChanged` — e2e tests select them by exact text.
8. **Sentence-level judgement:** rewrite where text sounds robotic/bookish; leave single-word labels, codes, and already-natural text untouched. Quality over churn.

## What "robotic" means here (rewrite this)

- Administrative/bookish verbs: فارسی «میباشد، گردید، صورت پذیرفت، مبادرت، جهتِ»; English passive spec-speak ("the record is audited", "validated intake"); Arabic «تمّ، يرجى، بإمكانكم»; German nominal style ("Es erfolgt eine Prüfung").
- Feature-dump sentences that list capabilities with qualifiers ("…with real permissions and auditable history").
- Over-long compound sentences. Split them. Two short sentences beat one long one.

## What "human" means here (target)

- Second person, spoken rhythm: fa «تو», en "you" + contractions, ar «أنت» (neutral masc., common UX form), de «du» throughout.
- Short sentences. Verbs first in Persian. Warm, calm, confident.
- Errors explain the problem **and the next step**, in plain words.
- Empty states invite action, not blame.
- Buttons say what they do.

---

## Per-language rules + examples

### فارسی (fa)
- نثر گفتاری امروزی، خطاب «تو»؛ حذف کلمات اداری و کتابی.
- اصطلاحات تخصصی حفظ شود: روکش، زیرکونیا، پرسلن، ایمپلنت، سینتر، قالب‌گیری، فریمورک، پرونده، نسخه.
- قبل: «سفارش با موفقیت ایجاد گردید.»
- بعد: «سفارش ساخته شد.»
- قبل: «رمز عبور خود را فراموش کرده‌اید؟»
- بعد: «رمزت را فراموش کردی؟»
- قبل (لندینگ): «سفارش، طراحی، تولید، کنترل کیفیت، موجودی، مالی و ارسال — روی یک پرونده‌ی یکپارچه با مجوزهای واقعی و تاریخچه‌ی قابل حسابرسی.»
- بعد: «هر سفارش، از نسخه تا تحویل، یک‌جا و قابل‌پیگیری. طراحی، تولید، کنترل کیفیت و ارسال — بدون کاغذبازی و بدون گم‌شدن هیچ پرونده‌ای.»

### English (en)
- Conversational, contractions ("you'll", "don't", "it's"), direct "you".
- Before: "The laboratory order is executed from prescription to delivery in one auditable record."
- After: "Every order runs from prescription to delivery in one place you can track."
- Keep lab terms (crown, zirconia, sintering, impression, framework). No marketing fluff, no invented promises.

### العربية (ar)
- فصحى مبسطة ودودة، مخاطبة مفردة محايدة «أنت» (النمط الشائع في الواجهات)، جمل قصيرة.
- قبل: «تمّ إنشاء الطلب بنجاح.»
- بعد: «أُنشئ الطلب.»
- حافظ على المصطلحات: زركونيا، تلبيسة، طبعة، هيكل، ملف الحالة، الوصفة.

### Deutsch (de)
- Durchgehend informelles «du» (du, dein, deine); kurze Sätze; warme, alltägliche Software-Sprache.
- Vorher: «Es wurde eine Prüfung durchgeführt.»
- Nachher: «Geprüft.»
- Vorher: «Der Laborauftrag wird von der Verordnung bis zur Lieferung ausgeführt.»
- Nachher: «Dein Auftrag läuft von der Verordnung bis zur Lieferung — an einem Ort, den du im Blick hast.»
- Fachbegriffe behalten: Krone, Zirkonoxid, Sintern, Abformung, Gerüst, Fall, Verordnung.

---

## Verification after each phase

- `npm run check:i18n` — key parity across 4 locales.
- `npm run typecheck` — no TS errors.
- `npm run test:unit` — unit + locale tests green.
- Manual sample review of the highest-visibility surfaces (landing, login, dashboard).
- Phase 3 syncs e2e selectors with changed labels.

## File map

- `frontend/src/i18n/strings.ts` — core app copy. Locale blocks: fa (lines 461–4795), en (4796–9131), ar (9133–13468), de (13469–17803). Plus `kaStrings` fa/en/ar/de at the top.
- `frontend/src/i18n/{automation,controlTower,scheduling,equipmentCenter,inventoryCenter,executionCenter,qualityCenter}Strings.ts` — center modules (phase 2).
- `frontend/src/i18n/errors.ts` — error catalog (phase 3).
