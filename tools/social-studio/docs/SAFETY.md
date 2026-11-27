# Social Studio — ایمنی و کنترل

این سند پاسخ به یک جمله است: **«من می‌ترسم این سیستم بدون من کاری بکند
که پشیمان شوم.»** هر بند یک ترس مشخص را به یک مکانیزم مشخص وصل می‌کند که
با Node + n8n + فایل قابل ساخت است.

مرجع معماری: `ARCHITECTURE.md`. مرجع کار روزمره: `OPERATIONS.md`.

---

## ۰. اصل حاکم: fail closed

هر جا سیستم نمی‌تواند وضعیت ایمنی را **اثبات** کند، متوقف می‌شود.

| وضعیت | رفتار درست | رفتار ممنوع |
|---|---|---|
| `runtime/PAUSED` قابل خواندن نیست (خطای دسترسی) | منتشر نمی‌شود | فرض «پس فایلی نیست» |
| `calendar.json` قابل پارس نیست | توقف + alert | تلاش حدسی |
| `payloadHash` قابل محاسبه نیست | توقف + alert | ارسال هرچه هست |
| شناسهٔ حساب در `accounts.json` نیست یا نمونهٔ `REPLACE_WITH_…` است | تأیید و انتشار متوقف | فرض «همان حساب قبلی» |
| پاسخ پلتفرم مبهم است (timeout) | `unknown` + انسان | تلاش مجدد کورکورانه |
| config ناقص/نامعتبر | preflight رد می‌کند | شروع با پیش‌فرض خطرناک |

قاعدهٔ کد: هر بررسی ایمنی، **خطا** را «رد» می‌گیرد، نه «قبول».
`lib/guard.mjs` خواندن ناخوانا را «متوقف» می‌گیرد و `lib/guard.selftest.mjs` همین سناریوها را اجرا می‌کند. استثنای ضعیف‌تر: گاردهای Code node در n8n با `existsSync` کار می‌کنند و fail-open هستند (بند K2).

---

## ۱. مدل تهدید

| ID | تهدید | سناریوی واقعی | شدت | احتمال |
|---|---|---|---|---|
| T1 | انتشار روی حساب اشتباه | متن فارسی روی صفحهٔ LinkedIn شخصی به‌جای شرکت؛ یا آزمون روی حساب واقعی | بحرانی | متوسط |
| T2 | پست تکراری | اجرای دوبارهٔ workflow پس از timeout؛ دو بار کلیک روی Approve | بالا | بالا |
| T3 | حذف/تغییر محتوای منتشرشده | اسکریپتی که «پاک‌سازی» می‌کند و پست زنده را برمی‌دارد | بحرانی | پایین |
| T4 | درز پیش‌نویس | draft تأییدنشده روی URL عمومی؛ متن در لاگ n8n؛ سکرت در git | بالا | متوسط |
| T5 | هزینهٔ ناخواسته | فراخوانی اندپوینت تبلیغاتی؛ آپلود حجیم بی‌سقف | متوسط | پایین |
| T6 | آسیب به برند | ادعای درمانی، قیمت اشتباه، آمار ساختگی، غلط املایی برند | بالا | بالا |
| T7 | بن شدن با محدودیت نرخ | ارسال پشت‌سرهم، تلاش مجدد در 429، حلقهٔ retry | بالا | متوسط |

سه تهدید دیگر که در BRIEF مستقیم نیامده اما همان خانواده‌اند و این سند
پوشش می‌دهد:

| ID | تهدید | کنترل |
|---|---|---|
| T8 | توکن/ربات دزدیده شود و کسی دیگر تأیید کند | فهرست مالک + `notifiedHash` (A6) و R4 |
| T9 | ساعت سیستم غلط باشد و پست بی‌موقع برود | ناحیهٔ زمانی در `calendar-policy` و `Intl`؛ بررسی drift **پیاده‌سازی نشده** |
| T10 | پوشه در OneDrive همگام شود و فایل نصفه نوشته شود | قاعدهٔ عملیاتی در R2؛ بررسی خودکار مسیر **پیاده‌سازی نشده** |

---

## ۲. کنترل هر تهدید (مکانیزم دقیق + محل اجرا)

### T1 — حساب اشتباه

چهار لایه. لایهٔ اول و دوم پیاده شده‌اند؛ لایهٔ سوم و چهارم بخشی:

1. **اسلات صریح، نه پیش‌فرض.** هر مقصد یک شناسه در `config/platforms.json`
   است (`linkedin-company`، `instagram`، …) و باید در `config/accounts.json`
   یک رکورد با شناسهٔ حساب داشته باشد. `lib/publish.mjs` بدون
   `accountId`/`pageId`/`boardId`/`authorUrn` در حالت واقعی متوقف
   می‌شود (`exit 2`). هیچ‌جا «اولین حساب موجود» انتخاب نمی‌شود.
2. **هویت در هش تأیید قفل می‌شود.** `scripts/_approve-core.mjs` برای هر
   مقصد `accountIdentity` را از `accounts.json` می‌خواند
   (`expectedIdentity.value` یا `accountId`/`pageId`/`boardId`/`authorUrn`)
   و اگر خالی یا نمونهٔ `REPLACE_WITH_…` باشد، تأیید را رد می‌کند. یعنی
   عوض‌کردن حساب بعد از تأیید، هش را می‌شکند.
3. **`runtime/LIVE_ENABLED` فهرست‌محور است.** فایل JSON با
   `grantedAt`، `expiresAt` (حداکثر ۷ روز)، `targets` و
   `identityHashes`؛ `lib/guard.mjs` آن را می‌خواند و برای مقصد جاری هم
   `targets` و هم `identityHashes` را می‌خواهد. فایل نامعتبر یا منقضی
   یعنی «به dry-run برگرد»، نه خطای سخت (بند D1).
   **وضعیت: پیاده‌سازی نشده** — مقایسهٔ `identityHashes` فایل با هویت
   *زندهٔ* حساب؛ امروز فقط وجود کلید بررسی می‌شود.
4. **اولین انتشار هر مقصد مجوز جدا می‌خواهد.**
   `runtime/targets/<platformId>.confirmed` فقط با
   `node scripts\confirm-target.mjs --platform <id> --yes` ساخته می‌شود،
   و آن هم فقط اگر در `runtime/audit.jsonl` یک `publish.dry_run` موفق
   برای همان مقصد باشد. بدون این فایل، `lib/guard.mjs` با `exit 7`
   متوقف می‌شود و مسیر فایل را در پیام می‌گوید.

**آنچه هنوز نیست (الزام باقی است):** فراخوانی زندهٔ `whoami` پیش از هر
انتشار تا نابرابری هویت، `E_IDENTITY_MISMATCH` بدهد و پست را قرنطینه کند.
امروز هویت «اعلام و قفل» می‌شود، نه «زنده تأیید»؛ حساب عوض‌شده فقط وقتی
گرفتار می‌شود که مالک دوباره تأیید کند یا `identityHashes` عوض شود.
**وضعیت: پیاده‌سازی نشده.**

**محل اجرا:** `lib/guard.mjs` + `lib/publish.mjs` + `scripts/_approve-core.mjs`.
**اثبات:** `guard.selftest.mjs` (توقف مقصد تأییدنشده) و `contract-test`.

### T2 — پست تکراری

1. **کلید idempotency:** `sha256(canonicalize({ postId, platformId, payloadHash }))`
   — همان فرمول BRIEF (`lib/idempotency.mjs`). پیش از هر ارسال،
   `runtime/published-index.json` جست‌وجو می‌شود.
