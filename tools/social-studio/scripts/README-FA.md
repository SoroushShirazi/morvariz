# Social Studio — دفترچهٔ اجرا (فارسی)

این پوشه ابزارهای **اجرا و نگه‌داری** سیستم انتشار مورواریز است. هیچ‌کدام از
این اسکریپت‌ها به اپلیکیشن اصلی وصل نیستند و هیچ چیزی در `frontend/` را
دست نمی‌زنند.

همه‌چیز روی همین ویندوز اجرا می‌شود. **نه داکر لازم است، نه اینترنت.**

> اگر فقط یک چیز می‌خواهی یاد بگیری: فایل
> `scripts\start-n8n.cmd` را دوبار کلیک کن. بقیهٔ این دفترچه برای وقتی است
> که چیزی درست کار نکند.

---

## ۰) پیش‌نیازها

| چیز | لازم است؟ | چطور چک کنم |
|---|---|---|
| Node.js 24 یا بالاتر | بله | `node --version` |
| n8n 2.49.5 در `tools\n8n\runtime` | بله | `node tools\social-studio\scripts\preflight.mjs` |
| اینترنت | فقط برای نصب اولیه و انتشار واقعی | — |
| Docker | لازم نیست | — |
| دسترسی Administrator | لازم نیست | — |

دو نکتهٔ مهم دربارهٔ این ویندوز:

1. **پاورشل تو اسکریپت `.ps1` را اجرا نمی‌کند** (ExecutionPolicy). پس همهٔ
   دستورهای این دفترچه یا `node` هستند یا `.cmd`. هیچ‌جا `.ps1` اجرا نکن.
2. **`npm` را با `.cmd` صدا بزن:** `npm.cmd install` — نه `npm install`.
   وگرنه پاورشل خطای «running scripts is disabled» می‌دهد.

---

## ۱) مسیر شروع (۶ قدم)

همهٔ دستورها از این پوشه اجرا می‌شوند:

```
cd /d "E:\Dental Lab Management\tools\social-studio"
```

**قدم ۱ — بازرسی.**
```
node scripts\preflight.mjs
```
اگر خطای سخت داشت، تا رفعش جلو نرو. اگر `DRY_RUN` نبود، خودش می‌سازد
(حالت تمرین = ایمن).

**قدم ۲ — n8n را بالا بیاور.**
```
scripts\start-n8n.cmd
```
یا دوبار کلیک روی همان فایل. ۲ تا ۵ دقیقه صبر کن. مرورگر خودش باز می‌شود.

**قدم ۳ — صفحهٔ مرور را بساز.**
```
node review\review.mjs
```
بعد `tools\social-studio\review\index.html` را در مرورگر باز کن.

**قدم ۴ — اولین پشتیبان را بگیر.**
```
node scripts\backup.mjs
```

**قدم ۵ — عیب‌یابی کامل، برای اینکه خیالت راحت شود.**
```
node scripts\doctor.mjs
```

**قدم ۶ — از این به بعد، روزمره:**
```
node scripts\status.mjs            وضعیت ایمنی، صف، سقف‌ها، گیرکرده‌ها
node scripts\smoke.mjs             بعد از هر تغییر در config/ یا lib/
node scripts\report-weekly.mjs     پایان هفته
```

بقیهٔ اسکریپت‌ها (validate، approve، reconcile، live-enable و …) در بخش
۲.۹ با دستور و خروجی مورد انتظار آمده‌اند.

---

## ۲) اسکریپت‌ها یکی‌یکی

### ۲.۱ `scripts\start-n8n.cmd` — راه‌انداز

**چه می‌کند:** متغیرهای محیطی لازم را می‌گذارد، پوشهٔ داده را می‌سازد، بنر
فارسی چاپ می‌کند، n8n را در همان پنجره اجرا می‌کند و وقتی n8n واقعاً آماده
شد مرورگر را باز می‌کند.

**چطور اجرا کنم:** دوبار کلیک. یا از خط فرمان:

```
scripts\start-n8n.cmd
```

**چه انتظاری داشته باشم:**

```
 ==============================================================
  Morvariz Social Studio — راه‌انداز n8n
 ==============================================================

  [OK] نود 24.19.0
  [OK] n8n 2.49.5
  [OK] پوشهٔ داده: ...\tools\social-studio\runtime\n8n
  [OK] پورت 5678 آزاد است
  ...
  آدرس ویرایشگر: http://127.0.0.1:5678/

  منتظر آماده شدن n8n هستم...
  [i] سرور جواب داد (17 ثانیه). ویرایشگر در حال آماده شدن است...
  ... 21 ثانیه — ویرایشگر هنوز ساخته نشده. عادی است.

  [OK] n8n آماده شد بعد از 148 ثانیه.
```

**مهم:** بین «سرور جواب داد» و «آماده شد» ممکن است **دو دقیقه** فاصله باشد
و در این مدت هیچ چیز چاپ نشود. این خرابی نیست. جزئیاتش در بخش ۳.

**برای توقف:** `Ctrl+C` در همان پنجره. اگر پرسید `Terminate batch job (Y/N)?`
بزن `Y`.

