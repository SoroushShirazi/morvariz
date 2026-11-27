# ورک‌فلوهای n8n — Social Studio مورواریز

این پوشه، نه فایل اجرایی اپ است و نه بخشی از build فرانت‌اند. فقط JSONهای
قابل import در n8n و همین راهنماست.

هر فایل یک export کامل n8n است:

```json
{ "name": "...", "nodes": [], "connections": {}, "settings": {}, "active": false, "pinData": {}, "meta": {} }
```

نسخهٔ مرجع: **n8n 2.49.5** در `tools/n8n/runtime`.
نام نودها و پارامترها با پکیج نصب‌شدهٔ `n8n-nodes-base` راستی‌آزمایی شده‌اند.

---

## ۱. پیش‌نیاز قطعی: اجازهٔ ماژول‌های داخلی Node

Code nodeها فقط از `fs`، `path` و `crypto` استفاده می‌کنند، اما n8n به‌طور
پیش‌فرض حتی ماژول‌های داخلی را هم می‌بندد. اگر این کار انجام نشود، اولین Code
node با پیام فارسی واضح متوقف می‌شود و هیچ چیزی منتشر نمی‌شود.

در PowerShell، قبل از شروع n8n:

```powershell
$env:NODE_FUNCTION_ALLOW_BUILTIN = "fs,path,crypto"
$env:N8N_BLOCK_ENV_ACCESS_IN_NODE = "false"
$env:SOCIAL_STUDIO_ROOT = "E:/Dental Lab Management/tools/social-studio"
$env:SOCIAL_STUDIO_TZ = "Asia/Tehran"
$env:GENERIC_TIMEZONE = "Asia/Tehran"

cd "E:/Dental Lab Management/tools/n8n/runtime"
npm.cmd start
```

سپس n8n روی `http://localhost:5678` بالا می‌آید.

> اگر n8n را از قبل باز کرده‌اید، بعد از تغییر متغیرها حتماً آن را کامل ببندید و
> دوباره اجرا کنید. تغییر env بدون ری‌استارت اثر ندارد.

> **مهم:** در n8n 2.49.5 دسترسی به `$env` به‌طور پیش‌فرض **بسته** است. مقدار
> `N8N_BLOCK_ENV_ACCESS_IN_NODE` باید دقیقاً `false` باشد، نه خالی و نه `true`.
> اگر بسته باشد، Code nodeهای حساس (مولد، تأیید، ناشر، خلاصه) با پیام فارسی
> صریح متوقف می‌شوند و `runtime/health.json` مقدار `envAccessBlocked:true`
> نشان می‌دهد.

### تست سریع مجوز ماژول‌ها

یک ورک‌فلو خالی بسازید، Code node بگذارید و این را اجرا کنید:

```js
const fs = require('fs');
return [{ json: { ok: fs.existsSync('E:/Dental Lab Management/tools/social-studio') } }];
```

اگر `ok:true` گرفتید، مجوز درست است.

---

## ۲. فهرست فایل‌ها و ترتیب import

فایل‌ها را به همین ترتیب import کنید (Workflows → Import from File).
ترتیب import مهم نیست، اما ترتیب **فعال‌سازی** اهمیت دارد.

| # | فایل | نقش | تریگر |
|---|---|---|---|
| 00 | `wf-00-guardian.json` | توقف اضطراری، اعتبار پیکربندی، سقف روزانه، فایل سلامت | هر ۱۵ دقیقه + دستی |
| 01 | `wf-01-planner.json` | انتخاب قطعی ایده‌های سررسید | هر ۶ ساعت + دستی |
| 02 | `wf-02-generator.json` | تولید چهارزبانه با LLM | هر ۱ ساعت + دستی |
| 03 | `wf-03-validator.json` | اعتبارسنجی قطعی و قرنطینه | هر ۳۰ دقیقه + دستی |
| 04 | `wf-04-approval.json` | پیام تأیید تلگرام + پردازش دکمه‌ها | هر ۵ دقیقه + Telegram Trigger |
| 05 | `wf-05-publisher.json` | انتشار با آداپتور CLI یا تلگرام بومی | هر ۱۰ دقیقه + دستی |
| 06 | `wf-06-verifier.json` | بررسی وجود پست منتشرشده | هر ۳۰ دقیقه + دستی |
| 07 | `wf-07-digest.json` | خلاصهٔ روزانهٔ فارسی | هر شب ۲۱:۰۰ + دستی |
| 08 | `wf-08-backup.json` | پشتیبان‌گیری شبانه و هرس ۱۴ روزه | هر شب ۲:۳۰ + دستی |