2. **دو سطح تشابه:** کلید کامل، و «همین `payloadHash` روی همین پلتفرم».
   سطح دوم با `postId` جدید هم تکراری می‌گیرد.
3. **ثبت بعد از موفقیت:** `recordPublish` رکورد را با `remoteId`، `url`
   و زمان اضافه می‌کند؛ نوشتن اتمیک است.
4. **قفل به ازای پست:** **وجود ندارد**. تنها قفل، `runtime/locks/calendar.lock`
   است (۳۰ ثانیه کهنه، ۱۵ ثانیه انتظار) و فقط نوشتن تقویم را سریال
   می‌کند. دو اجرای هم‌زمان `wf-05` می‌توانند هر دو یک پست را بردارند؛
   محافظ بین آن‌ها `publish.inFlight` است که در تقویم ذخیره می‌شود، نه
   یک قفل واقعی. **وضعیت: پیاده‌سازی نشده** (قفل `publish-<postId>.lock`).
5. **گذار حالت اتمیک:** `lib/state.mjs` گذار نامجاز را رد می‌کند، اما
   Code nodeها وضعیت را مستقیم می‌نویسند و از `applyTransition` نمی‌گذرند.
   در مسیر CLI اتمیک است؛ در مسیر n8n فقط ترتیبی است.
6. **دکمهٔ Approve:** پیام تأیید `notifiedHash` را نگه می‌دارد؛ اگر محتوا
   عوض شده باشد، `wf-04` تأیید را رد می‌کند و
   `approval.payload_changed` ثبت می‌شود. اما `usedByRunId` در
   `lib/publish.mjs`/گردش‌کار پر نمی‌شود، پس «یک‌بارمصرف بودن» یک
   **وضعیت: پیاده‌سازی نشده** است. محافظ واقعی امروز idempotency و
   `publish.results` است.
7. **بازیابی پس از ریبوت هرگز کورکورانه تلاش نمی‌کند** — این الزام
   `SAFETY.md` است. کد فعلی بعد از ۳۰ دقیقه `publishing` را خودکار به
   `approved` برمی‌گرداند؛ **این با الزام نمی‌خواند** و در R3 و بخش ۹
   معماری ثبت شده است.

**محل اجرا:** `lib/idempotency.mjs` + `lib/publish.mjs` + `wf-05`.

### T3 — حذف یا تغییر محتوای زنده

کنترل، «ممنوعیت معماری» است نه «احتیاط اپراتور»:

1. **مجموعهٔ متد بسته است.** `lib/http.mjs` فقط `GET`/`POST`/`PUT`
   می‌فرستد؛ `DELETE`/`PATCH` حتی اگر در allowlist باشند رد می‌شوند.
   `PUT` فقط برای آپلود روی URL امضاشده استفاده می‌شود.
2. **فیلتر مسیر:** هر مسیری که با
   `/(^|\/)(delete|remove|update|edit|promote|ads?|billing|subscribe)(\/|$)/i`
   بخواند، پیش از ارسال رد می‌شود. این در پایین‌ترین لایه است، پس هیچ
   آداپتور یا نود n8n نمی‌تواند دورش بزند.
3. **allowlist بسته:** هر قاعده باید متد + هاست + مسیر داشته باشد؛ قاعدهٔ
   ناقص خودش خطاست (`exit 2`). آداپتور بدون `allowedEndpoints` در حالت
   واقعی منتشر نمی‌کند.
4. **تست قرارداد:** `node scripts\contract-test.mjs` تأیید می‌کند هر ۹
   آداپتور `publish` و `verify` دارند، هیچ `fetch(` خام بیرون از
   `lib/http.mjs` نیست، و پیکربندی سالم است.
5. **اگر محتوای زنده باید پایین بیاید، فقط انسان انجام می‌دهد** (R1).
   سیستم فقط ثبت می‌کند که این اتفاق افتاد — و امروز برای ثبت آن هم
   اسکریپت ندارد (R1).

نکتهٔ صادقانه: پلتفرم‌ها API حذف دارند. این سند نمی‌گوید «غیرممکن است»؛
می‌گوید «در این codebase مسیری به آن وجود ندارد و تست مانع اضافه‌شدنش
می‌شود».

### T4 — درز پیش‌نویس

| مسیر درز | کنترل پیاده‌شده | شکاف |
|---|---|---|
| URL عمومی رسانه | هیچ پوشهٔ عمومی سرو نمی‌شود؛ `runtime/public/` وجود ندارد. آداپتور متا با نبود `asset.publicUrl` متوقف می‌شود | **وضعیت: پیاده‌سازی نشده** — میزبانی کنترل‌شدهٔ دارایی و `prune-public` |
| `content/` در git | `.gitignore` ریشه `runtime/` و `config/accounts.json` را می‌گیرد؛ `content/.gitignore` همهٔ رسانه‌ها را | `content/drafts/` هنوز در git است؛ متن تأییدنشده می‌تواند commit شود |
| متن در لاگ n8n | تنظیم retention در راهنما آمده؛ اسکریپت‌ها متن کامل را چاپ نمی‌کنند | **وضعیت: پیاده‌سازی نشده** — `EXECUTIONS_DATA_PRUNE` در کد/فایل تنظیم نشده |
| سکرت در repo | فقط `config/accounts.example.json`؛ توکن‌ها از متغیر محیطی خوانده می‌شوند | اسکن راز (`guard --check secrets`) وجود ندارد |
| تأیید توسط شخص دیگر | `wf-04` با `TELEGRAM_OWNER_ID`/`TELEGRAM_OWNER_CHAT_ID` می‌سنجد؛ بدون مالک، خطا می‌دهد (`approval.auth_misconfigured`) | ✓ پیاده شده |
| توکن در پیام تلگرام | پیام تأیید فقط هش کوتاه و متن را دارد | ✓ پیاده شده |

### T5 — هزینهٔ ناخواسته

1. **allowlist = دیوار پرداخت.** `lib/http.mjs` چیزی خارج از allowlist
   نمی‌فرستد و مسیرهای `ads|promote|billing|subscribe` را حتی داخل
   allowlist رد می‌کند. هیچ آداپتوری اندپوینت تبلیغاتی ندارد.
2. **سقف بایت/ثانیه.** `limits.videoSeconds` و `limits.mediaCount` سنجیده
   می‌شوند. `mediaBytesMax` و بررسی MIME از روی بایت فایل
   **وضعیت: پیاده‌سازی نشده** است؛ آپلود حجیم تا سطح شبکه رد نمی‌شود.
3. **سقف تعداد.** `caps.perDay`/`caps.perWeek` از `platforms.json`
   خوانده و از تقویم شمرده می‌شود (T7).
4. **سطح دسترسی اعلام‌شده.** `config/versions.json` و `planTier` وجود
   ندارند؛ **وضعیت: پیاده‌سازی نشده**. نتیجه: اگر پلتفرمی سطح نوشتن
   نداشته باشد، اولین نشانه در زمان ارسال است، نه در preflight.
5. **هیچ کلید پرداختی لازم نیست.** سیستم با APIهای رایگان انتشار کار
   می‌کند؛ اگر روزی چیزی پول‌بر لازم شد، باید یک تصمیم ثبت‌شده در
   `ARCHITECTURE.md` بند ۱۲ باشد، نه یک وابستگی پنهان.

### T6 — آسیب به برند

لایه‌ها: قواعد ماشینی (بند G) → تأیید انسانی روی هش → خواندن پس از انتشار.