**چه چیزی عوض می‌کند:** فقط داخل `runtime\n8n\` (پایگاه‌داده و کلید n8n).
هیچ فایل محتوایی را لمس نمی‌کند.

---

### ۲.۲ `scripts\preflight.mjs` — بازرسی پیش از راه‌اندازی

**چه می‌کند:** ده چیز را چک می‌کند: نسخهٔ نود، نصب n8n، خوانا بودن فایل‌های
پیکربندی، سالم بودن `calendar.json`، وضعیت `PAUSED`/`DRY_RUN`، وجود رازهای
پلتفرم‌های فعال، آزاد بودن پورت‌های ۵۶۷۸ و ۵۶۷۹، فضای دیسک و پوشه‌های کاری.

```
node scripts\preflight.mjs
```

**خروجی مورد انتظار (خلاصه):**

```
=== نتیجهٔ بازرسی ===
بررسی‌شده: 26 مورد | خطای سخت: 0 | هشدار: 3
نتیجه: همه‌چیز درست است. ✅
```

**کد خروج:** `0` سالم، `1` خطای سخت. اگر `1` گرفت، ادامه نده.

**تنها تغییری که روی دیسک می‌دهد:** اگر `runtime\DRY_RUN` نبود، می‌سازدش.
دلیل: حالت تمرین پیش‌فرض است و ایمن‌ترین حالت. اگر عمداً می‌خواهی واقعی شود،
بعد از تأیید پست‌ها خودت آن فایل را پاک کن.

---

### ۲.۳ `scripts\doctor.mjs` — عیب‌یابی عمیق

**چه می‌کند:** ماژول‌های بومی n8n را واقعاً بارگذاری می‌کند
(`sqlite3`، `isolated-vm`، `msgpackr`)، نسخهٔ n8n را می‌پرسد، همهٔ فایل‌های
`workflows\*.json` را از نظر ساختار n8n چک می‌کند، `calendar.json` را
اعتبارسنجی می‌کند، خط‌های `runtime\audit.jsonl` را می‌خواند و
`validate-config.mjs` را هم صدا می‌زند.

```
node scripts\doctor.mjs
```

**خروجی مورد انتظار:**

```
=== ۱) ماژول‌های بومی n8n ===
[OK]  درایور پایگاه‌داده (sqlite3) بارگذاری شد — sqlite3 5.1.7
[OK]  محیط ایزولهٔ اجرای کد (isolated-vm) بارگذاری شد — isolated-vm 7.0.2
[OK]  رمزگذار msgpack (msgpackr) بارگذاری شد — msgpackr
[!]   شتاب‌دهندهٔ بومی msgpack (msgpackr-extract، اختیاری): باینری بومی نصب نشده...
...
=== نتیجهٔ عیب‌یابی ===
بررسی‌شده: 11 مورد | خطای سخت: 0 | هشدار: 5
نتیجه: همه‌چیز درست است. ✅
```

**هشدار `msgpackr-extract` را نادیده بگیر.** یک شتاب‌دهندهٔ اختیاری است و
n8n بدون آن هم کامل کار می‌کند (فقط کمی کندتر). در این ماشین باینری‌اش نصب
نشده و هیچ اثری روی کار ندارد.

---

### ۲.۴ `scripts\validate-config.mjs` — بازبینی پیکربندی

**چه می‌کند:** `config\platforms.json` و `config\guardrails.json` را
سخت‌گیرانه چک می‌کند (شناسه‌ها، نوع‌ها، اجباری بودن تأیید، کامپایل شدن
همهٔ regexها، چهار زبان، سیاست قیمت). `calendar-policy.json` و
`accounts.example.json` را با سخت‌گیری کمتر.

```
node scripts\validate-config.mjs
node scripts\validate-config.mjs --verbose
```

**خروجی مورد انتظار:**

```
=== ۱) config/platforms.json ===
[OK]  platforms.json با قرارداد می‌خواند.

=== ۲) config/guardrails.json ===
[OK]  guardrails.json با قرارداد می‌خواند.
...
نتیجه: همه‌چیز درست است. ✅
```

اگر فایلی نبود، به‌جای کرش کردن می‌نویسد `missing — فایل وجود ندارد: ...`
و کد خروج `1` می‌دهد.

**این فایل‌ها مال تیم پیکربندی است.** اگر ایراد داشت، به آن‌ها بگو؛ خودت
دستی عوض نکن.

---

### ۲.۵ `scripts\backup.mjs` — پشتیبان‌گیری

**چه می‌کند:** کل `content\` (تقویم، پیش‌نویس‌ها، عکس‌ها) و
`runtime\audit.jsonl` را در
`runtime\backups\YYYY-MM-DD-HHmm\` کپی می‌کند، یک `manifest.json` کنارشان
می‌گذارد و فقط **۱۴ پشتیبان تازه‌تر** را نگه می‌دارد.

```
node scripts\backup.mjs
node scripts\backup.mjs --keep=30
```

**خروجی مورد انتظار:**

```
=== ۲) کپی ===
[i]   content/ کپی شد — 42 فایل، 18.3 مگابایت
[i]   runtime/audit.jsonl کپی شد — 91.2 کیلوبایت
[OK]  پشتیبان ساخته شد: ...\runtime\backups\2026-11-25-1012
[i]   جمع: 43 فایل، 18.4 مگابایت

=== ۳) هرس پشتیبان‌های قدیمی ===
[i]   حذف شد: 2026-11-11-0900
```

**قاعدهٔ ایمنی:** این اسکریپت **فقط** داخل `runtime\backups\` پاک می‌کند.
اگر مسیر خروجی درست نباشد، به‌جای حدس زدن با خطا می‌ایستد. هیچ فایل دیگری
را نمی‌بیند.

---

### ۲.۶ `scripts\restore.mjs` — برگرداندن پشتیبان

**چه می‌کند:** فهرست پشتیبان‌ها را نشان می‌دهد و با `--yes` یکی را برمی‌گرداند.

```
node scripts\restore.mjs
node scripts\restore.mjs 2026-11-25-1012 --yes
```

**سه محافظ دارد:**

1. بدون `--yes` هیچ کاری نمی‌کند؛ فقط یادآوری می‌دهد.
2. قبل از برگرداندن، **از وضعیت فعلی یک پشتیبان ایمنی** می‌گیرد.
3. **هیچ فایلی را پاک نمی‌کند.** فایل‌های تازه‌تری که در پشتیبان نیستند
   سر جای خودشان می‌مانند.

`audit.jsonl` قاعدهٔ «فقط افزودن» دارد، پس به‌طور پیش‌فرض بازنویسی نمی‌شود؛
نسخهٔ پشتیبان با نام `runtime\audit.restored-<تاریخ>.jsonl` نوشته می‌شود.
اگر واقعاً می‌خواهی جایگزین شود:

```
node scripts\restore.mjs 2026-11-25-1012 --yes --replace-audit
```

---

### ۲.۷ `review\review.mjs` — صفحهٔ مرور و تأیید

**چه می‌کند:** پست‌هایی که در `content\calendar.json` حالت `validated`
دارند را در یک صفحهٔ HTML آفلاین نشان می‌دهد: تب زبان، متن، عکس، مقصدها و
سه دکمه: **تأیید**، **رد**، **تعویق ۱ ساعت**.

سه حالت دارد:

**الف) ساخت صفحه (پیش‌فرض):**
```
node review\review.mjs
```
`review\index.html` را می‌سازد. با `file://` باز می‌شود، بدون شبکه.