### ترتیب فعال‌سازی پیشنهادی

1. `00` — نگهبان (اول باید بدانید سیستم سالم است).
2. `08` — پشتیبان‌گیری (قبل از هر چیز دیگری).
3. `07` — خلاصهٔ روزانه.
4. `03` — اعتبارسنج.
5. `04` — تأیید.
6. `05` — ناشر، **فقط بعد از اینکه `runtime/DRY_RUN` وجود دارد**.
7. `06` — بازبین.
8. `01` و `02` — برنامه‌ریز و مولد، وقتی پیکربندی و مدل آماده است.

هیچ‌کدام از فایل‌ها با `active: true` ذخیره نشده‌اند؛ فعال‌سازی دستی است.

---

## ۳. متغیرهای محیطی

### متغیرهای عمومی (همهٔ ورک‌فلوها)

| متغیر | پیش‌فرض | توضیح |
|---|---|---|
| `SOCIAL_STUDIO_ROOT` | `E:/Dental Lab Management/tools/social-studio` | ریشهٔ پوشه؛ همهٔ مسیرها از این ساخته می‌شوند |
| `SOCIAL_STUDIO_TZ` | `Asia/Tehran` | منطقهٔ زمانی محاسبهٔ «امروز» و سقف‌ها |
| `NODE_FUNCTION_ALLOW_BUILTIN` | — | باید `fs,path,crypto` باشد |
| `N8N_BLOCK_ENV_ACCESS_IN_NODE` | — | باید **دقیقاً** `false` باشد. در n8n 2.49.5 اگر این متغیر تعریف نشده باشد، دسترسی به `$env` بسته است |
| `GENERIC_TIMEZONE` | — | `Asia/Tehran` تا cronها درست اجرا شوند |

### جدول workflow → trigger → platforms → env

| ورک‌فلو | تریگر | پلتفرم‌ها | متغیرهای اختصاصی |
|---|---|---|---|
| 00 Guardian | Schedule هر ۱۵ دقیقه + Manual | همه (فقط خواندن) | `PLANNER_WINDOW_HOURS` لازم نیست؛ فقط عمومی‌ها |
| 01 Planner | Schedule هر ۶ ساعت + Manual | همه | `PLANNER_WINDOW_HOURS` (۷۲)، `PLANNER_MAX_PER_RUN` (۵) |
| 02 Generator | Schedule هر ۱ ساعت + Manual | همه | `LLM_BASE_URL`، `LLM_API_KEY`، `LLM_MODEL`، `LLM_JSON_MODE`، `LLM_TEMPERATURE`، `GENERATOR_MAX_PER_RUN` |
| 03 Validator | Schedule هر ۳۰ دقیقه + Manual | همه | فقط عمومی‌ها |
| 04 Approval | Schedule هر ۵ دقیقه + Telegram Trigger | تلگرام (سطح تأیید) | `TELEGRAM_OWNER_CHAT_ID`، `TELEGRAM_OWNER_ID`، `APPROVAL_MAX_PER_RUN`، `APPROVAL_REMIND_HOURS`، `APPROVAL_SNOOZE_HOURS` |
| 05 Publisher | Schedule هر ۱۰ دقیقه + Manual | LinkedIn (شخصی/شرکت)، Instagram، Facebook، X، YouTube Shorts، Telegram، TikTok، Pinterest، Threads، Aparat، Bale، Eitaa | `TELEGRAM_CHANNEL_CHAT_ID`، `PUBLISH_MAX_PER_RUN`، `PUBLISH_INFLIGHT_TIMEOUT_MINUTES`، `PUBLISH_DRY_RUN_COOLDOWN_HOURS` |
| 06 Verifier | Schedule هر ۳۰ دقیقه + Manual | هر پلتفرمی که در `platforms.json` مقدار `verify` دارد | `VERIFY_MAX_PER_RUN`، `VERIFY_MAX_ATTEMPTS`؛ نام متغیر توکن در `verify.tokenEnv` |
| 07 Digest | Cron `0 21 * * *` + Manual | تلگرام | `TELEGRAM_OWNER_CHAT_ID` |
| 08 Backup | Cron `30 2 * * *` + Manual | — | `BACKUP_RETENTION_DAYS` (۱۴) |