نکتهٔ کلیدی: قواعد ماشینی **ادعا را تأیید نمی‌کنند**، فقط ادعای
بی‌مدرک را مسدود می‌کنند. تصمیم نهایی انسانی است.

- قواعد G01/G02/G03/G04/G05/G06/G07/G12 پیاده شده‌اند (با تفاوت‌هایی که
  در جدول بند ۵ آمده).
- **مقایسهٔ متن زنده با متن تأییدشده انجام نمی‌شود.** `verify` فقط
  «خوانده شد» را برمی‌گرداند. الزام «`verify.mismatch`» باقی است و
  **وضعیت: پیاده‌سازی نشده** دارد.
- املا: `brand.json` فهرست املای مجاز و `latinAllowed` را دارد و
  `guardrails.mjs` نسبت حروف لاتین را می‌سنجد؛ ولی بررسی فاصلهٔ
  Levenshtein از نام برند **وضعیت: پیاده‌سازی نشده** است.
- ترجمه: `translatedBy` (human/machine-reviewed) در `guardrails` وجود
  ندارد؛ «ترجمهٔ ماشینی بازبینی‌نشده ممنوع» یک الزام بدون کنترل ماشینی
  است.

### T7 — بن شدن با rate limit

1. **سقف‌های واقعی (از `config/platforms.json`):**

   | شناسهٔ پلتفرم | perDay | perWeek |
   |---|---|---|
   | linkedin-personal | 1 | 5 |
   | linkedin-company | 1 | 5 |
   | instagram | 1 | 4 |
   | facebook-page | 1 | 5 |
   | x | 3 | 10 |
   | youtube-shorts | 1 | 3 |
   | telegram-channel | 3 | 14 |
   | tiktok | 1 | 5 |
   | pinterest | 2 | 7 |
   | threads | 2 | 8 |
   | aparat | 1 | 3 |
   | bale / eitaa | 2 | 10 |

   سقف کلی روزانه `maxPostsPerDayGlobal: 4` و فاصلهٔ حداقل
   `minGapMinutes` (پیش‌فرض ۱۲۰، لینکدین ۲۴۰، اینستاگرام ۳۶۰، تیک‌تاک
   ۷۲۰) در `config/calendar-policy.json` است. ستون `cooldownMinutes`
   که در طراحی بود وجود ندارد؛ همان `minGapMinutes` کار آن را می‌کند.
2. **شمارنده:** از `calendar.json` شمرده می‌شود (پست‌های `published`/
   `verified` با `publishedAt`) — نه از فایل شمارندهٔ اتمیک. یعنی
   شمارش با هر نوشتن تقویم یک‌جا اصلاح می‌شود، ولی شمارندهٔ مستقل و
   `caps.refund` وجود ندارد. **وضعیت: پیاده‌سازی نشده** (فایل
   `runtime/caps/`).
3. **`Retry-After` و backoff:** پیاده شده در `lib/http.mjs` (۵ تلاش،
   base ۳۰s، ×۲، jitter ±۲۰٪، سقف ۳۰ دقیقه) و بعد از هر انتظار
   `PAUSED` دوباره خوانده می‌شود.
4. **cooldown و circuit breaker:** **وضعیت: پیاده‌سازی نشده**. فایل
   `runtime/cooldown/` وجود ندارد؛ سه ۴۲۹ پشت‌سرهم باعث توقف ۲۴ ساعته
   نمی‌شود، فقط همان پست `failed` می‌شود و دور بعدی دوباره تلاش می‌کند.
   **این ضعیف‌تر از الزام است** و به‌عنوان شکاف باز مانده.
5. **retry فقط روی خطاهای گذرا:** `429`، `5xx`، timeout، `ECONNRESET`.
   `4xx` (به‌جز ۴۲۹) تکرار نمی‌شود.

## ۳. قرارداد کیل‌سوئیچ

### K1 — تعریف

`runtime/PAUSED` یک **فایل** است. وجودش یعنی توقف. محتوایش (اختیاری،
UTF-8، حداکثر ۵۰۰ کاراکتر) دلیل است و در پیام‌ها نمایش داده می‌شود.
نام فایل مهم است، محتوا نه: حتی یک فایل خالی متوقف می‌کند.
خواندن با `fs.stat` (در `lib/guard.mjs`) انجام می‌شود، نه `existsSync`،
تا خطای دسترسی «توقف» تلقی شود.

### K2 — نقاط بررسی (پنج لایه، نه یکی)

| # | نقطه | پیاده‌سازی | چه چیزی را می‌گیرد |
|---|---|---|---|
| 1 | ابتدای خط لوله | `wf-00-guardian` (Code node) | توقف کل گردش‌کار؛ ولی با `existsSync`، پس fail-open |
| 2 | پیش از ارسال دسته‌ای | `wf-05-publisher` → «آماده‌سازی ارسال» | توقف بین دو اجرا |
| 3 | پیش از هر شاخهٔ ارسال | سه Code node گارد در `wf-05` | توقفی که بعد از آماده‌سازی ساخته شود |
| 4 | تصمیم مرکزی CLI | `lib/guard.mjs` (`decide`) که `lib/publish.mjs` صدا می‌زند | توقف روی مسیر API/CLI |
| 5 | هر درخواست و بعد از هر backoff | `lib/http.mjs` (`ensureNotPaused`) | آخرین سد؛ توقف وسط ۳۰ دقیقه انتظار |

**بدون caching.** هر بررسی یک `stat` تازه است؛ هیچ ماژولی نتیجه را
memoize نمی‌کند.

**fail closed فقط در `lib/`:** اگر `stat` با `EPERM`/`EACCES` شکست
بخورد، `lib/guard.mjs` توقف می‌دهد (`E_GUARD_UNREADABLE`). گاردهای
Code node با `fs.existsSync` کار می‌کنند و در همان خطا `false` می‌بینند؛
یعنی **fail-open**. این تفاوت در بخش ۹ معماری ثبت شده است. قاعدهٔ سخت
باقی می‌ماند: مسیر معتبر انتشار، CLI است.

### K3 — چه چیزی متوقف می‌شود و چه چیزی نه

| متوقف می‌شود | ادامه می‌یابد |
|---|---|
| هر انتشار واقعی، در هر پلتفرم | خواندن وضعیت (`status.mjs`) |
| آپلود رسانه و ساخت container | اعتبارسنجی آفلاین (`validate.mjs`) |
| `verify` و گزارش‌گیری (تماس با API) | ساخت صفحهٔ مرور آفلاین |
| ارسال پیام تأیید جدید | پشتیبان‌گیری محلی |
| هر فراخوانی شبکه‌ای خارج از فهرست «فقط خواندن» | ثبت audit |

یعنی `PAUSED` = «هیچ تماس خروجی مؤثر»، نه «سیستم خاموش». این تفاوت مهم
است: مالک باید بتواند در حالت توقف هم ببیند چه خبر است. توجه: در
پیاده‌سازی فعلی، `verify` و گزارش‌گیری هم متوقف می‌شوند چون از همان
`lib/http.mjs` می‌گذرند.

### K4 — ساخت و برداشتن

```powershell
node scripts\guard.mjs --pause --reason "متن اشتباه در پست دیروز"
# ⛔ متوقف شد. دلیل: متن اشتباه در پست دیروز
# (رویداد pause.created در audit ثبت شد؛ exit 3)

node scripts\guard.mjs --unpause --confirm
# ✅ توقف برداشته شد. (رویداد pause.cleared در audit ثبت شد)
```