**ب) با سرور محلی (توصیه‌شده — دکمه‌ها مستقیم فایل می‌نویسند):**
```
node review\review.mjs --serve
```
بعد `http://127.0.0.1:8099/` را باز کن. هر دکمه
`runtime\approvals\<postId>.json` را می‌نویسد و یک خط به
`runtime\approvals\decisions.jsonl` اضافه می‌کند. برای توقف `Ctrl+C`.

**ج) ورود تصمیم‌های دانلودشده:**
```
node review\review.mjs --from-file decisions.json
```

**بقیهٔ گزینه‌ها:**

| دستور | کار |
|---|---|
| `--list` | فقط فهرست پست‌های در صف در ترمینال |
| `--states=validated,quoted` | کدام حالت‌ها روی صفحه بیایند |
| `--approver=owner:hiroy` | نام تأییدکننده در پرونده |
| `--port=8100` | پورت دیگر برای `--serve` |

**خروجی مورد انتظار:**

```
=== ۱) ساخت صفحه ===
[OK]  صفحه ساخته شد: ...\review\index.html
[i]   3 پست در صف تأیید روی صفحه است.
```

**نکتهٔ مهم دربارهٔ `file://`:** مرورگر اجازهٔ نوشتن فایل روی دیسک را به
صفحه نمی‌دهد. در این حالت دکمه‌ها تصمیم را در حافظهٔ همان صفحه نگه می‌دارند،
نوار «دریافت decisions.json» ظاهر می‌شود، و بعد با `--from-file` آن را وارد
می‌کنی. برای همین `--serve` راحت‌تر است.

**تصمیم‌ها کجا می‌روند:** `runtime\approvals\<postId>.json` (آخرین تصمیم هر
پست) و `runtime\approvals\decisions.jsonl` (دفتر افزودنی). **انتقال وضعیت
پست در تقویم و نوشتن `runtime\audit.jsonl` کار گردش‌کار تأیید است، نه این
صفحه.** این صفحه فقط تصمیم انسان را ثبت می‌کند.

---

### ۲.۸ `scripts\open-when-ready.mjs` — ابزار داخلی

خودِ `start-n8n.cmd` صدایش می‌زند. لازم نیست دستی اجرا کنی. اگر خواستی:

```
node scripts\open-when-ready.mjs http://127.0.0.1:5678/ 300
```

---

## ۲.۹ اسکریپت‌های عملیاتی (status، validate، approve و بقیه)

این یازده اسکریپت همان چیزهایی هستند که `docs/` وعده داده بود و تا امروز
وجود نداشتند. همه‌شان:

- فقط ماژول‌های داخلی نود را می‌خواهند (هیچ وابستگی npm)
- فارسی چاپ می‌کنند و با `--help` راهنمای کامل می‌دهند
- با `--json` **دقیقاً یک خط JSON** روی stdout می‌دهند و بقیهٔ پیام‌ها به
  stderr می‌روند (قرارداد `ARCHITECTURE §۸.۳` برای n8n)
- هیچ فایلی بیرون از `runtime/` نمی‌نویسند، مگر جایی که در همین دفترچه
  صریح گفته شده (`--out` گزارش، و فایل‌های موقتِ زیر `%TEMP%` در تست‌ها)
- هیچ رازی چاپ نمی‌کنند

**جدول کد خروج (همان جدول `lib/publish.mjs`):**

| کد | معنا |
|---|---|
| 0 | موفق |
| 1 | خطای استفاده (آرگومان ناقص یا غلط) |
| 2 | پیکربندی یا فایل خوانده نشد |
| 3 | مسدود (PAUSED، DRY_RUN، تعهد نشده، وضعیت نامناسب) |
| 4 | نقض قاعده یا سقف |
| 5 | نقض یکپارچگی تأیید (هش، توکن، تکرار) |
| 6 | خطای آداپتور |
| 7 | نیاز به تصمیم انسان |

> توجه: `docs/ARCHITECTURE.md §۸.۳` یک جدول قدیمی‌تر با ۶ کد دارد. جدول
> همین دفترچه با کدی که واقعاً اجرا می‌شود (`lib/publish.mjs`) یکی است.

### ۲.۹.۱ `scripts\status.mjs` — وضعیت یک‌صفحه‌ای

**چه می‌کند:** ایمنی (PAUSED / DRY_RUN / LIVE_ENABLED با انقضا)، تعداد
پست‌ها به تفکیک وضعیت، صف تأیید، انتشار امروز و این هفته در مقابل سقف هر
پلتفرم، پست‌های گیرکرده در `publishing`، و پنج رویداد آخر audit.

```
node scripts\status.mjs
node scripts\status.mjs --json
```

**خروجی مورد انتظار:**

```
=== ۱) کلیدهای ایمنی ===
[OK]  PAUSED نیست — سیستم اجازهٔ انتشار دارد (به شرط تأیید پست).
[OK]  DRY_RUN فعال است — آداپتورها فقط شبیه‌سازی می‌کنند.
[i]   LIVE_ENABLED معتبر نیست (NO_LIVE_KEY) — ...

=== ۲) پست‌ها ===
[i]   8 پست در تقویم.
[i]     idea          8  ████████
...
=== ۵) گیرکرده در publishing ===
[OK]  هیچ پستی در publishing گیر نکرده است.
```

**کد خروج:** `0` همیشه (حتی وقتی PAUSED است)، `2` اگر `calendar.json`
خراب باشد. با تقویم خالی یا نبودِ فایل هم کار می‌کند.

---

### ۲.۹.۲ `scripts\validate.mjs` — اعتبارسنجی آفلاین

**چه می‌کند:** قواعد برند (`config/guardrails.json`) و سقف‌های فنی هر مقصد
(`config/platforms.json`) را روی یک پست اجرا می‌کند و هر نقض را با **کد** و
**دلیل فارسی** چاپ می‌کند. ممنوعیت زمان‌بندی بومی پلتفرم را هم می‌گیرد.

```
node scripts\validate.mjs --post 2026-12-01-case-story
node scripts\validate.mjs --file content\drafts\mypost.json
node scripts\validate.mjs --post <id> --json
```