> **اعتبارنامه‌ها:** تنها اعتبارنامهٔ n8n، `Telegram API` با نام جای‌نگهدار
> `<<TELEGRAM_BOT_TOKEN>>` است. هیچ توکنی داخل JSON نیست. کلید LLM فقط از
> `LLM_API_KEY` خوانده می‌شود و داخل آیتم‌ها یا لاگ‌ها قرار نمی‌گیرد.

---

## ۴. قرارداد داده‌ها

### `content/calendar.json`

تنها منبع حقیقت. هر دو شکل زیر پذیرفته است:

```json
{ "version": 1, "updatedAt": "2026-11-25T10:00:00.000Z", "posts": [] }
```

یا مستقیماً یک آرایه از پست‌ها. فیلدهای مهم هر پست:

| فیلد | نوع | استفاده |
|---|---|---|
| `id` | رشته، `^[A-Za-z0-9._-]{1,48}$` | کلید یکتا و `callback_data` تلگرام. شناسهٔ بلند یا فارسی قرنطینه می‌شود (`POST_ID_INVALID`) |
| `state` | `idea` / `drafted` / `validated` / `approved` / `publishing` / `published` / `published-unverified` / `verified` / `failed` / `quarantined` / `archived` | چرخهٔ عمر |
| `pendingState` | `"drafted"` | نشانهٔ انتخاب‌شدن توسط planner |
| `dueAt` | ISO datetime | پنجرهٔ برنامه‌ریز؛ جایگزین‌ها: `scheduleAt`، `publishAt` |
| `brief` | شیء یا رشته | ورودی مولد |
| `platforms` | آرایهٔ رشته یا `{platform, chatId}` | مقصدها |
| `text` | `{ fa, en, ar, de }` | خروجی مولد |
| `hashtags` | آرایه یا رشته | در محدودیت طول و هش لحاظ می‌شود |
| `assets` | آرایهٔ `{path, aspectRatio?, width?, height?}` | وجود فایل و نسبت ابعاد بررسی می‌شود |
| `approval` | `{ approver, approverName, at, hash, targets, channel, messageId, notifiedHash, notifiedAt, snoozeUntil, needsEdit }` | تأیید مالک |
| `publish.results[]` | `{platform, at, ok, dryRun, externalId, url, idempotencyKey, payloadHash, verifyStatus, verifyAttempts}` | تاریخچهٔ انتشار |
| `quarantine` | `{ primaryReason, reasons[], matchedClaims[], file }` | دلیل قرنطینه |

### `config/platforms.json`

سه شکل پذیرفته می‌شود: آرایه، `{ "platforms": [...] }`، یا map با کلید شناسه.

```json
{
  "platforms": [
    {
      "id": "linkedin-company",
      "kind": "linkedin",
      "tier": "api",
      "caps": { "perDay": 1, "perWeek": 5 },
      "limits": { "chars": 3000, "mediaCount": 4, "aspectRatios": ["1:1", "4:5", "16:9"] },
      "defaultLocale": "en",
      "verify": {
        "url": "https://api.linkedin.com/v2/ugcPosts/{id}",
        "method": "GET",
        "tokenEnv": "LINKEDIN_ACCESS_TOKEN"
      }
    }
  ]
}
```

- `tier` اگر نباشد از `kind`/`id` استنتاج می‌شود:
  - `kind: "telegram"` یا شناسهٔ شروع‌شده با `telegram` → `telegram`
  - `aparat`، `bale`، `eitaa` → `persian`
  - بقیه → `api`
- `verify.url` می‌تواند `{id}`، `{externalId}`، `{platform}` یا `{url}` داشته باشد.
- اگر `verify` نباشد، پست بعد از انتشار `published-unverified` می‌شود.

### `config/guardrails.json`

```json
{
  "forbiddenClaims": [
    { "id": "CFG_DISCOUNT", "pattern": "(تخفیف ویژه|limited time offer)", "flags": "gi", "reason": "تخفیف ممنوع" }
  ]
}
```

شکل‌های `forbidden`، `claims` و `patterns` هم پذیرفته می‌شوند (آرایه یا map).
این فهرست همیشه با فهرست پیش‌فرض داخلی ترکیب می‌شود:

| شناسه | چه چیزی را می‌گیرد |
|---|---|
| `F_METRIC_PERCENT` | درصد و آمار عددی |
| `F_CERTIFICATION` | ISO، CE، FDA، گواهی‌نامه |
| `F_AWARD` | جایزه، رتبه، best/top lab |
| `F_GUARANTEE` | تضمین، ضمانت، guarantee |
| `F_PRICE` | قیمت با تومان/ریال/یورو/دلار |
| `F_MEDICAL_OUTCOME` | ادعای نتیجهٔ درمانی یا ۱۰۰٪ موفقیت |

قرنطینه محافظه‌کارانه است: مثلاً اگر واقعاً گواهینامه دارید، باید پس از بازبینی
انسانی متن را اصلاح کنید. این عمدی است.

### قرارداد `lib/publish.mjs`

ورک‌فلو فقط این را اجرا می‌کند:

```text
node "<SOCIAL_STUDIO_ROOT>/lib/publish.mjs" --post "<postId>" --platform "<platformId>" [--dry-run]
```

اسکریپت باید **یک خط JSON** روی stdout چاپ کند:

```json
{"ok":true,"externalId":"urn:li:share:123","url":"https://www.linkedin.com/feed/update/urn:li:share:123","dryRun":false}
```

در خطا:

```json
{"ok":false,"error":"401 invalid token","retryable":true}
```

خروجی غیرصفر هم شکست محسوب می‌شود. اسکریپت خودش هم باید `runtime/PAUSED` و
`runtime/DRY_RUN` را چک کند؛ این ورک‌فلو defense in depth دارد، نه جایگزین.

### رویدادهای `runtime/audit.jsonl`

`planner.picked`، `generator.drafted`، `generator.failed`،
`generator.parse_failed`، `validator.validated`، `validator.quarantined`،
`approval.requested`، `approval.approved`، `approval.rejected`،
`approval.snoozed`، `approval.edit_requested`، `approval.denied`،
`approval.payload_changed`، `publisher.prepared`، `publisher.prepared_dry_run`،
`publisher.published`، `publisher.dry_run`، `publisher.failed`،
`publisher.skipped`، `publisher.halted`، `publisher.approval_invalidated`،
`verifier.verified`، `verifier.failed`، `verifier.unverified`،
`verifier.retry`، `digest.sent`، `backup.completed`، `guardian.checked`.

هر خط یک JSON مستقل است و هیچ‌وقت بازنویسی یا حذف نمی‌شود.

---

## ۵. ایمنی: چطور کار می‌کند

| کنترل | رفتار |
|---|---|
| `runtime/PAUSED` | همهٔ ورک‌فلوهای تولید/انتشار/تأیید متوقف می‌شوند. ناشر قبل از هر ارسال دوباره چک می‌کند؛ اگر وسط کار ساخته شود، نتیجه `failed` با دلیل `PAUSED` ثبت می‌شود |
| `runtime/DRY_RUN` | آداپتور با `--dry-run` صدا زده می‌شود. شاخهٔ تلگرام بومی اصلاً ارسال نمی‌کند و فقط شبیه‌سازی ثبت می‌کند. وضعیت `published` نمی‌شود |
| گارد پیش از ارسال | در هر شاخهٔ ناشر، یک Code node درست قبل از ارسال دوباره `PAUSED`/`DRY_RUN` را می‌خواند. اگر `PAUSED` باشد با خطای صریح متوقف می‌شود |
| هش تأیید | `sha256` محتوای متعارف. اگر یک کاراکتر عوض شود، ناشر پست را به `validated` برمی‌گرداند و تأیید را باطل می‌کند |
| Idempotency | `sha256(postId + platform + payloadHash)`؛ نتیجهٔ موفق تکراری ارسال نمی‌شود |
| سقف روزانه/هفتگی | از `caps.perDay` و `caps.perWeek`؛ در ناشر و در نگهبان |
| فهرست مالک | اگر `TELEGRAM_OWNER_ID` خالی باشد، تأیید بسته است. کلیک دیگران رد و audit می‌شود |
| انتظار ویرایش | بعد از «ویرایش»، پیام تازه فقط وقتی ارسال می‌شود که هش محتوا واقعاً عوض شده باشد |
| قرنطینه | هیچ پست ردشده‌ای حذف نمی‌شود؛ در `quarantine/` با دلیل کامل می‌ماند |
| پشتیبان | حذف فقط داخل `runtime/backups/` و با بررسی مسیر؛ فایل زنده هرگز حذف نمی‌شود |