`--unpause` بدون `--confirm` کار نمی‌کند (exit 2). برداشتن توقف همیشه
یک خط audit دارد: چه‌کسی (`SOCIAL_STUDIO_APPROVER` یا `owner:cli`)،
چه زمانی.

### K5 — اثبات اینکه کار می‌کند

`node scripts\prove-killswitch.mjs` چهار سناریو را با آداپتور جعلی و
یک `fetch` شمرده‌شده اجرا می‌کند:

| سناریو | کار | انتظار |
|---|---|---|
| K5-a | PAUSED از قبل موجود، یک پست واقعی | exit 3، صفر فراخوانی آداپتور، وضعیت بدون تغییر، حداقل یک `publish.blocked` |
| K5-d | برداشتن PAUSED، همان پست | exit 0، **یک** فراخوانی آداپتور (اثبات اینکه توقف علت توقف بود) |
| K5-b | PAUSED وسط یک پست چندمقصدی | مقصدهای بعدی صفر فراخوانی، exit 3 |
| K5-c | 429 مصنوعی، PAUSED ساخته‌شده وسط backoff | فقط **یک** `fetch` واقعی، خطای `E_PAUSED` |

خروجی پایانی:
`✅ کیل‌سوئیچ اثبات شد: ۰ درخواست شبکه، ۰ تغییر وضعیت، ۱ رویداد audit.`
این تست بخشی از `smoke`/بازبینی است و در `OPERATIONS.md` دستور اجرایش
آمده.

## ۴. یکپارچگی تأیید

### A1 — چه چیزی هش می‌شود

هش روی همان چیزی است که به مخاطب می‌رسد و همان جایی که می‌رسد. ساختار
پیاده‌شده (`scripts/_approve-core.mjs` → `buildPayloadForHash`) دقیقاً
همین است:

```ts
interface PayloadForHash {
  v: 1;
  postId: string;
  targets: Array<{            // مرتب صعودی بر اساس platformId
    platformId: string;       // "linkedin-company"
    locale: 'fa'|'en'|'ar'|'de';
    text: string;
    hashtags: string[];
    link: string | null;
    firstComment: string | null;
    media: Array<{ index: number; role: 'image'|'video'; sha256: string;
                   mime: string; width: number; height: number;
                   durationMs: number|null; alt: string }>;
    accountIdentity: string;
  }>;
}
```

هش با `sha256(canonicalize(payload))` محاسبه و به شکل
`sha256:<64 hex>` ذخیره می‌شود.

آنچه **عمداً** در هش نیست و چرا:

| فیلد | چرا نه |
|---|---|
| `state`, `scheduledAt`, `attempt`, `runId` | بعد از تأیید عوض می‌شوند؛ نباید تأیید را باطل کنند |
| `approverId`, `approvedAt` | خودشان بخشی از رکورد تأییدند |
| `remoteId`, `url` | بعد از انتشار به وجود می‌آیند |
| متن localeهای غیرمقصد | در `targets` فقط localeهای مقصد حاضرند |

**انحراف مهم — سه پیاده‌سازی هش وجود دارد:**

| محل | چه چیزی را هش می‌کند | مصرف‌کننده |
|---|---|---|
| `_approve-core.buildPayloadForHash` | `{v, postId, targets[]}` (همان بالا) | رکورد تأیید، CLI |
| `lib/idempotency.payloadHashOf` | `{platformId, locale, text, hashtags, altText, link, assets[]}` — بدون `postId` | `lib/publish.mjs` (فیلد `approval.payloads`) |
| `wf-04`/`wf-05` (Code node) | `{postId, platforms, text[۴ زبان], hashtags, altText, assets, scheduleAt}` | `approval.hash` و idempotency گردش‌کار |

این سه به هم تبدیل نمی‌شوند. نتیجه: در مسیر CLI، `approval.payloads` هش
درست را می‌دهد و همه‌چیز می‌خواند. در مسیر n8n، `lib/publish.mjs` وقتی
`approval.payloads` نبیند و فقط `approval.hash` ببیند، آن را
`external` تلقی می‌کند و **مقایسه را به گردش‌کار واگذار می‌کند**
(`approval.external === true`). یعنی تضمین «یک هش، یک محتوا» در عمل
وابسته به این است که گردش‌کار درست سنجیده باشد.
**وضعیت: پیاده‌سازی نشده** (یک الگوریتم واحد). الزام A1 باقی است.

### A2 — الگوریتم و نمایش

- `SHA-256` روی بایت‌های UTF-8 رشتهٔ canonical؛ نمایش `sha256:` + ۶۴ hex.
- در پیام تأیید تلگرام و خروجی CLI، **۱۲ کاراکتر اول** («اثر انگشت») نشان
  داده می‌شود؛ در `lib/publish.mjs` لاگ ۱۶ کاراکتر است. مقایسهٔ چشمی
  همین کافی است.
- الگوریتم روی یک تأیید موجود عوض نمی‌شود. تغییر canonicalization =
  `hashVersion: 2` و باطل‌شدن تأییدهای قدیمی. `hashVersion` در رکورد
  ثبت می‌شود ولی امروز هیچ کدی آن را نمی‌سنجد؛
  **وضعیت: پیاده‌سازی نشده**.

### A3 — رکورد تأیید

```jsonc
{
  "approvalId": "apr_20261124T180211",
  "approverId": "owner:hiroy",
  "channel": "review-local",          // telegram | review-local
  "via": "scripts/approve.mjs",
  "approvedAt": "2026-11-24T18:02:11Z",
  "expiresAt": "2026-11-27T18:02:11Z", // policy.approval.expireHours = ۷۲
  "payloadHash": "sha256:…",
  "hashVersion": 1,
  "payloadHashSource": "payload",
  "targets": ["linkedin-company", "linkedin-personal"],
  "locales": ["en", "fa"],
  "note": null,
  "usedByRunId": null,
  "payloads": { "linkedin-company": "…" }
}
```

رکورد در `calendar.json` (داخل خود پست) نگه داشته می‌شود و یک خط
`approval.granted` در `runtime/audit.jsonl` دارد. تأیید جدید رکورد قبلی
را در `approvalHistory[]` آرشیو می‌کند؛ هیچ‌چیز پاک نمی‌شود.

### A4 — قواعد canonical JSON

پیاده‌شده در `lib/canonical.mjs`:

1. **مرتب‌سازی کلیدها** صعودی در همهٔ سطوح، بازگشتی.
2. **بدون فاصله:** `JSON.stringify` روی شیء مرتب‌شده؛ بدون newline پایانی.
3. **`undefined` حذف می‌شود** تا یک کلید خالی هش را عوض نکند.
4. **تاریخ‌ها ISO**؛ `Date` نامعتبر خطا.
5. **اعداد غیرمتناهی، `bigint`، تابع و `symbol` خطا می‌دهند.**
6. **غیر-ASCII escape نمی‌شود** (`JSON.stringify` پیش‌فرض)؛ ZWNJ فارسی
   دست‌نخورده می‌ماند.

باقی‌ماندهٔ الزام که پیاده نشده است — **وضعیت: پیاده‌سازی نشده**:

7. NFC-normalized کردن رشته‌ها (`normalize('NFC')`).
8. محدودکردن کلیدها به `[a-z0-9_]`.
9. ممنوعیت اعشار و `-0` (امروز هر عدد متناهی مجاز است).
10. رد کردن کلید تکراری در سطح پارسر (JSON خودش آخرین را نگه می‌دارد).