**خروجی پاک:**

```
[OK]  هیچ نقضی پیدا نشد. این پست می‌تواند به مرحلهٔ تأیید برود.
```

**خروجی دارای نقض:**

```
=== نقض‌ها (24) ===
[X]   REQUIRED_LOCALE_MISSING  متن لوکیل «fa» خالی است؛ ... [texts.fa.text / fa]
[X]   TEXT_EMPTY               متن fa خالی است. [linkedin-personal / texts.fa.text / fa]
```

**کد خروج:** `0` پاک | `1` استفاده | `2` فایل/config خوانده نشد | `4` نقض.

**هیچ چیزی را عوض نمی‌کند.** انتقال به `quarantined` کار گردش‌کار است.

---

### ۲.۹.۳ `scripts\approve.mjs` — تأیید گره‌خورده به هش

**چه می‌کند:** پست `validated` را تأیید می‌کند، هش canonical را از همان
payloadی که منتشر می‌شود می‌سازد، رکورد تأیید را داخل پست می‌نویسد و یک خط
`approval.granted` در audit می‌گذارد.

```
node scripts\approve.mjs --post <id> --approver "owner:hiroy"
node scripts\approve.mjs --post <id> --approver "owner:hiroy" --note "قیمت چک شد"
```

**خروجی مورد انتظار:**

```
[OK]  تأیید ثبت شد.
[i]   شناسهٔ تأیید: apr_...
[i]   تأییدکننده: owner:hiroy
[i]   اثر انگشت هش: 9b0ff7cb377b…
[i]   مقصدها: linkedin-personal, instagram, telegram-channel
[i]   زبان‌ها: fa
[i]   اعتبار تا: 2026-11-28T...
```

**چه زمانی رد می‌کند:**

| وضعیت | کد خروج |
|---|---|
| پست `validated` نیست | 3 |
| `payload` ندارد یا ناقص است | 3 |
| هویت حساب معلوم نیست (تأیید مقصد را قفل نمی‌کند) | 3 |
| مقصدهای payload ≠ مقصدهای پست | 5 |
| متن پست با متن payload یکی نیست | 5 |

**نکتهٔ صادقانه:** `lib/state.mjs` گذار مستقیم `validated → approved` را
مجاز نمی‌داند (زنجیرهٔ رسمی `validated → quoted → approved` است). این
اسکریپت همان زنجیره را می‌رود و **هر دو گذار در audit ثبت می‌شود**؛ هیچ
پرشی پنهان نمی‌ماند.

---

### ۲.۹.۴ `scripts\live-enable.mjs` — کلید انتشار واقعی

**چه می‌کند:** `runtime/LIVE_ENABLED` را با عمر محدود می‌سازد. هش هویت هر
مقصد را از شناسه‌های **غیرراز** حساب (`config/accounts.json`) می‌سازد.
هیچ توکنی خوانده یا چاپ نمی‌شود.

```
node scripts\live-enable.mjs --days 3          (پیش‌نمایش، بدون نوشتن)
node scripts\live-enable.mjs --days 3 --yes
node scripts\live-enable.mjs --revoke --yes    (لغو فوری)
```

**خروجی:**

```
[OK]  DRY_RUN نیست.
[OK]  5 مقصد هش هویت گرفت.
[i]   مقصدها: instagram, linkedin-company, ...
[i]   انقضا: 2026-11-28T... (3 روز)
[OK]  کلید نوشته شد: runtime\LIVE_ENABLED
```

**رد می‌کند اگر:** `runtime/DRY_RUN` هنوز باشد (`3`)، `--days` بیشتر از ۷
باشد (`1`)، یا `config/accounts.json` نباشد/حساب قابل استفاده نداشته باشد (`2`).

**یادآوری:** اولین انتشار واقعی هر مقصد جداگانه به
`runtime/targets/<id>.confirmed` نیاز دارد — بخش بعدی.

---

### ۲.۹.۵ `scripts\confirm-target.mjs` — قفل مقصد

**چه می‌کند:** فقط وقتی `runtime/targets/<platform>.confirmed` را می‌سازد
که در `runtime/audit.jsonl` شاهدِ یک **dry-run موفق** برای همان مقصد باشد.

```
node scripts\confirm-target.mjs --platform linkedin-company
node scripts\confirm-target.mjs --platform linkedin-company --yes
```

**خروجی:**

```
[OK]  3 شاهد dry-run پیدا شد. آخرین: ۱۴۰۵/۹/۴, ۱۳:۴۹
[i]     پست: 2026-12-01-case-story  |  زبان: en  |  runId: run_...
[OK]  مقصد تأیید شد: ...\runtime\targets\linkedin-company.confirmed
[i]   برای لغو، فقط همین یک خط:  del "runtime\targets\linkedin-company.confirmed"
```

**کد خروج:** `0` موفق | `1` استفاده | `2` پلتفرم ناشناخته | `3` شاهد dry-run نیست.

---

### ۲.۹.۶ `scripts\prove-killswitch.mjs` — اثبات کیل‌سوئیچ

**چه می‌کند:** روی یک کپی موقت، با یک آداپتور جعلی که هر فراخوانی را
می‌شمارد، چهار سناریو را می‌آزماید: PAUSED از قبل، برداشتن PAUSED، PAUSED
بین دو مقصد، و PAUSED در انتظار retry. هیچ شبکه‌ای باز نمی‌شود.

```
node scripts\prove-killswitch.mjs
```

**خروجی مورد انتظار:** جدول ۱۳ بررسی، همه ✅ و در پایان:

```
[OK]  کیل‌سوئیچ اثبات شد: 13 بررسی گذشت، 2 فراخوانی آداپتور، 0 درخواست شبکه.
```

**کد خروج:** `0` همه گذشت | `1` شکست.

---

### ۲.۹.۷ `scripts\prove-dryrun.mjs` — اثبات اینکه dry-run چیزی نفرستاد

**چه می‌کند:** شمارندهٔ `fetch` و شمارندهٔ سوکت خام نصب می‌کند، یک انتشار
کامل dry اجرا می‌کند، و صفر ماندن هر دو را ثابت می‌کند. سپس یک **سناریوی
کنترل** اجرا می‌کند که در حالت live همان شمارنده باید یک شود — وگرنه تست
بی‌معناست.