### ساخت و حذف کلید توقف

```powershell
# توقف فوری
New-Item -ItemType File -Path "E:/Dental Lab Management/tools/social-studio/runtime/PAUSED"

# ادامه
Remove-Item "E:/Dental Lab Management/tools/social-studio/runtime/PAUSED"

# حالت آزمایشی
New-Item -ItemType File -Path "E:/Dental Lab Management/tools/social-studio/runtime/DRY_RUN"
```

---

## ۶. تست دستی هر ورک‌فلو

برای هر مورد: ورک‌فلو را باز کنید، روی **Execute Workflow** بزنید و خروجی آخرین
نود را ببینید. سپس فایل مربوطه را بررسی کنید.

### 00 — نگهبان

1. اجرا کنید.
2. `runtime/health.json` باید ساخته شود با `ok:true` و `paused:false`.
3. فایل `runtime/PAUSED` را بسازید و دوباره اجرا کنید؛ باید `paused:true` و
   شاخهٔ «⛔ همه شاخه‌ها متوقف» فعال شود.
4. `PAUSED` را حذف کنید.

### 01 — برنامه‌ریز

1. یک پست با `state:"idea"` و `dueAt` فردا و `platforms:["linkedin-company"]` اضافه کنید.
2. اجرا کنید؛ باید `picked:1` و `pendingState:"drafted"` ببینید.
3. دوباره اجرا کنید؛ باید `picked:0` باشد.

### 02 — مولد

1. `LLM_BASE_URL`، `LLM_MODEL` و در صورت نیاز `LLM_API_KEY` را ست کنید.
2. برای تست ارزان، یک سرور محلی سازگار با OpenAI یا مدل کوچک بگذارید.
3. اجرا کنید؛ فایل `content/drafts/<id>.json` باید ساخته شود و پست `drafted` شود.
4. برای تست خطا، `LLM_BASE_URL` را عمداً غلط بگذارید. اجرا باید **قرمز** شود،
   نه اینکه بی‌صدا رد شود.

### 03 — اعتبارسنج

1. یک پست `drafted` با متن خالی بسازید؛ باید `quarantined` با
   `LOCALE_MISSING_FA` شود.
2. کلمهٔ «تضمین» را به متن اضافه کنید؛ باید `FORBIDDEN:F_GUARANTEE` بگیرد.
3. فایل `quarantine/<id>-....json` را ببینید.
4. پست معتبر باید `validated` شود.

### 04 — تأیید

1. `TELEGRAM_OWNER_CHAT_ID` و `TELEGRAM_OWNER_ID` را ست کنید.
2. یک پست `validated` بسازید و اجرا کنید.
3. پیام باید با تصویر (اگر دارایی تصویری دارد) و چهار دکمه بیاید.
4. «تأیید» را بزنید؛ در `runtime/audit.jsonl` باید `approval.approved` و هش ببینید.
5. «تعویق» را روی یک پست دیگر بزنید؛ `snoozeUntil` باید یک ساعت جلو برود.

> برای دریافت کلیک در سیستم محلی، n8n باید از اینترنت قابل دسترسی باشد:
> `n8n start --tunnel` یا یک دامنهٔ HTTPS. بدون آن، پیام ارسال می‌شود اما کلیک
> به ورک‌فلو نمی‌رسد.

### 05 — ناشر

1. `runtime/DRY_RUN` را بسازید.
2. یک پست را تأیید کنید (از مسیر ۰۴).
3. اجرا کنید؛ باید خروجی `publish.mjs` را در execution ببینید و وضعیت پست
   `approved` بماند.
4. `DRY_RUN` را حذف کنید و با یک حساب آزمایشی واقعی تست کنید.
5. بعد از موفقیت باید `state:"published"` و `publish.results[].externalId` پر شود.

### 06 — بازبین

1. یک پست `published` با نتیجهٔ موفق و `externalId` بسازید.
2. اگر پلتفرم `verify` دارد، آدرس ساخته می‌شود و `2xx` → `verified`.
3. اگر ندارد → `published-unverified`.