اثر عملی: دو رشتهٔ از نظر یونیکد معادل (مثلاً فارسی با/بدون نویسهٔ
ترکیبی) می‌توانند دو هش بدهند. تا اصلاح، هش‌ها با همان بایت‌هایی که
مالک دیده سنجیده می‌شوند و همین رفتار «کافی ولی نه ایده‌آل» است.

### A5 — چه چیزی تأیید را باطل می‌کند

| تغییر | نتیجه در کد | اجراکننده |
|---|---|---|
| یک کاراکتر در `text` هر locale مقصد | هش نمی‌خواند → بازگشت به `validated` | `wf-05` (بازسازی هش) و `lib/publish.mjs` (`exit 5`) |
| افزودن/حذف یک target | هش نمی‌خواند | همان |
| عوض شدن بایت/مسیر رسانه | اگر در `assets` هش باشد، بله؛ وگرنه نه | — |
| تغییر ترتیب رسانه‌ها | `payload` مرتب می‌شود؛ تغییر ترتیب اثر ندارد مگر `index` عوض شود | `_approve-core` |
| تغییر `accountIdentity` | هش نمی‌خواند | `_approve-core` |
| گذشتن `expiresAt` | **بررسی نمی‌شود** | **وضعیت: پیاده‌سازی نشده** |
| استفادهٔ قبلی (`usedByRunId`) | **پر/بررسی نمی‌شود** | **وضعیت: پیاده‌سازی نشده** |
| `hashVersion` متفاوت | **بررسی نمی‌شود** | **وضعیت: پیاده‌سازی نشده** |
| `targets` تأیید ≠ payload | رد (`E_APPROVAL_TARGET_MISMATCH`) | `_approve-core` |
| متن پست ≠ متن payload | رد (`E_APPROVAL_PAYLOAD_DRIFT`) | `_approve-core` |

انقضای ۷۲ ساعته در رکورد **نوشته** می‌شود ولی هیچ‌جا **سنجیده** نمی‌شود؛
یعنی تأیید یک ماهه هم امروز کار می‌کند. این ضعیف‌تر از الزام است و
باید در اولین فرصت در `lib/publish.mjs` و `wf-05` اضافه شود.
**وضعیت: پیاده‌سازی نشده.**

قاعدهٔ طلایی (پیاده‌شده): **هیچ اصلاح خودکاری روی متن تأییدشده وجود
ندارد.** اگر هش نمی‌خواند، پست برمی‌گردد به `validated` و منتظر مالک
می‌ماند. در `wf-05` این کار با `approvalInvalidReason:
"APPROVAL_HASH_MISMATCH"` ثبت می‌شود.

### A6 — محافظت از replay

پیاده‌شده:

1. **`notifiedHash`:** پیام تأیید هش زمان ارسال را نگه می‌دارد. اگر مالک
   روی دکمهٔ پیام قدیمی بزند و محتوا عوض شده باشد، `wf-04` تأیید نمی‌کند،
   `approval.payload_changed` ثبت می‌شود و پیام تازه می‌آید.
2. **فهرست مالک:** `callback_query.from.id`/`chat.id` باید با
   `TELEGRAM_OWNER_ID`/`TELEGRAM_OWNER_CHAT_ID` بخواند؛ وگرنه
   `approval.denied` و پاسخ «اجازه ندارید».
3. **یک تأیید برای یک پست:** پست `approved` دوباره تأیید نمی‌شود
   (`STATE_APPROVED`).
4. **idempotency انتشار:** کلید `postId+platformId+payloadHash` در
   `published-index.json` مانع ارسال دوم می‌شود.

پیاده‌نشده (**وضعیت: پیاده‌سازی نشده**):

5. `usedByRunId` یک‌بارمصرف: مقدارش همیشه `null` می‌ماند؛ دو `runId`
   می‌توانند روی یک تأیید کار کنند (محافظ واقعی idempotency است).
6. پنجرهٔ زمانی `approvedAt ≤ now ≤ expiresAt` در زمان انتشار.

---

## ۵. قواعد گاردریل

قواعد در `lib/guardrails.mjs` (برند/لوکیل/رسانه) و `lib/limits.mjs`
(سقف پلتفرم) پیاده شده‌اند و از `lib/publish.mjs`، `scripts/validate.mjs`
و Code nodeهای گردش‌کار صدا زده می‌شوند. خروجی همیشه یک شکل است:

```ts
checkPost(post, guardrails, platforms, { brand, facts, catalog }) →
  { ok: boolean, violations: Array<{ code, reasonFa, field, locale?, platformId?, sample?, count? }> }
```

اگر `ok === false` باشد، `lib/publish.mjs` با `exit 4`
(`RULE_VIOLATION`) تمام می‌شود و در حالت واقعی پست به `quarantined`
می‌رود (پوشهٔ `quarantine/` نوشته نمی‌شود؛ فقط `post.quarantine` در
تقویم و خط audit — بخش ۹ معماری).