```
node scripts\prove-dryrun.mjs
```

**خروجی مورد انتظار:** جدول ۱۱ بررسی، و در پایان:

```
[OK]  dry-run اثبات شد: 0 درخواست واقعی، 0 سوکت، audit با dryRun:true.
```

**کد خروج:** `0` همه گذشت | `1` شکست.

---

### ۲.۹.۸ `scripts\contract-test.mjs` — نگهبان قراردادها

**چه می‌کند:** گردش‌کارهای n8n (پارس، شناسهٔ یکتا، اتصال معتبر، یادداشت
فارسی)، آداپتورها (`publish` و `verify`)، همهٔ `config/*.json`، import شدن
همهٔ ماژول‌های `lib/`، قاعدهٔ «هیچ `fetch(` خارج از `lib/http.mjs`»، و
وجود آداپتورهای اعلام‌شده را بررسی می‌کند.

```
node scripts\contract-test.mjs
node scripts\contract-test.mjs --docs     (جدول اسکریپت‌های غایب)
```

**خروجی:**

```
[OK]  قرارداد: 35 از 35 بررسی گذشت.
[i]   تعداد اسکریپت‌های مستندشدهٔ غایب: 24
```

**کد خروج:** `0` سالم | `1` نقض.

---

### ۲.۹.۹ `scripts\reconcile.mjs` — حل پست گیرکرده

**چه می‌کند:** پست‌هایی که بیشتر از آستانه (پیش‌فرض ۱۰ دقیقه) در
`publishing` مانده‌اند را نشان می‌دهد، تعداد تلاش و یک **توکن مشتق از هش**
می‌دهد، و با توکن درست تصمیم را اعمال می‌کند.

```
node scripts\reconcile.mjs
node scripts\reconcile.mjs --resolve <id> --token <t> --outcome not-published --yes
node scripts\reconcile.mjs --resolve <id> --token <t> --outcome published --remote-id urn:li:share:1 --yes
```

**چرا توکن:** نمی‌شود «با عادت» تأیید کرد. توکن از `sha256(postId + دقیقه)`
ساخته می‌شود و ۱۵ دقیقه معتبر است؛ باید از خروجی خوانده شود.

**کد خروج:** `0` موفق | `1` استفاده | `2` پیکربندی | `5` توکن نادرست یا
تلاش تکراری بدون `--force-after-repeated-unknown`.

**نکته:** `SAFETY R3` می‌گوید «برنگشت» به `approved` برگردد، اما
`lib/state.mjs` گذار `publishing→approved` را ندارد؛ پس `failed` با
`retryable=true` ثبت می‌شود و همین در خروجی هم نوشته می‌شود.

---

### ۲.۹.۱۰ `scripts\smoke.mjs` — دود سرتاسری

**چه می‌کند:** روی یک کپی موقت، کل زنجیره را می‌رود:
`plan → generate → validate → approve → publish (dry) → verify (dry)` و
زمان هر مرحله را چاپ می‌کند. `content/calendar.json` واقعی لمس نمی‌شود.

```
node scripts\smoke.mjs
```

**خروجی مورد انتظار:**

```
✅  1 plan         14ms  پست drafted ساخته شد
✅  2 generate     12ms  ۴ زبان + 1 مقصد
✅  3 validate     41ms  بدون نقض → validated
✅  4 approve      18ms  approved — sha256:9b0ff7cb377be…
✅  5 publish      78ms  dry-run موفق، ۱ فراخوانی آداپتور
✅  6 verify        0ms  readable=true (شبیه‌سازی)
✅  7 state         1ms  state=approved (dry-run وضعیت را عوض نکرد)
✅  8 audit         1ms  state.transition, approval.granted, publish.dry_run

[OK]  دود کامل شد: 8 مرحله، 166ms، بدون شبکه، بدون تغییر در content/ واقعی.
```

**صداقت:** `plan` و `generate` در این مخزن پیاده‌سازی ندارند (کار گردش‌کار
n8n است) و این‌جا با دادهٔ ثابت شبیه‌سازی می‌شوند؛ همین در خروجی هم نوشته
می‌شود. بقیهٔ مراحل با کد واقعی اجرا می‌شوند.

**کد خروج:** `0` همه مراحل | `1` یک مرحله شکست | `2` پیکربندی.

---

### ۲.۹.۱۱ `scripts\report-weekly.mjs` — گزارش هفتگی

**چه می‌کند:** از تقویم و audit، خلاصهٔ فارسی می‌سازد: انتشار به تفکیک
مقصد، خطاها با دلیل، میانگین تأخیر تأیید، قرنطینه، و زمان‌بندی هفتهٔ آینده.
هیچ عددی ساختگی نیست؛ اگر داده نباشد، صفر و «ثبت نشده» می‌نویسد.

```
node scripts\report-weekly.mjs
node scripts\report-weekly.mjs --days 14
node scripts\report-weekly.mjs --out runtime\reports\weekly.md
```

**کد خروج:** `0` موفق | `1` استفاده | `2` پیکربندی.

---

## ۲.۱۰ دروازهٔ ایمنی و پوسته‌های نام‌های مستندشده

### `scripts\guard.mjs` — اولین نود هر گردش‌کار

همهٔ تصمیم‌ها از `lib/guard.mjs` می‌آید؛ این فایل فقط قرارداد CLI را
می‌دهد. با هیچ آرگومانی هم کار می‌کند (برای نود Execute Command در n8n):

```
node scripts\guard.mjs
node scripts\guard.mjs --check paused,dry-run,live --json
node scripts\guard.mjs --check live --platform linkedin-company --json
node scripts\guard.mjs --require-live --json
```

**ترتیب تصمیم (همان `SAFETY D1`، بدون بازنویسی):**
`PAUSED` → `DRY_RUN` → `LIVE_ENABLED` معتبر → dry-run پیش‌فرض.