### 07 — خلاصه

1. اجرای دستی.
2. پیام فارسی باید در چت مالک بیاید و اعداد با `audit.jsonl` امروز بخواند.
3. اگر `audit.jsonl` خالی باشد، اعداد صفر و صف واقعی تقویم نمایش داده می‌شود.

### 08 — پشتیبان

1. اجرای دستی.
2. `runtime/backups/<YYYY-MM-DD>/content/calendar.json`، `audit.jsonl` و
   `manifest.json` باید وجود داشته باشند.
3. یک پوشهٔ قدیمی‌تر از ۱۴ روز بسازید و دوباره اجرا کنید؛ باید حذف شود.
4. مطمئن شوید `content/calendar.json` و `runtime/audit.jsonl` دست‌نخورده‌اند.

---

## ۷. عیب‌یابی

| نشانه | علت احتمالی | راه‌حل |
|---|---|---|
| `ماژول داخلی «fs» ... مجاز نیست` | `NODE_FUNCTION_ALLOW_BUILTIN` ست نشده | env را ست و n8n را ری‌استارت کنید |
| `فایل پیدا نشد: .../config/platforms.json` | مسیر ریشه غلط است | `SOCIAL_STUDIO_ROOT` را بررسی کنید |
| `TELEGRAM_OWNER_CHAT_ID تنظیم نشده` | env خالی است | شناسهٔ چت را از `@userinfobot` بگیرید |
| پیام تأیید می‌آید ولی دکمه کار نمی‌کند | webhook تلگرام به n8n نمی‌رسد | `--tunnel` یا HTTPS |
| پست بعد از تأیید منتشر نمی‌شود | هش عوض شده یا سقف پر است | `runtime/health.json` و `publish.results` را ببینید؛ دلیل در audit است |
| پست در `failed` ماند و باید دوباره تلاش شود | ناشر فقط `approved` را برمی‌دارد | خطا را رفع کنید، سپس `state` را دستی به `approved` برگردانید |
| پست در `publishing` گیر کرده | اجرا وسط کار قطع شده | بعد از `PUBLISH_INFLIGHT_TIMEOUT_MINUTES` (پیش‌فرض ۳۰) خودش به `approved` برمی‌گردد |
| `JSON نامعتبر ...` در مولد | مدل خروجی معتبر نداد | `LLM_JSON_MODE` را خاموش/روشن کنید یا مدل را عوض کنید |
| همه‌چیز سبز است ولی هیچ اتفاقی نمی‌افتد | `runtime/PAUSED` یا `DRY_RUN` باقی مانده | فایل‌ها را بررسی کنید |

---

## ۸. آنچه راستی‌آزمایی نشده

- JSONها با `JSON.parse` بررسی شده‌اند و همهٔ Code nodeها با fixture واقعی
  (تقویم، پیکربندی، فایل دارایی، پاسخ LLM ساختگی) اجرا شده‌اند؛ اما **import
  داخل یک نمونهٔ زندهٔ n8n** انجام نشده، چون نیاز به سرور طولانی‌عمر داشت.
- نام پارامتر نودها از پکیج نصب‌شدهٔ `n8n-nodes-base@2.49.5` خوانده شده، ولی
  رفتار runtime تلگرام/HTTP بدون سرور واقعی تست نشده است.
- `lib/publish.mjs` و `config/*.json` توسط عامل‌های دیگر ساخته می‌شوند. این
  ورک‌فلوها قراردادشان را در بخش ۴ مستند کرده‌اند؛ اگر امضای CLI عوض شود، فقط
  دستور Execute Command باید هم‌راستا شود.
- شاخهٔ تلگرام بومی فقط متن می‌فرستد. تصویر در تلگرام از مسیر آداپتور CLI
  منتشر می‌شود، مگر اینکه بعداً `sendPhoto` به همان شاخه اضافه شود.
- سقف روزانه فقط نتایجی را می‌شمارد که همین ورک‌فلوها در `publish.results`
  ثبت کرده‌اند؛ پست‌های دستی بیرون از سیستم شمرده نمی‌شوند.
- کیفیت ترجمهٔ عربی/آلمانی به مدل انتخابی وابسته است؛ اعتبارسنج فقط وجود، طول،
  فایل و ادعاهای ممنوع را قطعی بررسی می‌کند، نه کیفیت زبانی.