| ID | قاعده | آنچه در کد سنجیده می‌شود | منبع | کد خطا |
|---|---|---|---|---|
| G01 | ادعای بی‌مدرک | `guardrails.forbiddenPatterns[]`: درصد، تضمین، گواهی (ISO/CE/FDA)، جایزه، حمله به رقیب، فوریت ساختگی، «هوش مصنوعی بالینی»، صفت برتر (fa/en/de/ar)، امتیاز عددی، شراکت رسمی، «خطای صفر»، نقل قول مشتری. هر تطبیق روی `text/cta/altText/hashtags` یک violation است | `guardrails.json` | کد خودِ الگو، مثل `GUARANTEE_FA`، `CERTIFICATION` |
| G02 | ادعای درمانی | الگوهای `CLINICAL_OUTCOME` و `CLINICAL_DIAGNOSIS` (درمان/بهبود قطعی، cure/painless/diagnose/medical device). استثنا ندارد | `guardrails.json` | `CLINICAL_OUTCOME`, `CLINICAL_DIAGNOSIS` |
| G03 | قیمت بدون منبع | **OR، نه AND:** اگر پست `productId` داشته باشد و آن شناسه در `catalog.products` باشد، متن قیمت آزاد مجاز است (مسیر اول). وگرنه هر مبلغ باید با یک `priceMinor` + ارز در کاتالوگ بخواند (مسیر دوم). واژه‌های «رایگان/تخفیف/حراج/free/discount/sale» **همیشه** بلاک‌اند (`freeClaimPattern`)، حتی با productId. `priceRef` باید `source: "catalog"` داشته باشد. **الزام سخت‌گیرانه‌تر سند** (تطبیق مبلغ با کاتالوگ **و** ذکر `productId` در همان متن، به‌صورت AND) **وضعیت: پیاده‌سازی نشده** است؛ کد فعلی OR را می‌پذیرد | `catalog.json`, `guardrails.json` | `E_PRICE_UNSOURCED` |
| G04 | آمار بی‌منبع | هر «عدد + اسم» (مشتری/کلینیک/سفارش/پرونده/پروتز/case…) باید در `facts.json` رکوردی با همان `value` و `verifiedAt` **حداکثر ۱۸۰ روز** پیش داشته باشد (`factsPolicy.maxAgeDays = 180`)؛ تاریخ آیندهٔ بیش از ۲۴ ساعت هم پذیرفته نمی‌شود | `facts.json`, `guardrails.json` | `E_FACT_UNSOURCED` |
| G05 | کامل بودن locale | هر چهار `fa/en/ar/de` باید متن غیرخالی داشته باشند؛ هر locale قاعدهٔ خط خودش را دارد (`minScriptRatio`، `maxLatinRatio`، `forbiddenScriptPattern`)، و فارسی/عربی `letterSpacingZero`. حداقل طول متن (۴۰ کاراکتر) و `translatedBy` **وضعیت: پیاده‌سازی نشده** | `guardrails.json`, `brand.json` | `REQUIRED_LOCALE_MISSING`, `LOCALE_SCRIPT_MISMATCH`, `E_LOCALE_SCRIPT`, `LOCALE_FOREIGN_SCRIPT`, `LETTER_SPACING_NONZERO` |
| G06 | سقف کاراکتر | `countChars(text, limits.charsCounting) <= limits.chars`؛ حالت‌ها: `utf16`، `grapheme` (Intl.Segmenter)، `x-weighted` (URL=۲۳، CJK=۲). متن خالی هم violation است | `platforms.json`, `lib/text-count.mjs` | `E_CHARS_OVER`, `TEXT_EMPTY` |
| G07 | هشتگ | سقف `limits.hashtagMax`، سقف برند `brand.hashtagMax`، الگوی `brand.hashtagPattern`، فهرست `bannedHashtags`، تکرار، و هشتگ فقط‌عددی | `platforms.json`, `brand.json` | `HASHTAG_LIMIT`, `E_HASHTAG_INVALID` |
| G08 | وجود و نوع رسانه | سقف `limits.mediaCount`؛ تصویر/ویدیو فقط اگر `supports.image/video`؛ بیش از یک تصویر فقط اگر `supports.carousel`؛ IG بدون رسانه هنگام ارسال `MEDIA_REQUIRED`. بررسی MIME/بایت **وضعیت: پیاده‌سازی نشده** | `platforms.json`, آداپتور | `MEDIA_LIMIT`, `IMAGE_UNSUPPORTED`, `VIDEO_UNSUPPORTED`, `CAROUSEL_UNSUPPORTED` |
| G09 | نسبت تصویر | `asset.aspect` باید در `limits.aspectRatios` باشد — نسبت **از فیلد پست** خوانده می‌شود، نه از بایت فایل. `minWidthPx`، پیکسل واقعی و محافظ decompression **وضعیت: پیاده‌سازی نشده** | `platforms.json` | `ASPECT_UNSUPPORTED` |
| G10 | ویدیو | `asset.durationSeconds <= limits.videoSeconds`. بررسی کانتینر، ffprobe، و جهت تصویر **وضعیت: پیاده‌سازی نشده** (جهت با `aspectRatios` کنترل می‌شود) | `platforms.json` | `VIDEO_TOO_LONG` |
| G11 | سیاست لینک | اگر `post.link` هست و `supports.link !== true` → violation. بررسی دامنهٔ مجاز و HTTPS بودن URL **وضعیت: پیاده‌سازی نشده** | `platforms.json` | `LINK_UNSUPPORTED` |
| G12 | متن جایگزین | اگر پست رسانه دارد و `requireAltTextForMedia` روشن است، برای هر locale باید `altText` غیرخالی باشد | `guardrails.json` | `ALT_TEXT_MISSING` |
| G13 | تکرار محتوا | **وضعیت: پیاده‌سازی نشده** به شکل شباهت متنی (Jaccard). محافظ موجود: هش دقیق payload در `published-index.json` (T2) | — | `DUPLICATE` (هش دقیق) |
| G14 | داده حساس | **وضعیت: پیاده‌سازی نشده**. هیچ الگوی موبایل/ایمیل/کد ملی در `guardrails.mjs` نیست | — | — |
| G15 | پنجره و زمان | `publish.mjs` پنجرهٔ `postingWindows` و `quietHours` را فقط **هشدار** می‌دهد، بلاک نمی‌کند. سقف روزانه/هفتگی/فاصلهٔ حداقل در `checkCaps` بلاک می‌کند (exit 4). تحمیل پنجره به‌عنوان block و بررسی drift ساعت **وضعیت: پیاده‌سازی نشده** | `calendar-policy.json` | `CAP_PER_DAY`, `CAP_PER_WEEK`, `CAP_GLOBAL_DAY`, `MIN_GAP` |

قواعد عمداً «محافظه‌کار» هستند: مثبت کاذب بهتر از پست بد است. خروجی
violations در `scripts/validate.mjs` و پیام‌های تلگرام خوانا چاپ می‌شود.

**قاعدهٔ توسعه:** افزودن الگوی ممنوع = یک ردیف در
`config/guardrails.json` (بدون کد). افزودن قاعدهٔ منطقی جدید = تابع جدید
در `lib/guardrails.mjs` + یک فیکسچر مثبت و یک منفی. هیچ قاعده‌ای بدون
تست منفی پذیرفته نمی‌شود.

## ۶. قرارداد dry-run

### D1 — تعیین حالت

ترتیب اولویت، بدون استثنا (`lib/guard.mjs` → `decide()`):

```
اگر runtime/PAUSED هست (یا خوانده نشد)   → exit 3، هیچ تماسی
وگرنه --dry-run یا SOCIAL_STUDIO_FORCE_DRY=1 → dry-run
وگرنه runtime/DRY_RUN هست               → dry-run
وگرنه runtime/LIVE_ENABLED معتبر است     → live (اگر مقصد تأیید شده باشد)
وگرنه                                    → dry-run
```

**`LIVE_ENABLED` نامعتبر یا منقضی، خطای سخت نیست.** `lib/guard.mjs`
حالت را به `dry-run` **پایین** می‌آورد، `exit 0` می‌دهد و یک کد
تشخیصی جداگانه در JSON برمی‌گرداند:

| کد | معنا |
|---|---|
| `NO_LIVE_KEY` | فایل نیست؛ پیش‌فرض ایمن |
| `LIVE_KEY_UNREADABLE` | فایل خوانده نشد (مجوز/قفل) |
| `LIVE_KEY_MALFORMED` | JSON یا ساختار نامعتبر |
| `LIVE_KEY_NO_EXPIRY` | `expiresAt` معتبر ندارد |
| `LIVE_KEY_EXPIRED` | منقضی شده |
| `LIVE_KEY_TOO_LONG` | عمر بیش از ۷ روز |
| `LIVE_KEY_NO_IDENTITY` | `identityHashes` خالی/نامعتبر |
| `LIVE_KEY_IDENTITY_MISSING` | برای این مقصد هش هویت ندارد |
| `LIVE_KEY_TARGET_MISSING` | مقصد در `targets` نیست |
| `TARGET_UNCONFIRMED` | مقصد `targets/<id>.confirmed` ندارد (exit 7) |

*تفاوت مسیرها:* `lib/publish.mjs` ساکت به dry-run برمی‌گردد (کار را
متوقف نمی‌کند، فقط واقعی نمی‌فرستد)، ولی
`node scripts\guard.mjs --check live` همان وضعیت را `exit 7`
(`NEEDS_HUMAN`) گزارش می‌کند تا گردش‌کار به مالک خبر بدهد. هر دو از یک
منبع می‌خوانند.

سوئیچ خط فرمان `--dry-run` و متغیر `SOCIAL_STUDIO_FORCE_DRY=1` فقط
می‌توانند حالت را **پایین** بیاورند. هیچ سوئیچ یا متغیری نمی‌تواند حالت
را به live ببرد؛ بالا بردن فقط با فایل `runtime/LIVE_ENABLED` ممکن است.

### D2 — یک نقطهٔ بن‌بست

تنها جایی که درخواست واقعی ساخته می‌شود `lib/http.mjs` است:

```ts
async function request(call, { mode }) : Promise<HttpResponse>
```