| کد خروج | معنا | n8n چه می‌کند |
|---|---|---|
| 0 | مجاز (شامل dry-run) | ادامه بده |
| 3 | `PAUSED` فعال است | کل گردش‌کار را متوقف کن |
| 7 | نیاز به انسان: کلید `LIVE_ENABLED` خراب/منقضی، مقصد تأییدنشده، یا `--require-live` و حالت dry | متوقف کن و به مالک خبر بده |
| 2 | خطای استفاده یا پیکربندی | متوقف کن و لاگ را ببین |

**دو قاعدهٔ ظریف:**

1. **`PAUSED` همیشه برنده است**، حتی اگر در `--check` نیامده باشد. توقف را
   نمی‌شود با انتخاب زیرمجموعهٔ بررسی دور زد.
2. **`DRY_RUN` بر کلید `LIVE_ENABLED` مقدم است.** اگر هر دو باشند، حالت
   dry است (همان `decide()`). کلید فقط وقتی اثر دارد که `DRY_RUN` نباشد.

**توقف و برداشتن توقف** (همان `SAFETY K4`، با ثبت در audit):

```
node scripts\guard.mjs --pause --reason "متن اشتباه در پست دیروز"
node scripts\guard.mjs --unpause --confirm
```

`--unpause` بدون `--confirm` کار نمی‌کند (کد ۲). هر دو رویداد
(`pause.created` / `pause.cleared`) در `runtime/audit.jsonl` ثبت می‌شوند.

### پوسته‌های نام‌های مستندشده

این پنج فایل هیچ منطقی ندارند؛ فقط نام‌هایی را که `docs/` صدا می‌زند به
کد موجود وصل می‌کنند:

| فایل | به چه چیزی وصل است | نکته |
|---|---|---|
| `scripts\publish.mjs` | `lib/publish.mjs` | با `spawn` همان فایل را اجرا می‌کند تا خروجی و کد خروج **مو‌به‌مو** یکی باشد |
| `scripts\build-review.mjs` | `review/review.mjs` (`buildPage`, `ingestDecisions`) | `--from-file` را پاس می‌دهد |
| `scripts\review-server.mjs` | `review/review.mjs` (`buildPage`, `servePage`) | پیش‌فرض پورت ۸۰۹۹ |
| `scripts\schedule.mjs` | تقویم (فقط خواندن) | سررسید / زود / گذشته از پنجره |
| `scripts\analytics.mjs` | audit + `report-weekly.mjs` (`buildReport`) | `--days` پیش‌فرض ۳۰ |

```
node scripts\schedule.mjs
node scripts\analytics.mjs --days 7 --json
node scripts\build-review.mjs --from-file decisions.json
node scripts\review-server.mjs --port 8099
```

---

## ۳) دربارهٔ n8n: چرا این‌قدر کند بالا می‌آید؟

این مهم‌ترین بخش این دفترچه است. رفتار عادی این ماشین:

| لحظه | چه اتفاقی می‌افتد |
|---|---|
| ۰ تا ۱۵ ثانیه | **هیچ خروجی‌ای نیست.** n8n حدود ۲۸٬۰۰۰ ماژول را بارگذاری می‌کند. |
| حدود ۱۵ تا ۲۰ ثانیه | پورت ۵۶۷۸ باز می‌شود؛ `/healthz` جواب می‌دهد. |
| حدود ۲۰ ثانیه تا ۲.۵ دقیقه | مهاجرت‌های پایگاه‌داده و ساخت دارایی‌های صفحه؛ باز هم سکوت. |
| حدود ۲ تا ۳ دقیقه | خط `Editor is now accessible via:` و آماده شدن واقعی. |

اندازه‌گیری‌شده روی همین ماشین (n8n 2.49.5، نود 24.19.0):

- `node node_modules\n8n\bin\n8n --version` → **فوری** (چون فقط نسخه را چاپ می‌کند).
- `n8n start` → سرور در حدود **۱۷ ثانیه**، ویرایشگر آماده در حدود **۱۴۰ ثانیه**.
- اولین اجرا (با همهٔ مهاجرت‌ها) → حدود **۳ تا ۵ دقیقه**.
- وقتی برنامهٔ دیگری مشغول کار سنگین روی دیسک است (بیلد، آنتی‌ویروس،
  همگام‌سازی ابری) → تا **۸ دقیقه** هم دیده شده است.

**پس اگر پنجره ساکت است، خراب نشده.** این «هنگ کردن» نیست؛ بارگذاری سنگین
است. علت اصلی: تعداد زیاد ماژول، خواندن از دیسک E، و اینکه n8n تا پایان
بارگذاری هیچ چیزی چاپ نمی‌کند. نه تلمتری، نه اسکن بسته‌های community، نه
منتظر ماندن برای شبکه — همهٔ این‌ها با متغیرهایی که در `start-n8n.cmd`
گذاشته شده خاموش‌اند و باز هم همین‌قدر طول می‌کشد.

**نکتهٔ مهم:** n8n در بارگذاری هیچ چیزی چاپ نمی‌کند، پس دیدن یا ندیدن خروجی
معیار خوبی نیست. معیار درست، جواب دادن `http://127.0.0.1:5678/healthz` است.

**چه چیزی واقعاً کمک می‌کند:** اجرای دوم به بعد سریع‌تر است (پایگاه‌داده
ساخته شده). آنتی‌ویروس را روی `tools\social-studio\runtime` و
`tools\n8n\runtime` مستثنا کن.

---

## ۴) پنج خطای رایج و درمان

### خطای ۱ — پنجره ساکت است و مرورگر باز نمی‌شود

**نشانه:** بنر چاپ شده، ولی چند دقیقه هیچ خبری نیست.

**تشخیص:** طبیعی است. تا ۵ دقیقه صبر کن. اگر بعد از ۵ دقیقه هنوز خبری نبود:

```
node scripts\doctor.mjs
netstat -ano | findstr :5678
```

**درمان:** اگر `/healthz` جواب می‌دهد ولی صفحه باز نمی‌شود، آدرس را دستی
بزن: `http://127.0.0.1:5678`. اگر هیچ‌کدام جواب نمی‌دهد، خروجی کامل پنجره
را نگه دار و ببین خطای انگلیسی چه می‌گوید.

اگر در خروجی n8n این خط را دیدی، طبیعی است و خودش حل می‌شود:

```
Database ping failed (1): Database connection timed out
Database connection recovered
```