در `mode !== 'live'`: هیچ `fetch`ی صدا زده نمی‌شود. به‌جای آن یک پاسخ
مصنوعی (`{ simulated: true, dryRun: true, status: 200 }`) و یک خط در
`runtime/runs/<runId>/requests.jsonl` تولید می‌شود:

```jsonc
{ "at":"2026-11-25T09:31:00Z", "runId":"run_…", "step":"createPost",
  "method":"POST", "url":"https://api.linkedin.com/rest/posts",
  "allowed":true, "bodySha256":"…", "bodyBytes":842,
  "simulated":true, "wouldSend":true }
```

هیچ ماژول دیگری مجاز نیست `fetch` را صدا بزند؛ `contract-test` این را
می‌سنجد (بند ۶ خروجی: «هیچ `fetch(` خارج از lib/http.mjs»).

### D3 — dry-run چه چیزی را تغییر نمی‌دهد

| تغییر | در dry-run |
|---|---|
| `state` پست (مسیر CLI) | دست‌نخورده؛ `approved` می‌ماند |
| `state` پست (مسیر n8n) | نود «ثبت نتیجه» یک رکورد `dryRun: true` در `publish.results` می‌نویسد، `lastDryRunAt` را ست می‌کند و وضعیت را `approved` نگه می‌دارد |
| `published-index.json` | خطی اضافه نمی‌شود |
| سقف‌ها | در `checkCaps` فقط پست‌های `published/verified` شمرده می‌شوند، پس dry-run سقف را مصرف نمی‌کند |
| audit | `publish.dry_run` با `wouldSend: true` |
| شاخهٔ تلگرام n8n | در dry-run ارسال بومی **رد** می‌شود و فقط یک رکورد شبیه‌سازی‌شده ثبت می‌شود (`DRY_RUN_NATIVE_SKIPPED`) |

این طراحی عمدی است: اگر dry-run حالت را `published` می‌کرد، مالک فکر
می‌کرد منتشر شده. هیچ حالت جدیدی هم به ماشین حالت BRIEF اضافه نمی‌شود.

### D4 — اثبات اینکه dry-run چیزی نفرستاد

`node scripts\prove-dryrun.mjs` سه چیز را با `fetch` شمرده‌شده اجرا
می‌کند:

1. یک انتشار کامل dry روی تقویم موقت: `fetch = 0`، `socket = 0`،
   `requests.jsonl` ساخته می‌شود، `published-index` دست‌نخورده،
   `state = approved`.
2. بررسی audit: خط `publish.dry_run` با `dryRun: true` وجود دارد.
3. **سناریوی کنترل:** همان انتشار با `mode: "live"` و یک `fetch` جعلی
   باید حداقل یک فراخوانی واقعی نشان دهد. اگر این هم صفر بدهد، تست
   بی‌معناست و شکست می‌خورد.

`node scripts\smoke.mjs` هم کل مسیر `validate → approve → publish(dry) →
verify` را روی یک کپی موقت اجرا می‌کند.

اثبات انسانی (حذف‌شدنی نیست): پس از اولین dry-run روی یک حساب واقعی،
مالک پروفایل پلتفرم را باز می‌کند و می‌بیند پستی نیست —
`OPERATIONS.md` بند ۲ گام ۵.

## ۷. رویهٔ بازیابی

### R1 — انتشار بد (پستی که نباید می‌رفت)

سیستم نمی‌تواند حذف کند (T3)، پس ترتیب کار به‌عهدهٔ مالک است.

```powershell
# ۱) توقف فوری همه‌چیز (این دستور وجود دارد)
node scripts\guard.mjs --pause --reason "پست اشتباه منتشر شد"

# ۲) حذف دستی در خود پلتفرم (رابط کاربری یا اپ). این تنها راه است.

# ۳) ثبت حادثه (پوشه را خودت بساز)
New-Item -ItemType Directory -Force runtime\incidents | Out-Null
# فایل runtime/incidents/<postId>.json با: دلیل، زمان، لینک، اقدام
```

**وضعیت: پیاده‌سازی نشده.** `scripts/mark-deleted.mjs` و
`scripts/cooldown.mjs` وجود ندارند؛ یعنی امروز:

- پست در تقویم `published` می‌ماند و راه رسمی برای `archived` کردنش از
  CLI نیست؛
- `banned-hashes` و منع ۳۰ روزهٔ همان محتوا وجود ندارد (فقط هش دقیق در
  `published-index.json` مانع تکرار می‌شود).

**رویهٔ موقت (استثنای مستند):** تا ساخته‌شدن آن اسکریپت‌ها، **در حالت
`PAUSED`** و فقط برای همین حالت، `content/calendar.json` را دستی باز کن،
پست را `"state": "archived"` کن و در `archiveReason` دلیل را بنویس؛
بعد `node scripts\doctor.mjs` و `node scripts\status.mjs` بزن. این
تنها جایی است که ویرایش دستی تقویم مجاز است، چون ابزارش نیست.

اگر متن باید اصلاح و دوباره منتشر شود: **پست جدید بساز** (شناسهٔ جدید)،
دوباره اعتبارسنجی و تأیید. هرگز «همان پست را دستکاری نکن».

### R2 — بازیابی از پشتیبان

پیش‌نیاز: `runtime/PAUSED` موجود و n8n متوقف.

```powershell
node scripts\guard.mjs --pause --reason "restore"

# پیش‌نمایش (بدون تغییر) — لیست پشتیبان‌ها
node scripts\restore.mjs

# بازیابی واقعی؛ نام پوشه از لیست بالا
node scripts\restore.mjs 2026-11-25-1012 --yes
```

قواعد واقعی `scripts/restore.mjs`:

1. **بدون `--yes` هیچ نوشتنی انجام نمی‌شود**؛ خروجی فقط پیش‌نمایش است.
2. پشتیبان یک **پوشه** است: `runtime/backups/<YYYY-MM-DD-HHmm>/` با
   `manifest.json`؛ `release` ندارد.
3. `content/` بازیابی می‌شود؛ `audit.jsonl` به‌طور پیش‌فرض **append**
   می‌شود، نه بازنویسی. اگر واقعاً می‌خواهی تاریخچه را با نسخهٔ پشتیبان
   عوض کنی، `--replace-audit` را صریح بده (پیش‌فرض: نه).
4. بعد از بازیابی: `node scripts\doctor.mjs` و `node scripts\status.mjs`،
   بعد `node scripts\guard.mjs --unpause --confirm`.
5. **پوشه در OneDrive نباشد.** فقط مسیر محلی؛ همگام‌سازی ابری با قفل و
   rename اتمیک سازگار نیست. در کد فعلی بررسی خودکار مسیر
   (`E_SYNCED_FOLDER`) وجود ندارد؛ **وضعیت: پیاده‌سازی نشده**.

### R3 — حالت `publishing` گیرکرده

نشانه: `node scripts\status.mjs` پستی را در `publishing` با مدت
بیش از ۱۰ دقیقه نشان می‌دهد.

```powershell
node scripts\reconcile.mjs --post <postId>
# توکن ۸ کاراکتری و وضعیت را چاپ می‌کند

node scripts\reconcile.mjs --resolve <postId> --token <توکن> \
  --outcome not-published --yes
# یا
node scripts\reconcile.mjs --resolve <postId> --token <توکن> \
  --outcome published --remote-id <شناسهٔ پلتفرم> --yes
```