یعنی پایگاه‌دادهٔ SQLite زیر بار دیسک کند بوده. n8n چند بار تلاش می‌کند و
بعد ادامه می‌دهد. اگر این را دیدی فقط صبر کن. برای کمتر شدنش: n8n را با
`Ctrl+C` ببند، نه با بستن پنجره یا kill کردن.

---

### خطای ۲ — `EADDRINUSE` یا «پورت ۵۶۷۸ اشغال است»

**نشانه:** بنر می‌گوید `[!] پورت 5678 از قبل اشغال است` یا n8n با
`EADDRINUSE` می‌بندد.

**تشخیص:**
```
netstat -ano | findstr :5678
```
ستون آخر شمارهٔ PID است.

**درمان:** اول ببین n8n از قبل باز نیست:
`http://127.0.0.1:5678`. اگر باز است، همان را استفاده کن. اگر برنامهٔ دیگری
است:
```
taskkill /PID <شمارهٔPID> /F
```
اگر نمی‌خواهی بکشی، پورت را عوض کن — ولی `start-n8n.cmd` عدد ۵۶۷۸ را
داخلش دارد، پس مقدار `PORT` را در همان فایل عوض کن و آدرس مرورگر را هم
به‌روز کن.

---

### خطای ۳ — `node` پیدا نمی‌شود، یا نسخه‌اش قدیمی است

**نشانه:** `[X] node.exe was not found on PATH` یا
`[X] نسخهٔ نود ... قدیمی است`.

**تشخیص:**
```
node --version
```
باید `v24.x.x` یا بالاتر باشد.

**درمان:** از `nodejs.org` نسخهٔ **24 LTS** را نصب کن. بعد **پنجرهٔ فرمان را
ببند و دوباره باز کن** تا PATH تازه شود. ری‌استارت لازم نیست.

---

### خطای ۴ — n8n نصب نیست / `npm` در پاورشل خطا می‌دهد

**نشانه:** `[X] n8n نصب نشده یا ناقص است` یا
`npm : File ... cannot be loaded because running scripts is disabled`.

**تشخیص:**
```
dir tools\n8n\runtime\node_modules\n8n\bin\n8n
```

**درمان:** همیشه `npm.cmd` (با پسوند) و از `cmd` استفاده کن، نه پاورشل:

```
cd /d "E:\Dental Lab Management\tools\n8n\runtime"
npm.cmd install
```

بعد دوباره `scripts\start-n8n.cmd`.

---

### خطای ۵ — صفحهٔ مرور خالی است یا پستی نمی‌بینی

**نشانه:** `review\index.html` باز می‌شود ولی می‌گوید «هیچ پستی در صف تأیید
نیست» یا «صفحه نتوانست محتوا را بخواند».

**تشخیص:**
```
node review\review.mjs --list
node scripts\validate-config.mjs
node scripts\doctor.mjs
```

**درمان، به ترتیب:**

1. **`calendar.json` نیست** → اولین گردش‌کار (planner) باید بسازدش.
2. **`calendar.json` خراب است** → از پشتیبان برگردان:
   `node scripts\restore.mjs` (بعد نام پشتیبان و `--yes`).
3. **پست‌ها حالت `idea` یا `drafted` دارند** → هنوز به `validated` نرسیده‌اند؛
   صفحه فقط `validated` را نشان می‌دهد. این درست است، نه باگ.
4. **بعد از تغییر محتوا صفحه قدیمی است** → دوباره بساز:
   `node review\review.mjs`.

اگر پیام «این پست متن نهایی (payload) ندارد» دیدی، یعنی پست به `validated`
رسیده ولی متن ساخته نشده. آن پست را تأیید نکن.

---

## ۵) قواعد ایمنی که نباید دور بزنی

- **`runtime\PAUSED`** — اگر این فایل باشد، هیچ چیزی منتشر نمی‌شود. این
  کلید توقف است و همیشه برنده است.
- **`runtime\DRY_RUN`** — تا وقتی این فایل هست، آداپتورها فقط لاگ می‌کنند.
  حالت پیش‌فرض است. پاک کردنش یعنی انتشار واقعی.
- **تأیید انسان** — هیچ پستی بدون پروندهٔ تأیید در `runtime\approvals\`
  نباید منتشر شود.
- **هیچ فایلی پاک نمی‌شود** — نه محتوا، نه دارایی، نه ممیزی. تنها استثنا:
  پشتیبان‌های قدیمی‌تر از ۱۴ مورد، آن هم فقط داخل `runtime\backups\`.

---

## ۶) چه چیزهایی را نباید بکنی

- `.ps1` نساز و اجرا نکن؛ پاورشل تو اجازه نمی‌دهد.
- `runtime\` را با OneDrive/Dropbox همگام نکن؛ پایگاه‌دادهٔ SQLite در
  همگام‌سازی خراب می‌شود.
- `runtime\n8n\.n8n\config` (کلید رمزنگاری) را پاک نکن. اگر پاک شود،
  اعتبارنامه‌های ذخیره‌شده در n8n خوانا نمی‌مانند.
- رازها (توکن‌ها) را داخل هیچ فایل مخزن ننویس. فقط متغیر محیطی یا `.env`.
- فایل‌های `config\` را دستی عوض نکن؛ مال تیم پیکربندی است.

---

## ۷) خلاصهٔ دستورها

همه از `E:\Dental Lab Management\tools\social-studio` اجرا می‌شوند.
هیچ‌کدام وابستگی npm ندارند؛ فقط خودِ نود.

| کار | دستور |
|---|---|
| وضعیت یک‌صفحه‌ای | `node scripts\status.mjs` |
| دروازهٔ ایمنی — تصمیم PAUSED / dry-run / live برای اولین نود هر گردش‌کار | `node scripts\guard.mjs --check paused,dry-run,live --json` |
| توقف فوری همه‌چیز | `node scripts\guard.mjs --pause --reason "<دلیل>"` |
| برداشتن توقف (با تأیید صریح) | `node scripts\guard.mjs --unpause --confirm` |
| بازرسی پیش از راه‌اندازی | `node scripts\preflight.mjs` |
| عیب‌یابی عمیق | `node scripts\doctor.mjs` |
| بازبینی پیکربندی | `node scripts\validate-config.mjs` |
| تست قرارداد | `node scripts\contract-test.mjs` |
| اعتبارسنجی یک پست | `node scripts\validate.mjs --post <id>` |
| تأیید یک پست | `node scripts\approve.mjs --post <id> --approver <نام>` |
| انتشار یک پست (پوستهٔ `lib/publish.mjs`، همان کد خروج) | `node scripts\publish.mjs --post <id> --platform <id> --dry-run` |
| چه چیزی همین حالا باید برود (فقط خواندن) | `node scripts\schedule.mjs` |
| ساخت صفحهٔ مرور | `node scripts\build-review.mjs` |
| سرور صفحهٔ مرور (دکمه‌ها فایل می‌نویسند) | `node scripts\review-server.mjs` |
| ورود تصمیم‌ها از فایل | `node scripts\build-review.mjs --from-file decisions.json` |
| فعال‌کردن انتشار واقعی | `node scripts\live-enable.mjs --days 3 --yes` |
| لغو انتشار واقعی | `node scripts\live-enable.mjs --revoke --yes` |
| تأیید اولین انتشار یک مقصد | `node scripts\confirm-target.mjs --platform <id> --yes` |
| حل پست گیرکرده | `node scripts\reconcile.mjs` |
| آمار عملیاتی (۳۰ روز، فقط خواندن) | `node scripts\analytics.mjs --days 30` |
| گزارش هفتگی | `node scripts\report-weekly.mjs` |
| پشتیبان | `node scripts\backup.mjs` |
| برگرداندن | `node scripts\restore.mjs <نام> --yes` |
| اثبات کیل‌سوئیچ | `node scripts\prove-killswitch.mjs` |
| اثبات dry-run | `node scripts\prove-dryrun.mjs` |
| دود سرتاسری | `node scripts\smoke.mjs` |
| راه‌اندازی n8n | `scripts\start-n8n.cmd` |
| کمک هر اسکریپت | `node scripts\<نام>.mjs --help` |

**سه معادل قدیمی که هنوز کار می‌کنند:** `node review\review.mjs` (همان
`build-review`)، `node review\review.mjs --serve` (همان `review-server`) و
`node lib\publish.mjs …` (همان `scripts\publish.mjs`). اسکریپت‌های
`scripts\` فقط پوسته‌اند و منطق را کپی نمی‌کنند.

### مسیر روزمرهٔ پیشنهادی

```
node scripts\status.mjs                 هر روز صبح، قبل از هر چیز
node scripts\smoke.mjs                  بعد از هر تغییر در lib/ یا config/
node scripts\contract-test.mjs          قبل از هر ایمپورت گردش‌کار
node scripts\report-weekly.mjs          پایان هفته
```

---

## ۸) اسکریپت‌های مستندشده که هنوز ساخته نشده‌اند

این جدول با مقایسهٔ مکانیکی `scripts/` با ارجاع‌های `docs/` ساخته می‌شود،
نه با حدس. برای به‌روزرسانی:

```
node scripts\contract-test.mjs --docs
```

تا امروز **۱۸** اسکریپت در اسناد نام برده شده که فایلش وجود ندارد:

| اسکریپت | در کدام سندها |
|---|---|
| `scripts/archive-draft.mjs` | SAFETY.md |
| `scripts/audit-scan.mjs` | OPERATIONS.md, SAFETY.md |
| `scripts/auth-meta.mjs` | PLAN.md |
| `scripts/collect-diag.mjs` | OPERATIONS.md |
| `scripts/cooldown.mjs` | SAFETY.md |
| `scripts/gen-hash-fixtures.mjs` | SAFETY.md |
| `scripts/generate.mjs` | ARCHITECTURE.md, PLAN.md |
| `scripts/mark-deleted.mjs` | SAFETY.md |
| `scripts/migrate-legacy-queue.mjs` | PLAN.md |
| `scripts/plan.mjs` | ARCHITECTURE.md, OPERATIONS.md, PLAN.md |
| `scripts/prepare-video.mjs` | OPERATIONS.md, PLAN.md |
| `scripts/prune-public.mjs` | OPERATIONS.md, PLAN.md |
| `scripts/publish-assets.mjs` | ARCHITECTURE.md, PLAN.md, SAFETY.md |
| `scripts/refresh-tokens.mjs` | OPERATIONS.md, PLAN.md |
| `scripts/register-manual.mjs` | OPERATIONS.md |
| `scripts/rotate-audit.mjs` | OPERATIONS.md, PLAN.md |
| `scripts/tunnel.mjs` | PLAN.md |
| `scripts/verify.mjs` | ARCHITECTURE.md, PLAN.md, SAFETY.md |

**نکته‌های مهم دربارهٔ این فهرست، تا کسی گمراه نشود:**

- **`plan.mjs` و `generate.mjs`** پیاده‌سازی ندارند؛ کارشان فعلاً در
  گردش‌کارهای n8n انجام می‌شود. `smoke.mjs` این دو مرحله را با دادهٔ ثابت
  شبیه‌سازی می‌کند و همین را هم صریح می‌نویسد. تا این دو نباشند، «ساخت
  خودکار محتوا» فقط با گردش‌کار ممکن است، نه با CLI.
- **`verify.mjs`** هنوز نیست؛ مرحلهٔ verify در `smoke.mjs` فقط قرارداد
  آداپتور را صدا می‌زند و هیچ پست واقعی را نمی‌خواند.
- **`rotate-audit.mjs`** و **`audit-scan.mjs`** برای نگه‌داری audit هستند
  (چرخش فایل و جست‌وجوی رویداد مشکوک). `analytics.mjs` فقط می‌خواند و
  هیچ خطی را جابه‌جا نمی‌کند.
- **`prepare-video.mjs` / `publish-assets.mjs` / `prune-public.mjs`** به
  خط لولهٔ رسانه مربوط‌اند؛ تا وقتی پست ویدیویی واقعی نداشته باشیم،
  غایب‌بودنشان جلوی کاری را نمی‌گیرد.
- **`guard.mjs`، `publish.mjs`، `build-review.mjs`، `review-server.mjs`،
  `schedule.mjs` و `analytics.mjs`** در این نسخه ساخته شدند و از فهرست
  بالا حذف شده‌اند؛ قبلاً هر شش‌تا غایب بودند.