| خروجی | معنا | نتیجه |
|---|---|---|
| `publishing` بدون تغییر | هنوز زیر آستانه یا تصمیم نگرفته‌ای | هیچ |
| `not-published` | مالک تأیید کرد پستی ساخته نشده | وضعیت `failed` با `retryable: true`، `attempt += 1`، `publishingSince` پاک |
| `published` | پست روی پلتفرم هست | وضعیت `published` با `remoteId` |

**الزام:** `publishing → approved` مجاز نیست (ماشین حالت ندارد) و
«منتشر نشد» به `failed` می‌رود، نه به `approved`. این تفاوت عمدی است:
پست `failed` دوباره از مسیر عادی قابل بررسی است، ولی دیگر «تأییدشدهٔ
تازه» نیست.

**انحراف ثبت‌شده:** `wf-05-publisher` بعد از ۳۰ دقیقه
(`PUBLISH_INFLIGHT_TIMEOUT_MINUTES`) پست `publishing` را **خودکار** به
`approved` برمی‌گرداند. این با الزام «هیچ تلاش مجدد خودکار» نمی‌خواند و
می‌تواند پست تکراری بسازد. توصیه: مقدار متغیر را بزرگ بگذار و بعد از هر
ریبوت `reconcile` را دستی اجرا کن. **وضعیت: پیاده‌سازی نشده** (رفتار
درست).

**ممنوع مطلق:** پاک کردن دستی `publishingSince` یا ویرایش تقویم برای
«درست کردن» این حالت. اگر لازم شد، `PAUSED` بساز و از مالک کمک بخواه.

### R4 — توکن یا ربات لو رفته

1. `node scripts\guard.mjs --pause --reason "credential rotation"`.
2. توکن را در خود پلتفرم باطل کن (نه فقط در فایل).
3. `runtime/LIVE_ENABLED` را لغو کن:
   `node scripts\live-enable.mjs --revoke --yes`.
4. audit را بخوان (هیچ ابزار اختصاصی نیست):
   `Select-String -Path runtime\audit.jsonl -Pattern '"event":"approval.granted"' | Select-Object -Last 20`
   و ببین `approverId` با مالک می‌خواند یا نه.
5. توکن جدید را در متغیر محیطی بگذار و `node scripts\preflight.mjs` بزن.
6. برای هر مقصد `node scripts\confirm-target.mjs --platform <id> --yes`
   (چون شاهد dry-run ممکن است کهنه باشد) و بعد
   `node scripts\live-enable.mjs --days 3 --yes`.
7. audit را برای روزهای حضور توکن قدیمی نگه دار؛ پاک نکن.

---

## ۸. ماتریس خلاصهٔ کنترل‌ها

هر کنترل باید یک «محل اجرا» و یک «اثبات» داشته باشد. کنترل بدون تست،
ادعاست. اثبات‌های موجود: `scripts\prove-killswitch.mjs`،
`scripts\prove-dryrun.mjs`، `lib\guard.selftest.mjs`،
`scripts\contract-test.mjs`، `scripts\smoke.mjs`،
`scripts\validate.mjs`.

| تهدید | مکانیزم | محل اجرا | اثبات |
|---|---|---|---|
| T1 حساب اشتباه | شناسهٔ حساب اجباری + `accountIdentity` در هش | `lib/publish.mjs`، `_approve-core` | `contract-test`، `smoke` |
| T1 حساب اشتباه | `LIVE_ENABLED` با `targets`/`identityHashes` | `lib/guard.mjs` | `guard.selftest` |
| T1 حساب اشتباه | اولین انتشار نیازمند `targets/*.confirmed` | `lib/guard.mjs` | `guard.selftest` |
| T1 حساب اشتباه | تأیید زندهٔ `whoami` | — | **پیاده‌سازی نشده** |
| T2 تکراری | `idempotencyKey` + `published-index.json` | `lib/idempotency.mjs` | `contract-test`، `smoke` |
| T2 تکراری | `publishing` + `inFlight` در تقویم | `wf-05` | بازبینی دستی |
| T2 تکراری | `usedByRunId` یک‌بارمصرف | — | **پیاده‌سازی نشده** |
| T3 حذف | متدهای مجاز + فیلتر مسیر | `lib/http.mjs` | `contract-test` |
| T3 حذف | allowlist بسته (هاست+مسیر) | `lib/http.mjs` | `contract-test` |
| T4 درز | `.gitignore` برای `runtime/` و `accounts.json` | مخزن | بازبینی |
| T4 درز | فقط مالک می‌تواند تأیید کند | `wf-04` | بازبینی `approval.denied` |
| T4 درز | میزبانی کنترل‌شدهٔ رسانه | — | **پیاده‌سازی نشده** |
| T5 هزینه | allowlist بدون اندپوینت پرداختی | `lib/http.mjs` | `contract-test` |
| T5 هزینه | سقف تعداد/ثانیه | `lib/limits.mjs` | `validate.mjs` |
| T6 برند | G01..G12 (در حد پیاده‌شده) | `lib/guardrails.mjs` | `smoke`، `validate.mjs` |
| T6 برند | تأیید انسانی روی هش | `scripts/approve.mjs` | `smoke` |
| T6 برند | مقایسهٔ متن زنده | — | **پیاده‌سازی نشده** |
| T7 بن | caps روزانه/هفتگی/فاصله | `lib/publish.mjs` (`checkCaps`) | `smoke` |
| T7 بن | backoff + `Retry-After` | `lib/http.mjs` | تست واحد |
| T7 بن | cooldown/circuit breaker | — | **پیاده‌سازی نشده** |
| T8 دزدی توکن | فهرست مالک در callback | `wf-04` | بازبینی audit |
| T9 ساعت | بررسی drift | — | **پیاده‌سازی نشده** |
| T10 OneDrive | ممنوعیت مسیر | — | **پیاده‌سازی نشده** |
| همه | کیل‌سوئیچ | ۵ لایه (K2) | `prove-killswitch.mjs` |
| همه | dry-run | یک نقطه (`lib/http.mjs`) | `prove-dryrun.mjs` |

---

## ۹. آنچه این سند تضمین نمی‌کند

صداقت بخشی از ایمنی است:

- اگر مالک مقصد اشتباه را تأیید کند، سیستم همان مقصد را منتشر می‌کند.
  محافظ، «حسابِ اعلام‌شده و قفل‌شده» است، نه «حسابِ درست».
- اگر کسی به ماشین دسترسی فیزیکی داشته باشد، می‌تواند `calendar.json` را
  عوض کند. این سیستم در برابر مهاجم محلی امن نیست و ادعا نمی‌کند.
- قواعد G01–G12 ادعای درست بودن را تأیید نمی‌کنند، فقط ادعای بی‌مدرک را
  مسدود می‌کنند. قضاوت نهایی انسانی است.
- پلتفرم‌ها می‌توانند محتوای منتشرشده را خودشان تغییر دهند. بدون مقایسهٔ
  متن در `verify` (که پیاده نشده)، این تغییر دیده نمی‌شود.
- سه پیاده‌سازی هش (A1) یعنی «یک هش، یک محتوا» امروز یک قرارداد است، نه
  یک واقعیتِ ساختاری؛ تا یکی‌شدن، به مسیر CLI بیشتر از مسیر n8n اعتماد کن.

**جمع‌بندی شکاف‌های باز (همه در `ARCHITECTURE.md` بخش ۹ فهرست شده‌اند):**
تأیید زندهٔ هویت، انقضای تأیید، یک‌بارمصرف بودن تأیید، بازیابی خودکار
`publishing`، cooldown/circuit breaker، مقایسهٔ متن در `verify`،
G13/G14، سقف بایت رسانه، بررسی مسیر همگام‌شده، و اسکن راز.
