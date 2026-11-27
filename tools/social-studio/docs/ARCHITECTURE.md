# Social Studio — معماری

این سند «ستون فقرات مهندسی» سیستم است: اجزا، قراردادها، محل نگهداری state،
مرز n8n و Node، و دامنه‌های خطا. `BRIEF.md` تصمیم‌های محصول را تعیین می‌کند؛
اگر جایی این سند با `BRIEF.md` تعارض داشت، `BRIEF.md` برنده است.

مخاطب: توسعه‌دهنده‌ای که باید این را بسازد، و مالکی که باید بداند چه چیزی
کجا زندگی می‌کند. `SAFETY.md` کنترل‌ها را و `OPERATIONS.md` کار روزمره را
توضیح می‌دهد. `PLAN.md` ترتیب ساخت را.

---

## ۱. اصول ثابت (invariants)

این‌ها قابل مذاکره نیستند. هر جزء معماری باید یکی از این‌ها را تقویت کند و
هیچ‌کدام نباید نقضش کند.

| # | اصل | مکانیزم اجرا | اگر نقض شود |
|---|---|---|---|
| I1 | انتشار فقط با تأیید مالک روی همان payload | `payloadHash` در `approved` + بررسی دوباره در `lib/publish.mjs` | exit 5، پست به `validated` برمی‌گردد |
| I2 | `runtime/PAUSED` بر همه‌چیز مقدم است | `lib/guard.mjs` پیش از هر فراخوانی آداپتور | exit 3، هیچ درخواست شبکه‌ای |
| I3 | سیستم هیچ‌وقت محتوای منتشرشده را ویرایش یا حذف نمی‌کند | نبودِ مسیر کد حذف/ویرایش + lint روی `allowedEndpoints` | تست قرارداد build شکست می‌خورد |
| I4 | `content/calendar.json` تنها منبع حقیقت است | مسیر CLI فقط از `lib/calendar.mjs` می‌نویسد (قفل + rename اتمیک). Code nodeهای n8n مستقیم می‌نویسند — **وضعیت: پیاده‌سازی نشده** برای مسیر n8n | نوشتن هم‌زمان دو گردش‌کار می‌تواند تغییر گم کند؛ `doctor` فایل خراب را می‌گیرد |
| I5 | درای‌ران پیش‌فرض است | `runtime/DRY_RUN` + `runtime/LIVE_ENABLED` (دو کلید) | `lib/http.mjs` درخواست واقعی نمی‌فرستد |
| I6 | هر پلتفرم یک قرارداد، افزودن پلتفرم = دادهٔ جدید | `capability` در `config/platforms.json` + یک فایل آداپتور | preflight رد می‌کند |
| I7 | هیچ راز یا draft تأییدنشده به بیرون درز نمی‌کند | توکن‌ها فقط از متغیر محیطی؛ `.gitignore` برای `runtime/` و `accounts.json` | **وضعیت: پیاده‌سازی نشده** — پوشهٔ عمومی کنترل‌شده، TTL، و اسکن راز |
| I8 | هر تغییر حالت یک خط audit دارد | `applyTransition` خط audit برمی‌گرداند و مسیر CLI آن را append می‌کند؛ Code nodeها هم audit می‌نویسند | **ناقص**: ترتیب «اول تقویم، بعد audit» است و شکاف ممکن است؛ `doctor` خط خراب/ناقص را گزارش می‌کند |

اصل I3 ناظر به «رفتار» است، نه «امکان فنی»: کد آداپتورها مجاز است فقط
`POST` ایجاد و `GET` خواندن بفرستد. هیچ اندپوینت `DELETE`/`PATCH`/`PUT` روی
یک پست موجود در allowlist نیست و `lib/http.mjs` هر متد خارج از allowlist را
قبل از ارسال رد می‌کند (بخش ۵.۲ و `SAFETY.md` بند T3).

---

## ۲. نمای کلی کامپوننت‌ها

جریان یک پست از ایده تا گزارش. مستطیل‌ها اجراکننده‌اند، فلش‌ها آرتیفکت
منتقل‌شده را نشان می‌دهند، و براکت‌ها محل ذخیره‌سازی.

```
┌───────────────────────────────────────────────────────────────────────────┐
│ content/calendar.json                                                     │
│ one record per post · one `state` field · ULID postId                     │
└──────────────────────────────────┬────────────────────────────────────────┘
                                   │  idea (no text yet)
                                   ▼
┌───────────────────────────────────────────────────────────────────────────┐
│ 1  PLANNER                  workflows/wf-01-planner.json                  │
│    selects due ideas; never writes prose (Code node)                      │
└──────────────────────────────────┬────────────────────────────────────────┘
                                   │  idea + slot (date, platform, locale)
                                   ▼
┌───────────────────────────────────────────────────────────────────────────┐
│ 2  GENERATOR                workflows/wf-02-generator.json                │
│    brief -> LLM -> content/drafts/<id>.json                               │
└──────────────────────────────────┬────────────────────────────────────────┘
                                   │  drafted
                                   ▼
┌───────────────────────────────────────────────────────────────────────────┐
│ 3  VALIDATOR                lib/guardrails.mjs + lib/limits.mjs           │
│    brand rules + platform limits -> state=validated                       │
│    builds canonical payload and payloadHash                               │
└───────────────┬───────────────────────────────────┬───────────────────────┘
                │ pass                              │ fail (any rule)
                ▼                                   ▼
┌───────────────────────────────────┐   ┌───────────────────────────────────┐
│ 4  APPROVAL                 workflows/wf-04-approval.json                 │
│    Telegram inline keyboard; approve/edit/reject/snooze                   │
│    or review/index.html offline   │   │ nothing is deleted                │
│    state = validated | quoted     │   └───────────────────────────────────┘
└───────────────┬───────────────────┘
                │  approved  (+ approverId, approvedAt, payloadHash, targets)
                ▼
┌───────────────────────────────────────────────────────────────────────────┐
│ 5  SCHEDULER                scripts/schedule.mjs                          │
│    reports due approved posts; suggests a slot (no send)                  │
└──────────────────────────────────┬────────────────────────────────────────┘
                                   │  scheduled
                                   ▼
┌───────────────────────────────────────────────────────────────────────────┐
│ 6  PUBLISHER                lib/publish.mjs + adapters/*                  │
│    guard -> allowlist http -> adapter -> publish.results                  │
└───────────────┬───────────────────────────────────┬───────────────────────┘
                │ ok                                │ error
                ▼                                   ▼
┌───────────────────────────────────┐   ┌───────────────────────────────────┐
│ state = published                 │   │ state = failed (retryable flag)   │
│ runtime/published-index.json      │   │ or publishing + unknown outcome   │
└───────────────┬───────────────────┘   └───────────────┬───────────────────┘
                ▼                                       ▼
┌───────────────────────────────────────────────────────────────────────────┐
│ 7  VERIFIER                 workflows/wf-06-verifier.json                 │
│    reads published posts; verify(); no text compare                       │
└──────────────────────────────────┬────────────────────────────────────────┘
                                   │  verified
                                   ▼
┌───────────────────────────────────────────────────────────────────────────┐
│ 8  ANALYTICS                scripts/analytics.mjs                         │
│    counts events from audit; no platform API calls                        │
│    never derives, never estimates, never invents                          │
└───────────────────────────────────────────────────────────────────────────┘

         ADAPTERS (lib/adapters/*.mjs) sit under stage 6, one file per platform
         kind: linkedin · meta · x · youtube · tiktok · telegram · pinterest ·
               threads · aparat · bale · eitaa
```

سه نکتهٔ ساختاری که از این نمودار می‌آید:

1. **تأیید در مسیر انتشار نیست.** تأیید یک رکورد در `calendar.json` می‌نویسد؛
   انتشار بعداً آن رکورد را می‌خواند. بنابراین قطعی تلگرام انتشار پست‌های
   قبلاً تأییدشده را متوقف نمی‌کند (بخش ۱۰.۲).
2. **اعتبارسنجی یک تابع خالص است.** ورودی: draft + config. خروجی: payload
   canonical + hash. نه شبکه، نه ساعت سیستم، نه تصادف. برای همین قابل تست است.
3. **آداپتورها فقط لبهٔ شبکه‌اند.** هیچ آداپتوری state را تغییر نمی‌دهد، caps
   را چک نمی‌کند، یا تأیید را نمی‌خواند. این‌ها کار publisher است. اگر منطق
   ایمنی داخل آداپتور تکرار شود، هر پلتفرم جدید یک حفرهٔ جدید است.

---

## ۳. نقشهٔ فایل‌ها و جریان داده

```
content/
  calendar.json                   منبع واحد حقیقت (version، updatedAt، posts[])
  drafts/<name>.json              پیش‌نویس چهارزبانه؛ خروجی generator
  assets/                         رسانهٔ نهایی + README
config/
  platforms.json                  ۱۳ پلتفرم: limits، caps، adapter، defaultLocale
  accounts.json                   اسلات حساب + expectedIdentity (از accounts.example.json ساخته می‌شود)
  accounts.example.json           فقط نمونه، بدون راز
  guardrails.json                 forbiddenPatterns + pricePolicy + factsPolicy + localeRules
  calendar-policy.json            timezone، maxPostsPerDayGlobal، minGapMinutes، postingWindows، approval.expireHours
  catalog.json                    قیمت‌های مجاز (تنها منبع قیمت)
  facts.json                      اعداد تأییدشده + verifiedAt (هر عدد یک رکورد)
  brand.json                      املای برند، hashtagهای مجاز، latinAllowed
lib/
  guard.mjs                       تنها نقطهٔ تصمیم ایمنی (PAUSED/DRY_RUN/LIVE_ENABLED/مقصد)
  http.mjs                        تنها لایهٔ شبکه: allowlist + backoff + dry بدون سوکت
  calendar.mjs                    تنها نویسندهٔ calendar.json (قفل + fsync + rename)
  state.mjs                       جدول گذار حالت‌ها + ساخت خط audit
  canonical.mjs                   JSON کانونیک + sha256
  idempotency.mjs                 buildPayload، payloadHashOf، ایندکس انتشار
  guardrails.mjs                  قواعد G01..G15 در حد پیاده‌شده
  limits.mjs                      سقف متن/رسانه/ویدیو/نسبت هر پلتفرم
  text-count.mjs                  شمارندهٔ utf16 | grapheme | x-weighted
  publish.mjs                     CLI انتشار (تنها مسیر انتشار واقعی)
  queue.mjs                       re-export سازگاری از calendar.mjs
  guard.selftest.mjs              اثبات دروازهٔ ایمنی با آداپتور جعلی
  adapters/*.mjs                  ۹ فایل آداپتور برای ۱۳ پلتفرم
review/
  review.mjs                      ساخت صفحه / --serve / --from-file
  index.html                      صفحهٔ ساخته‌شده (هر اجرا بازنویسی می‌شود)
runtime/                          (gitignored) دادهٔ کاری
  PAUSED  DRY_RUN  LIVE_ENABLED   سه کلید امنیتی (SAFETY.md بند D1)
  audit.jsonl                     append-only، یک خط JSON به ازای هر رویداد
  published-index.json            ایندکس یکتاسازی انتشار (version + entries[])
  runs/<runId>/requests.jsonl     شواهد هر درخواست dry-run
  approvals/                      تصمیم‌های صفحهٔ مرور + decisions.jsonl
  targets/<platformId>.confirmed  مجوز اولین انتشار واقعی هر مقصد
  locks/calendar.lock             قفل نوشتن تقویم
  health.json                     آخرین خروجی بررسی guardian
  backups/<YYYY-MM-DD-HHmm>/      پوشهٔ پشتیبان + manifest.json
scripts/                          CLI؛ فهرست کامل و وضعیت در بخش ۹
workflows/                        ۹ گردش‌کار n8n
quarantine/                       در طراحی: خروجی قواعد ردشده (در کد فعلی نوشته نمی‌شود — بخش ۹)
```

تفاوت‌های عمدی با طراحی اولیه (جزئیات در بخش ۹): شمارندهٔ `caps/`، پوشهٔ
`cooldown/`، `stuck/`، `incidents/`، `public/` و `published.jsonl` وجود
ندارند. سقف‌ها از خود `calendar.json` شمرده می‌شوند، یکتاسازی در
`published-index.json` است، و شواهد هر اجرا در `runs/<runId>/` می‌ماند.

قواعد نام‌گذاری که نباید شکسته شوند:

- `postId` در پیاده‌سازی فعلی یک **slug تاریخ‌دار** است
  (`2026-12-01-case-story`) با الگوی `^[A-Za-z0-9][A-Za-z0-9_-]{0,63}$`؛
  همان الگویی که `review/review.mjs` و `scripts/approve.mjs` می‌پذیرند.
  طراحی اولیه ULID بود (مرتب بر اساس زمان، بدون هماهنگی)؛ چون یک نویسنده
  وجود دارد و slug برای مالک خواناتر است، ULID استفاده نمی‌شود.
- شناسهٔ پست **پس از ساخت تغییر نمی‌کند**؛ ویرایش متن و رسانه همان شناسه
  را نگه می‌دارد و فقط payload و هش را عوض می‌کند.
- `asset` در عمل با `filePath` (و در صورت وجود `sha256`) در payload
  ثبت می‌شود. محاسبهٔ `sha256` رسانه و نام‌گذاری content-addressed
  **وضعیت: پیاده‌سازی نشده** است؛ در نتیجه تغییر بایت‌های یک فایل با همان
  مسیر، به‌تنهایی هش را باطل نمی‌کند و باید دستی بازتولید شود (بخش ۹).
- همهٔ زمان‌ها در فایل‌ها **UTC ISO-8601** (`2026-11-25T09:30:00Z`).
  نمایش برای مالک با `Asia/Tehran`. ایران از ۲۰۲۲ ساعت تابستانی ندارد، اما
  کد نباید به این واقعیت تکیه کند؛ تبدیل فقط با `Intl` و `timeZone` انجام
  می‌شود.

---

## ۴. مدل داده

### ۴.۱ `content/calendar.json`

شکل واقعی فایل یک شیء با `version` و `posts[]` است. **هر پست از `idea`
شروع می‌شود** و در آن لحظه فقط `briefFa` دارد — ایدهٔ خام، بدون متن آماده،
بدون قیمت و بدون آمار. `payload` و در نتیجه `payloadHash` فقط پس از
`drafted` به وجود می‌آیند. نمونهٔ واقعیِ بذر (ساخته‌شده):

```jsonc
{
  "version": 1,
  "noteFa": "تقویم تنها جای پست‌هاست… briefFa یک ایدهٔ خام است، نه متن آماده…",
  "updatedAt": "2026-11-25T09:00:00+03:30",
  "posts": [
    {
      "id": "2026-12-01-case-story",
      "briefFa": "پرونده‌ای که سه هفته بعد برگشت…",
      "contentType": "case-story",
      "targets": ["linkedin-personal", "linkedin-company", "instagram", "telegram-channel"],
      "locales": ["fa", "en", "ar", "de"],
      "scheduledAt": "2026-12-01T10:00:00+03:30",
      "state": "idea",
      "assets": [],
      "createdAt": "2026-11-25T09:00:00+03:30"
    }
  ]
}
```

پس از `drafted` و اعتبارسنجی، همان رکورد این فیلدها را می‌گیرد (نام‌ها
عیناً از `scripts/_approve-core.mjs` و `lib/state.mjs` است):

```jsonc
{
  "id": "2026-12-01-case-story",
  "state": "approved",
  "targets": ["linkedin-personal", "linkedin-company"],
  "locales": ["fa", "en", "ar", "de"],
  "locale": "fa",
  "texts": { "fa": { "text": "…", "hashtags": [], "altText": "…" },
             "en": { "text": "…" }, "ar": { "text": "…" }, "de": { "text": "…" } },
  "payload": {                       // فقط بعد از drafted؛ ورودی هش تأیید
    "v": 1,
    "postId": "2026-12-01-case-story",
    "targets": [                     // مرتب بر اساس platformId
      { "platformId": "linkedin-company", "locale": "en",
        "text": "…", "hashtags": [], "link": null, "firstComment": null,
        "media": [ { "index": 0, "role": "image", "sha256": "", "mime": "image/jpeg",
                     "width": 1080, "height": 1350, "durationMs": null, "alt": "…" } ],
        "accountIdentity": "urn:li:organization:1234567" }
    ]
  },
  "approval": {
    "approvalId": "apr_20261124T180211",
    "approverId": "owner:hiroy",
    "channel": "review-local",       // یا telegram
    "via": "scripts/approve.mjs",
    "approvedAt": "2026-11-24T18:02:11Z",
    "expiresAt": "2026-11-27T18:02:11Z",   // calendar-policy: approval.expireHours (پیش‌فرض ۷۲)
    "payloadHash": "sha256:9f2c…",
    "hashVersion": 1,
    "payloadHashSource": "payload",
    "targets": ["linkedin-company", "linkedin-personal"],
    "locales": ["en", "fa"],
    "note": null,
    "usedByRunId": null,
    "payloads": { "linkedin-company": "…", "linkedin-personal": "…" }  // هش per-platform برای lib/publish
  },
  "publishedAt": "2026-11-25T09:30:04Z",
  "remoteId": "urn:li:share:7291…",
  "history": [ { "at": "…", "from": "validated", "to": "quoted", "actor": "owner:hiroy", "reason": "…" },
               { "at": "…", "from": "quoted", "to": "approved", "actor": "owner:hiroy", "reason": "…" } ]
}
```

سه قاعده که از کد می‌آید و باید حفظ شود:

1. **هر مقصد یک هش دارد و یک هش کلی هم هست.** `approval.payloads[platformId]`
   همان چیزی است که `lib/publish.mjs` می‌سنجد؛ `approval.payloadHash` هش
   ساختار `payload` است. هر دو باید با وضعیت فعلی بخوانند.
2. **`accountIdentity` اجباری است.** اگر شناسهٔ حساب در `accounts.json`
   خالی یا نمونه (`REPLACE_WITH_…`) باشد، تأیید انجام نمی‌شود؛ وگرنه
   تأیید، مقصد را قفل نمی‌کرد.
3. **`approval.payloads` اختیاری است و فقط وقتی ساخته می‌شود که `texts`
   وجود داشته باشد.** پستی که `texts` ندارد فقط هش کلی می‌گیرد و
   انتشارکننده باید همان payload را بسنجد.

نتیجهٔ هر مقصد جداگانه ثبت می‌شود، ولی نه در `publishes[]` بلکه در
`publish.results[]` که گردش‌کار `wf-05-publisher` می‌نویسد:

```jsonc
"publish": {
  "attempts": 1,
  "inFlight": { "at": "2026-11-25T09:30:00Z", "runId": "…", "platforms": ["linkedin-company"] },
  "results": [
    { "platform": "linkedin-company", "at": "2026-11-25T09:30:04Z", "ok": true, "dryRun": false,
      "externalId": "urn:li:share:7291…", "url": "https://www.linkedin.com/…",
      "error": "", "idempotencyKey": "…", "payloadHash": "…", "retryable": true, "runId": "…" }
  ],
  "lastError": null, "lastErrorAt": null, "retryable": true
}
```

قاعده: `state` پست نمایندهٔ «آخرین تصمیم» است و می‌تواند از موفقیت یک مقصد
عقب‌تر بماند. `publish.results[]` حقیقت هر مقصد است؛ اگر یکی از نتایج
شکست خورده باشد، وضعیت پست `failed` می‌شود حتی اگر مقصد دیگری موفق شده
باشد. `lib/publish.mjs` مسیر CLI همین را در `state` و `history[]` ثبت
می‌کند و `publish.results[]` را نمی‌نویسد.

### ۴.۲ گذارهای مجاز

گذارها در `lib/state.mjs` تعریف شده‌اند و همان‌جا اعمال می‌شوند. جدول
زیر **دقیقاً** محتوای `TRANSITIONS` است؛ هیچ حالت دیگری مجاز نیست.

| از | به | توضیح |
|---|---|---|
| `idea` | `drafted`, `quarantined`, `archived` | generator |
| `drafted` | `validated`, `idea`, `quarantined`, `archived` | validator؛ برگشت به idea وقتی بریف بازنویسی شود |
| `validated` | `quoted`, `drafted`, `quarantined`, `archived` | validator؛ **`validated → approved` مجاز نیست** |
| `quoted` | `approved`, `validated`, `quarantined`, `archived` | owner |
| `approved` | `scheduled`, `validated`, `quarantined`, `archived` | publisher/scheduler |
| `scheduled` | `publishing`, `approved`, `quarantined`, `archived` | publisher |
| `publishing` | `published`, `failed`, `quarantined` | publisher؛ بازگشت به `scheduled` یا `approved` **مجاز نیست** |
| `published` | `verified`, `archived` | verifier / owner |
| `verified` | `archived` | owner |
| `failed` | `drafted`, `publishing`, `quarantined`, `archived` | owner / retry |
| `quarantined` | `drafted`, `archived` | owner پس از اصلاح |
| `archived` | — | ترمینال |

**زنجیرهٔ تأیید سه‌گانه است:** `validated → quoted → approved`.
`scripts/_approve-core.mjs` هر دو گذار را پشت‌سرهم انجام می‌دهد و هر دو
را در audit ثبت می‌کند (اولی با `chainedFor: "approval"`، دومی
`approval.granted`). بنابراین «تأیید» یک پرش نیست، یک زنجیرهٔ مستند است.
تست `contract-test --docs` و `smoke.mjs` همین زنجیره را انتظار دارند.

`archived` ترمینال است. پستی که `archived` شده هرگز به چرخه برنمی‌گردد؛
نسخهٔ جدید = `postId` جدید.

### ۴.۳ `runtime/` — آرتیفکت‌های اجرا

| مسیر | محتوا | چه‌کسی می‌نویسد | چه‌کسی می‌خواند |
|---|---|---|---|
| `audit.jsonl` | هر رویداد حالت، ایمنی و تصمیم | `lib/calendar.mjs` از طرف همه | `status.mjs`، `doctor.mjs`، `report-weekly.mjs` |
| `published-index.json` | `{version, entries:[{key, postId, platformId, payloadHash, remoteId, url, at}]}` | `lib/idempotency.mjs` | publisher پیش از هر ارسال، `reconcile.mjs` |
| `runs/<runId>/requests.jsonl` | یک خط به ازای هر درخواست؛ در dry-run `simulated:true` | `lib/http.mjs` | `prove-dryrun.mjs`، بررسی دستی |
| `approvals/<postId>.json` + `decisions.jsonl` | تصمیم صفحهٔ مرور آفلاین | `review/review.mjs` | `scripts/approve.mjs`/گردش‌کار تأیید |
| `targets/<platformId>.confirmed` | مجوز اولین انتشار واقعی | `scripts/confirm-target.mjs` | `lib/guard.mjs` |
| `locks/calendar.lock` | `{pid, at, host, ttlMs}` | هر نویسندهٔ تقویم | `lib/calendar.mjs` |
| `health.json` | خروجی آخرین بررسی guardian | `wf-00-guardian` | `launch.mjs`، مالک |
| `backups/<YYYY-MM-DD-HHmm>/` | کپی `content/` + `audit.jsonl` + `manifest.json` | `scripts/backup.mjs` | `scripts/restore.mjs` |

`audit.jsonl` فقط append می‌شود و چرخش خودکار ندارد؛ هیچ اسکریپت چرخش
(rotation) در کد فعلی نیست (بخش ۹). `published-index.json` اتمیک
بازنویسی می‌شود و هر رکورد یک `key` یکتا دارد.

---

## ۵. قرارداد آداپتور

هدف: افزودن پلتفرم جدید یک فایل جدید + یک ردیف در `config/platforms.json`،
بدون دست‌زدن به publisher، scheduler، validator یا workflowها.

### ۵.۱ قرارداد پیاده‌شده

هر آداپتور یک ماژول ESM در `lib/adapters/` است که فقط سه چیز صادر می‌کند:
`kind`، `allowedEndpoints` و دو تابع `publish`/`verify`. هیچ آداپتوری
`fetch` ندارد؛ تنها راه شبکه، کلاینتی است که publisher تزریق می‌کند.

```ts
// lib/adapters/<kind>.mjs — آنچه واقعاً پیاده شده است
export const kind: string;                    // 'linkedin' | 'meta' | 'x' | …
export const allowedEndpoints: EndpointRule[];

export async function publish(input: {
  post: Post;          // رکورد تقویم یا پیش‌نویس؛ آداپتور فقط می‌خواند
  account: Account;    // از config/accounts.json + توکن از متغیر محیطی
  dryRun: boolean;     // true یعنی پاسخ ساختگی، بدون سوکت
  http: HttpClient;    // از lib/http.mjs؛ allowlist+dry-run+backoff همین‌جاست
}): Promise<PublishResult>;

export async function verify(input: {
  remoteId: string;
  account: Account;
  http: HttpClient;
}): Promise<VerifyResult>;

interface EndpointRule {
  method: 'GET' | 'POST' | 'PUT';   // PUT فقط برای آپلود امضاشده
  host?: string;                    // تطبیق دقیق هاست
  hostSuffix?: string;              // مثال: ".licdn.com"
  hostPattern?: string;             // regex روی هاست
  pathPrefix?: string;              // پیشوند مسیر
  pathPattern?: string;             // regex روی pathname+search
  purpose?: 'read' | 'create' | 'upload' | 'insights';
}

interface PublishResult {
  ok: boolean;
  remoteId?: string;                 // شناسهٔ پلتفرم
  url?: string;                      // لینک عمومی، اگر پلتفرم بدهد
  warnings?: string[];
  raw?: unknown;                     // پاسخ پلتفرم، بدون راز
  error?: { code: string; messageFa: string; retryable?: boolean };
}

interface VerifyResult {
  ok: boolean;
  verified?: boolean;
  remoteId?: string;
  url?: string;
  error?: { code: string; messageFa: string };
}
```

**قواعد تطبیق allowlist (در `lib/http.mjs`، نه در آداپتور):** فقط
`https`؛ فقط `GET`/`POST`/`PUT`؛ مسیری که با
`/(^|\/)(delete|remove|update|edit|promote|ads?|billing|subscribe)(\/|$)/i`
بخواند حتی اگر در allowlist باشد رد می‌شود؛ هر قاعده باید هاست و مسیر
داشته باشد، وگرنه خود allowlist نامعتبر است (exit 2). قواعدی که آداپتور
صادر می‌کند بر `platforms.json` مقدم‌اند.

**اعضایی که طراحی شده‌اند و در کد نیستند** — این‌ها بخشی از قرارداد
آینده‌اند و نبودشان در بخش ۹ ثبت شده است:

| عضو طراحی‌شده | نقش | وضعیت |
|---|---|---|
| `prepare` / `execute` / `finalize` | جداکردن ساخت درخواست از ارسال، برای تست بدون شبکه | **وضعیت: پیاده‌سازی نشده** — ساخت و ارسال درون `publish` است |
| `whoami` | تأیید زندهٔ هویت حساب پیش از هر انتشار | **وضعیت: پیاده‌سازی نشده** — هویت فقط از `accounts.json` اعلام و در هش تأیید قفل می‌شود |
| `findRecent` | جست‌وجوی پست‌های اخیر برای reconcile | **وضعیت: پیاده‌سازی نشده** — `reconcile.mjs` فقط توکنِ «منتشر نشد» را می‌پذیرد |
| `insights` | شمارنده‌های آنالیتیکس پلتفرم | **وضعیت: پیاده‌سازی نشده** — هیچ آداپتور insights ندارد |
| `limits.altTextRequired` / `minWidthPx` / `mediaBytesMax` | سقف‌های دقیق رسانه | **وضعیت: پیاده‌سازی نشده** — `limits.mjs` فقط chars/hashtagMax/mediaCount/videoSeconds/aspectRatios را می‌سنجد |
| `limits.publicMediaUrlRequired` | قید preflight برای IG/Threads/Pinterest | **وضعیت: پیاده‌سازی نشده** — آداپتور متا هنگام ارسال `IG_PUBLIC_URL_REQUIRED` می‌دهد، نه در اعتبارسنجی |
| `verificationMode` | اعلام «api» یا «link-only» در capability | **وضعیت: پیاده‌سازی نشده** |

### ۵.۲ ده قاعدهٔ آداپتور

1. **آداپتور هرگز `fetch` صدا نمی‌زند.** همهٔ درخواست‌ها از `http` تزریقی
   می‌روند و `lib/http.mjs` تنها جایی است که سوکت باز می‌شود. این قاعده با
   `contract-test` (بند ۶) تست می‌شود. **خالص‌بودن کامل** (`prepare` بدون
   `Date.now`/`Math.random`) بخشی از قرارداد آینده است و
   «وضعیت: پیاده‌سازی نشده» دارد؛ در کد فعلی ساخت بدنه و ارسال درهم‌اند.
2. هیچ آداپتوری `calendar.json` را نمی‌خواند و نمی‌نویسد؛ پست را به‌صورت
   شیء می‌گیرد و نتیجه را برمی‌گرداند. این قاعده پیاده شده است.
3. هیچ آداپتوری `PAUSED`، `DRY_RUN`، caps یا تأیید را چک نمی‌کند؛
   `lib/publish.mjs` و `lib/http.mjs` این کار را می‌کنند. (استثنای
   مستندشده: گردش‌کار `wf-05-publisher` پیش از صدا زدن CLI همان دو فایل
   را دوباره می‌سنجد — بخش ۸.۴.) این قاعده پیاده شده است.
4. `allowedEndpoints` فهرست بسته است: متد + هاست + پیشوند/الگوی مسیر.
   `lib/http.mjs` آن را تطبیق می‌دهد و هر چیز دیگر
   `E_ENDPOINT_NOT_ALLOWED` می‌گیرد. اگر آداپتور فهرست خودش را صادر کند،
   همان بر `platforms.json` مقدم است. این allowlist هم‌زمان ضامن «هیچ
   اندپوینت پرداختی/تبلیغاتی/حذفی فراخوانی نمی‌شود» است.
5. `publish` یعنی «ایجاد» (و `PUT` فقط برای آپلود امضاشده). مجموعهٔ متد
   مجاز `GET | POST | PUT` است؛ `DELETE`/`PATCH` حتی در allowlist هم
   رد می‌شوند و مسیرهای `delete|remove|update|edit|promote|ads|billing|
   subscribe` هم فیلتر می‌شوند.
6. هر آداپتور `retryable` را صادقانه پر می‌کند: `429`، `5xx`، timeout و
   `ECONNRESET` قابل تکرار؛ `400/401/403/404/422` و خطاهای محتوا
   غیرقابل تکرار. توجه: تلاش مجددِ 429/5xx داخل `lib/http.mjs` انجام
   می‌شود (۵ تلاش، backoff نمایی، احترام به `Retry-After`)، پس آداپتور
   معمولاً پاسخ نهایی را می‌بیند.
7. **هویت حساب پیش از انتشار باید تأیید شود** و `identityValue` با
   `expectedIdentity` بخواند؛ نابرابری یعنی `E_IDENTITY_MISMATCH` و توقف.
   وضعیت فعلی: **وضعیت: پیاده‌سازی نشده** به‌صورت فراخوانی زنده (`whoami`).
   آنچه امروز محافظت می‌کند: شناسهٔ حساب در `accounts.json` اجباری است،
   `scripts/approve.mjs` مقدار نمونهٔ `REPLACE_WITH_…` را رد می‌کند، و
   `accountIdentity` داخل payload و هش تأیید قفل می‌شود. یعنی مقصد
   «اعلام و قفل» می‌شود، نه «زنده تأیید».
8. اگر پلتفرم اجازهٔ خواندن پست منتشرشده را ندهد، `verify` باید نبودِ
   تأیید را صریح برگرداند و آداپتور حق ساختن «تأیید جعلی» ندارد.
   `capability.verificationMode` برای ثبت این تفاوت طراحی شده و
   **وضعیت: پیاده‌سازی نشده** است؛ در حال حاضر هر ۹ آداپتور `verify`
   دارند و نتیجهٔ آن‌ها باورپذیر است، اما برچسب «link-only» وجود ندارد.
9. `findRecent` (جست‌وجوی پست‌های اخیر همان حساب) برای reconcile خودکار
   لازم است. **وضعیت: پیاده‌سازی نشده**؛ به همین دلیل `reconcile.mjs`
   هیچ جست‌وجوی خودکاری نمی‌کند و تصمیم «منتشر شد/نشد» را با توکن انسانی
   می‌گیرد. این محدودیت عمدی است، نه فراموشی: پست تکراری بدتر از پست
   دیرتر است.
10. نسخهٔ API و مقادیر متغیر باید در config بمانند، نه در کد. وضعیت فعلی
    **ناقص** است: `LinkedIn-Version` در `lib/adapters/linkedin.mjs`
    ثابت (`202506`) است و `config/versions.json` وجود ندارد. قاعده
    باقی می‌ماند چون بستن نسخهٔ API یک رخداد عادی است و اصلاحش نباید
    انتشار کد باشد.

### ۵.۳ payload canonical

`payloadHash` روی این ساختار محاسبه می‌شود (قواعد دقیق canonicalization در
`SAFETY.md` بند A4 آمده است؛ اینجا فقط شکل داده):

```ts
interface CanonicalPayload {
  v: 1;                                   // نسخهٔ canonicalization
  postId: string;
  targets: Array<{
    platformId: string;                   // "linkedin-company" (شناسهٔ platforms.json)
    locale: Locale;
    text: string;
    hashtags: string[];
    link: string | null;
    firstComment: string | null;
    media: Array<{
      index: number;
      role: 'image' | 'video';
      sha256: string;                      // ممکن است خالی باشد؛ محاسبهٔ اجباری پیاده نشده
      mime: string;
      width: number; height: number; durationMs: number | null;
      alt: string;
    }>;
    accountIdentity: string;              // از accounts.json، برای قفل‌کردن مقصد
  }>;
}
```

آنچه **در hash نیست**: `state`، `publishAt`، `approverId`، `runId`،
`attempt`، `platformPostId`، لاگ‌ها. دلیل: این‌ها بعد از تأیید عوض می‌شوند
و نباید تأیید را باطل کنند. آنچه **هست**: هر چیزی که به چشم مخاطب می‌رسد
و هر چیزی که مقصد را تعیین می‌کند.

### ۵.۴ مثال کامل: LinkedIn company page

`platformId = "linkedin-company"` (و `linkedin-personal` با همان آداپتور،
فقط `authorUrn` متفاوت). آداپتور: `lib/adapters/linkedin.mjs`.
جریان واقعی `publish()` — پنج گام، همه از `http.request`:

**گام ۰ — پیش‌شرط‌ها (بدون شبکه).** توکن از `account.accessToken`؛
`authorUrn` باید با `urn:li:(person|organization):` شروع شود، وگرنه
`MISSING_AUTHOR_URN`. اگر `dryRun !== false` باشد، همین‌جا
`simulated()` برمی‌گردد و هیچ سوکتی باز نمی‌شود.

**گام ۱ — تصویر (اختیاری، فقط اولی).**
`POST /rest/images?action=initializeUpload` با
`{ initializeUploadRequest: { owner: <authorUrn> } }` → `uploadUrl` و
`image`. سپس `PUT` بایت‌ها روی `uploadUrl` (میزبان امضاشده؛ در
allowlist با `hostSuffix: ".licdn.com"` پوشش داده شده). بیش از یک تصویر →
هشدار «فقط تصویر اول» و ادامه؛ کاروسل چندتصویری پیاده نشده است.

**گام ۲ — ویدیو (اختیاری).**
`POST /rest/videos?action=initializeUpload` با `fileSizeBytes`؛ اگر پاسخ
بیش از یک `uploadInstruction` بدهد، آداپتور با
`LINKEDIN_VIDEO_CHUNKING` متوقف می‌شود (آپلود چندقطعه‌ای پیاده نشده).
سپس `PUT` و `POST /rest/videos?action=finalizeUpload`.

**گام ۳ — ایجاد پست.**
`POST /rest/posts` با بدنهٔ زیر (این همان چیزی است که کد می‌سازد):

```jsonc
{
  "author": "urn:li:organization:1234567",
  "commentary": "…متن تأییدشده…",
  "visibility": "PUBLIC",
  "distribution": { "feedDistribution": "MAIN_FEED",
                    "targetEntities": [], "thirdPartyDistributionChannels": [] },
  "lifecycleState": "PUBLISHED",
  "isReshareDisabledByAuthor": false,
  "content": { "media": { "id": "urn:li:image:…", "altText": "…" } }
}
```

هدرها: `Authorization: Bearer`، `X-Restli-Protocol-Version: 2.0.0`،
`LinkedIn-Version` (در کد فعلی ثابت `202506`).

**گام ۴ — نتیجه.** شناسه از هدر `x-restli-id` (یا `data.id`) خوانده
می‌شود؛ نبودش `LINKEDIN_NO_ID` و «وضعیت باید دستی بررسی شود» است.
`url = https://www.linkedin.com/feed/update/<id>/`.

**گام ۵ — verify.** `GET /rest/posts/{remoteId}`. این آداپتور فقط
«خوانده شد» را برمی‌گرداند و متن را مقایسه نمی‌کند؛ مقایسهٔ متن در کد فعلی
**وضعیت: پیاده‌سازی نشده** است (بخش ۹).

تفاوت با سند طراحی: `prepare`/`execute`/`finalize` وجود ندارند و
`whoami` هم صدا زده نمی‌شود. هویت مقصد از `accounts.json` می‌آید و در
هش تأیید قفل می‌شود (بند ۷ در ۵.۲).

### ۵.۵ مثال مقابل: Instagram carousel

همان قرارداد، رفتار کاملاً متفاوت. این مثال سه فرض عمومی را می‌شکند:
**رسانه باید URL عمومی HTTPS داشته باشد**، **انتشار چند مرحله‌ای است**، و
**بدون رسانه پستی وجود ندارد**.

`platformId = "instagram"` (و `facebook` با همان آداپتور
`lib/adapters/meta.mjs`). هیچ نود بومی n8n برای آن استفاده نمی‌شود.

| مرحله | کاری که کد واقعاً می‌کند | تفاوت با LinkedIn |
|---|---|---|
| ورودی | `account.accountId` = IG user id | LinkedIn از `authorUrn` استفاده می‌کند |
| رسانه | هر دارایی **باید** `publicUrl` داشته باشد؛ وگرنه `IG_PUBLIC_URL_REQUIRED` | LinkedIn بایت را خودش آپلود می‌کند |
| فرزند ۱..n | `POST /{ig-user-id}/media` با `image_url` (یا `video_url`+`media_type=REELS`) و `is_carousel_item=true` | نیاز به n فراخوانی جدا |
| والد | `POST /{ig-user-id}/media` با `media_type=CAROUSEL`, `children`, `caption` | یک container دیگر |
| انتشار | `POST /{ig-user-id}/media_publish` با `creation_id` → `mediaId` | اینجاست که پست ساخته می‌شود |
| تأیید | `verify` روی همان `mediaId` | متن مقایسه نمی‌شود؛ فقط خوانده شدن |

پیامدهای معماری که از این مقایسه می‌آید (و تفاوتشان با طراحی):

1. **یک قرارداد، دو رفتار.** هر دو آداپتور `publish/verify` دارند و یک
   publisher آن‌ها را صدا می‌زند؛ تفاوت در تعداد فراخوانی و نیاز به
   `publicUrl` است. `prepare/execute/finalize` در کد وجود ندارد.
2. **قید URL عمومی امروز جای اشتباهی است.** در طراحی، این قید باید در
   اعتبارسنجی (پیش از تأیید) اعمال شود تا خطا وقتی مالک نگاه می‌کند پیدا
   شود. در کد فعلی فقط هنگام ارسال برگردانده می‌شود
   (`IG_PUBLIC_URL_REQUIRED`). این یک **وضعیت: پیاده‌سازی نشده** است و
   هیچ اسکریپت میزبانی دارایی (`publish-assets`) هم وجود ندارد؛ پس
   `publicUrl` باید دستی تأمین شود.
3. **انتظار (poll) وجود ندارد.** برای ویدیو، `status_code` بررسی نمی‌شود
   و اگر رسانه آماده نباشد، خطای «Media not ready» به مالک برمی‌گردد.
   رفتار درست (انتظار محدود با سقف ۱۲۰ ثانیه) در طراحی آمده و
   **وضعیت: پیاده‌سازی نشده** است.
4. **کاروسل IG بدون رسانه معنا ندارد.** آداپتور برای IG با
   `MEDIA_REQUIRED` متوقف می‌شود و `limits.mjs` سقف `mediaCount` را
   می‌سنجد؛ اما بررسی MIME اجباری (JPEG) و نسبت تصویر از روی بایت فایل
   انجام نمی‌شود — نسبت از فیلد `asset.aspect` خوانده می‌شود (بخش ۹).
5. **حداکثر ۱۰ رسانه.** `media.slice(0, 10)` در کد و `mediaCount: 10` در
   config؛ هر دو هم‌سو هستند.

### ۵.۶ چک‌لیست افزودن پلتفرم جدید

1. ردیف در `config/platforms.json` با `limits`، `caps`، `adapter`،
   `defaultLocale` و `enabled`.
2. اسلات در `config/accounts.json` با `expectedIdentity`/`accountId`؛
   `accounts.example.json` را کپی کن و مقادیر نمونه را عوض کن.
3. فایل `lib/adapters/<kind>.mjs` که `kind`، `allowedEndpoints`،
   `publish` و `verify` را صادر می‌کند.
4. ردیف در ماتریس بخش ۶ همین سند؛ `enabled: false` تا وقتی تأیید نشده.
5. `node scripts/contract-test.mjs`: همهٔ آداپتورها `publish`/`verify`
   دارند، `fetch` خام ندارند و پیکربندی سالم است. (سوئیچ `--only <id>`
   وجود ندارد؛ تست کل مجموعه را می‌سنجد.)
6. `node scripts/validate.mjs --post <id> --json` برای یک پست واقعی.
7. `node lib/publish.mjs --post <id> --platform <id> --dry-run` و بعد
   `node scripts/confirm-target.mjs --platform <id> --yes` که فقط با شاهد
   `publish.dry_run` در audit کار می‌کند.
8. اگر آداپتور `publicUrl` لازم دارد (IG/Threads/Pinterest)، همین حالا
   یک URL عمومی واقعی بده و با `HEAD` تست کن؛ این قید در اعتبارسنجی
   پیاده نشده است.

## ۶. ماتریس قابلیت پلتفرم‌ها (Tier 1)

راهنما: ✓ پشتیبانی می‌شود · ✗ پشتیبانی نمی‌شود · ⚠ پشتیبانی جزئی یا نیازمند
کار اضافه. «زمان‌بندی» یعنی مکانیزم ما: `local` در همهٔ موارد، و `+native`
یعنی پلتفرم خودش هم زمان‌بندی بومی دارد که **عمداً استفاده نمی‌شود**
(بخش ۸.۵).

| پلتفرم | متن | تصویر | کاروسل | ویدیو | لینک | زمان‌بندی | نود بومی n8n | HTTP خام لازم |
|---|---|---|---|---|---|---|---|---|
| LinkedIn — personal | ✓ ۳۰۰۰ | ✓ | ⚠ multi-image | ✓ | ✓ | local | ✓ `LinkedIn` | ⚠ برای چند رسانه |
| LinkedIn — company | ✓ ۳۰۰۰ | ✓ | ⚠ multi-image | ✓ | ✓ | local | ✓ `LinkedIn` | ⚠ برای چند رسانه |
| Instagram | ✗ متن تنها¹ | ✓ JPEG | ✓ ۲–۱۰² | ✓ Reels | ✗ bio only | local | ✗ | ✓ Graph |
| Facebook Page | ✓ | ✓ | ✓ multi-photo | ✓ | ✓ | local +native | ⚠ `Facebook Graph API`³ | ✓ Graph |
| X | ✓ ۲۸۰⁴ | ✓ ۴ | ✗ | ✓ | ✓ | local | ✓ `X (Twitter)` | ⚠ آپلود رسانه |
| YouTube Shorts | ⚠ عنوان + توضیح | ⚠ thumbnail | ✗ | ✓ لازم | ✓ | local +native | ✓ `YouTube` | ⚠ thumbnail |
| Telegram channel | ✓ ۴۰۹۶ | ✓ | ✓ album ۱۰ | ✓ | ✓ | local | ✓ `Telegram` | ✗ |
| TikTok | ✓ caption ۲۲۰۰ | ✓ photo mode | ✓ ۲–۳۵ | ✓ لازم | ✗ bio only | local | ✗ | ✓ |
| Pinterest | ⚠ عنوان + توضیح | ✓ لازم | ⚠⁵ | ✓ | ✓ مقصد پین | local | ✗ | ✓ v5 |
| Threads | ✓ ۵۰۰ | ✓ | ✓ ۲–۲۰ | ✓ | ✓ | local | ✗ | ✓ graph.threads.net |

¹ Instagram از طریق Content Publishing API پست بدون رسانه نمی‌پذیرد؛
متن فقط caption است. این قید در کد هنگام **ارسال** اعمال می‌شود
(`MEDIA_REQUIRED` در آداپتور)، نه در اعتبارسنجی پیش از تأیید.

² سقف ما ۱۰ است (`mediaCount: 10` و `slice(0, 10)` در آداپتور) تا
کاروسل در همهٔ کلاینت‌ها یکدست دیده شود؛ پلتفرم بیشتر اجازه می‌دهد.

³ نود `Facebook Graph API` در n8n یک پوشش عمومی روی Graph است، نه نود
سطح‌بالا. ما از آن استفاده نمی‌کنیم؛ آداپتور `meta.mjs` مسیر HTTP مستقیم
را می‌رود.

⁴ متن X با شمارش وزنی سنجیده می‌شود (هر URL = ۲۳ کاراکتر، کاراکترهای
CJK وزن ۲). `limits.charsCounting = "x-weighted"` و شمارندهٔ مشترک در
`lib/text-count.mjs` است.

⁵ `pinterest.supports.carousel = false` و `mediaCount: 1` است؛ پست با
بیش از یک تصویر در `limits.mjs` با `CAROUSEL_UNSUPPORTED` رد می‌شود.
یعنی «چند پین جدا» تنها راه کاروسل‌مانند است.

**مهم — ستون «نود بومی n8n» قابلیت n8n را می‌گوید، نه انتخاب ما.** در
پیاده‌سازی فعلی **هر ۱۳ پلتفرم از مسیر HTTP آداپتور** می‌روند و هیچ
گردش‌کاری نود بومی LinkedIn/YouTube/X را صدا نمی‌زند. تنها استثناها:
پیام‌های تأیید و خلاصهٔ روزانه با نود `Telegram`، و شاخهٔ تلگرام در
`wf-05-publisher` که مستقیم `sendMessage` می‌زند (بخش ۸.۴ و ۹).
دلیل تغییر: آداپتور HTTP با `lib/http.mjs` تست‌پذیر و allowlist-محور است،
در حالی که نود بومی اعتبارسنجی ایمنی ما را دور می‌زند.

### Tier 2 — پلتفرم‌های ایرانی

| پلتفرم | نوع محتوا | آداپتور | نکتهٔ پیاده‌سازی |
|---|---|---|---|
| Aparat | ویدیو | `lib/adapters/aparat.mjs` | آپلود با توکن؛ `enabled: false` تا تأیید |
| Bale | متن/تصویر/ویدیو | `lib/adapters/telegram.mjs` (همان فایل) | `apiBase` از حساب؛ `hostPattern` در allowlist شامل `tapi.bale.ai` |
| Eitaa | متن/تصویر/ویدیو | `lib/adapters/telegram.mjs` (همان فایل) | همان مسیر؛ `hostPattern` شامل `eitaa.com` |

تصمیم: آداپتور تلگرام `apiBase` را از `account.apiBase` می‌خواند
(پیش‌فرض `https://api.telegram.org`). به‌این‌ترتیب Bale و Eitaa فقط
یک ردیف config + یک ردیف حساب‌اند، نه بازنویسی. هر سه در `platforms.json`
با `enabled: false` هستند تا کسی تصادفی به آن‌ها منتشر نکند.

---

## ۷. محل نگهداری state

### ۷.۱ چه چیزی کجاست

| نوع داده | محل | چرا آنجا |
|---|---|---|
| حقیقت محتوا و وضعیت پست | `content/calendar.json` | تنها چیزی که مالک و کد باید توافق داشته باشند |
| متن‌های کاری و نسخه‌های نیمه‌کاره | `content/drafts/<postId>/` | قابل ویرایش، قابل آرشیو، بیرون از منبع حقیقت |
| بایت رسانه | `content/assets/<sha256>.<ext>` | تغییرناپذیر، dedupe رایگان، hash پایدار |
| وضعیت اجرا و شواهد | `runtime/` | دورریختنی اما ضروری برای audit؛ در git نیست |
| پیکربندی رفتاری | `config/*.json` | قابل diff، قابل بازبینی، بدون راز |
| رازها | `runtime/secrets/tokens.json` (ACL محدود) یا Credential خود n8n | هرگز در repo |
| تاریخچهٔ تأیید | `runtime/audit.jsonl` | append-only، مستقل از calendar |

### ۷.۲ چرا فایل و نه دیتابیس

1. **یک کاربر.** یک مالک، یک ماشین، یک نویسنده در هر لحظه. دیتابیس برای
   هم‌نویسی چندکاربره ساخته شده؛ اینجا مسئله‌ای نیست که حلش کند.
2. **قابل حمل بودن.** کل سیستم یک پوشه است. کپی پوشه = انتقال به ماشین
   دیگر. با Docker و SQL Server، «انتقال» یک پروژهٔ جداگانه است.
3. **پشتیبان‌گیری بدیهی.** `Compress-Archive` روی یک پوشه. بازیابی =
   استخراج. هیچ `dump`/`restore` و نسخه‌های schema ندارد.
4. **قابل خواندن با Notepad.** وقتی چیزی غلط است، مالک می‌تواند فایل را باز
   کند و ببیند. این برای یک سیستم تأییدمحور که مالکش غیر‌توسعه‌دهنده است
   ارزش امنیتی دارد، نه فقط راحتی.
5. **diff در git.** تغییرات متن و قیمت قابل بازبینی هستند. دیتابیس باینری
   این را نمی‌دهد.
6. **بدون سرویس پس‌زمینه.** هیچ دیمنی برای بالا نگه‌داشتن نیست؛ اگر n8n
   بخوابد، داده سالم است.

بهای این انتخاب که آگاهانه پذیرفته شده:

- **نوشتن اتمیک اجباری است.** `lib/calendar.mjs` فقط از این مسیر می‌نویسد:
  قفل `runtime/locks/calendar.lock` (فایل `wx`، `pid`/`host`، قفل کهنه
  بعد از ۳۰ ثانیه آزاد می‌شود، انتظار حداکثر ۱۵ ثانیه) → نوشتن فایل
  موقت هم‌پوشه → `fsync` → `rename` با سه تلاش ۱۰۰ms. روی ویندوز اگر
  فایل در ویرایشگر باز باشد `EPERM` می‌دهد و پیام فارسی روشن می‌آید:
  «فایل تقویم توسط برنامهٔ دیگری باز است…». فایل موقت دور ریخته نمی‌شود.
- **هیچ فیلدی بی‌صدا گم نمی‌شود.** پیش از نوشتن، کلیدهای قبل و بعد مقایسه
  می‌شوند (`assertNoFieldLoss`)؛ اگر کلیدی حذف شود، نوشتن متوقف می‌شود.
- **بدون تراکنش بین فایل‌ها.** نوشتن calendar و audit دو عملیات جدا هستند.
  ترتیب در کد فعلی: **اول `calendar`، بعد `audit`** (در
  `scripts/_approve-core.mjs` و `lib/publish.mjs`). اگر بین این دو کرش
  شود، وضعیت پست عوض شده ولی رویدادش ثبت نشده؛ `doctor.mjs` این را
  «شکاف audit» گزارش می‌کند و هیچ‌وقت خودکار «اصلاح» نمی‌کند. طراحی اولیه
  ترتیب برعکس را ترجیح می‌داد (اول شاهد، بعد اثر)؛ این یک
  **انحراف ثبت‌شده** است: ایمنی دادهٔ اصلی حفظ می‌شود ولی ممیزی می‌تواند
  یک خط کم داشته باشد.
- **بدون ایندکس.** فیلتر بر اساس state یک پیمایش O(n) است. برای چند صد پست
  بی‌مسئله (چند میلی‌ثانیه). برای هزاران پست، شروع به درد می‌کند.

### ۷.۳ چه چیزی در مقیاس می‌شکند

| آستانه | چه می‌شکند | علامتش |
|---|---|---|
| ~۱٬۰۰۰ پست | خواندن+پارس+نوشتن کل فایل در هر اسکریپت کند می‌شود | `scripts/status.mjs` بیش از ۱ ثانیه |
| ~۲ نویسندهٔ هم‌زمان | آخرین نویسنده برنده می‌شود؛ تغییر دیگری گم می‌شود | `calendar.lock` مکرراً busy، یا تفاوت بین audit و calendar |
| ~۵٬۰۰۰ خط audit در ماه | `audit.jsonl` بزرگ و grep کند | چرخش ماهانه لازم می‌شود |
| هر زمانی | پوشه در OneDrive/Dropbox باشد | فایل‌های `.tmp` و قفل‌های نیمه‌کاره، خطای rename |
| نیاز به تأیید چندنفره از راه دور | مدل «یک مالک» پاسخ نمی‌دهد | درخواست نقش «مدیر محتوا» |

**Trigger مهاجرت، از پیش تعریف‌شده:** اگر هر یک از این‌ها رخ داد، مهاجرت
به SQLite (`runtime/studio.db`، همان schema، WAL، یک نویسنده) انجام
می‌شود — نه به SQL Server. SQLite همان مزیت «یک فایل، بدون سرویس» را
حفظ می‌کند و مشکل قفل/تراکنش را حل می‌کند. `calendar.json` به یک export
تبدیل می‌شود، پس قابلیت خواندن با Notepad از دست نمی‌رود.

**هرگز** این پوشه را در پوشهٔ همگام‌سازی ابری نگذارید. این تنها محدودیت
محیطی است که می‌تواند داده را واقعاً خراب کند.

---

## ۸. نقش n8n

### ۸.۱ قاعدهٔ حاکم

> **n8n هماهنگ می‌کند و زمان‌بندی می‌کند؛ Node اعتبارسنجی، هش و آداپتورها
> را در اختیار دارد.**

دلیل، نه سلیقه: هر منطقی که داخل نود `Code` یا expression در n8n بنشینیم،
فقط با اجرای n8n قابل تست است، در JSON بدون type-check زندگی می‌کند،
diff‌پذیر نیست و در دو نسخهٔ workflow تکرار می‌شود. هر منطقی که در
`lib/` بنشیند با `node --test` در میلی‌ثانیه تست می‌شود، در dry-run CLI
همان‌طور اجرا می‌شود که در تولید، و یک منبع حقیقت دارد.

معیار عملی: اگر کدی می‌تواند «نه» بگوید و مانع انتشار شود، جای آن `lib/`
است، نه n8n. اگر کدی فقط ترتیب و زمان را تعیین می‌کند، جای آن n8n است.

**وضعیت فعلی این قاعده:** نیمی از گردش‌کارها (`wf-00`، `wf-01`،
`wf-02`، `wf-03`، `wf-04`، `wf-08`) منطق خود را در نود `Code`
تکرار می‌کنند و `lib/` را import نمی‌کنند. تنها مسیر انتشار واقعی
(`wf-05`) برای شاخه‌های API، `lib/publish.mjs` را صدا می‌زند. این یک
**انحراف ثبت‌شده** است، نه سیاست جدید: تکرار منطق در Code node یعنی دو
منبع حقیقت که می‌توانند از هم جدا شوند (و در مورد هش، جدا شده‌اند؛
بخش ۹). قاعده باقی می‌ماند و مسیر اصلاح، انتقال تدریجی همین کدها به
`lib/` و صدا زدنشان از CLI است.

### ۸.۲ تقسیم مسئولیت (واقعیت امروز)

| مسئولیت | n8n | Node (`lib/` و `scripts/`) |
|---|---|---|
| زمان‌بندی (هر ۱۵ دقیقه، هر شب ۲۱:۰۰ و ۲:۳۰) | ✓ Schedule Trigger | — |
| دریافت دکمهٔ تأیید تلگرام | ✓ Telegram Trigger + `answerQuery` | — |
| ارسال پیام تأیید و خلاصه | ✓ نود `Telegram` | متن پیام را Code node می‌سازد |
| تصمیم «منتشر شود یا نه» (شاخهٔ API) | — | ✓ `lib/publish.mjs` + `lib/guard.mjs` |
| تصمیم «منتشر شود یا نه» (شاخهٔ تلگرام) | ⚠ `wf-05` خودش تصمیم می‌گیرد | آداپتور `telegram.mjs` استفاده نمی‌شود |
| اعتبارسنجی، قواعد برند، سقف‌ها | ⚠ تکرار در `wf-03` و `wf-05` | ✓ `lib/guardrails.mjs`، `lib/limits.mjs` |
| canonical JSON و hashing | ⚠ پیاده‌سازی سوم در Code node | ✓ `lib/canonical.mjs`، `lib/idempotency.mjs` |
| caps و idempotency | ⚠ در `wf-05` بازشماری می‌شود | ✓ `lib/publish.mjs` و `published-index.json` |
| نوشتن `calendar.json` | ⚠ Code nodeها مستقیم می‌نویسند | ✓ `lib/calendar.mjs` (قفل+اتمیک) |
| backoff شبکه و `Retry-After` | — | ✓ `lib/http.mjs` |
| پشتیبان | ⚠ Code node، نه `scripts/backup.mjs` | ✓ `scripts/backup.mjs` (دستی/CLI) |

قاعدهٔ سختی که می‌ماند: **هیچ گردش‌کاری نباید `calendar.json` را
بدون قفل بنویسد.** وضعیت فعلی این قاعده را نقض می‌کند (Code nodeها
`writeFileSync`+rename بدون قفل دارند)؛ چون یک نویسنده وجود دارد، در عمل
کار می‌کند، ولی با اجرای هم‌زمان دو گردش‌کار می‌تواند تغییر گم کند.

### ۸.۳ قرارداد CLI (مرز n8n و Node)

هر اسکریپت دقیقاً یک قرارداد دارد:

- **stdout**: یک خط JSON. مثال:
  `{"ok":true,"code":"OK","error":null,"retryable":false,"dryRun":true,"externalId":"…","url":"","data":{…}}`
- **stderr**: خطوط انسانی فارسی، برای لاگ n8n و چشم مالک.
- **کد خروج**: جدول زیر. n8n روی همین کد شاخه می‌زند، نه روی متن.

| کد | نام | معنا | n8n چه می‌کند |
|---|---|---|---|
| 0 | `OK` | موفق، یا dry-run کامل | ادامه |
| 1 | `USAGE` | آرگومان ناقص/ناشناس، ترکیب نامجاز سوئیچ‌ها | توقف + لاگ، بدون alert |
| 2 | `CONFIG` | فایل تنظیمات گم/خراب، پلتفرم خاموش، شناسه یا راز نبود | توقف + alert «نیاز به رسیدگی فنی» |
| 3 | `PAUSED` | `runtime/PAUSED` (یا ناخوانا → fail closed) | توقف بی‌صدا، فقط audit |
| 4 | `RULE_VIOLATION` | نقض قواعد برند، سقف پلتفرم، سقف روزانه/هفتگی، محتوای تکراری | مسیر quarantine، بدون alert فوری |
| 5 | `APPROVAL_INTEGRITY` | هش تأیید نمی‌خواند / تأیید باطل شده | توقف + alert فوری به مالک |
| 6 | `ADAPTER_FAILURE` | خطای شبکه/پلتفرم یا پاسخ نامعتبر آداپتور | تلاش مجدد با backoff |
| 7 | `NEEDS_HUMAN` | مقصد تأییدنشده، وضعیت نامجاز، یا `publishing` رهاشده | توقف + پیام «اقدام لازم است» |

**تنها استثنا:** `--help` (و `-h`) متن انسانی را روی **stdout** چاپ
می‌کند و JSON نمی‌دهد؛ چون خروجی آن برای انسان است، نه برای n8n. هر
خروجی دیگری که JSON نباشد، نقض قرارداد است.

سوئیچ `--dry-run` فقط اجازهٔ **پایین** آوردن حالت را دارد؛ هیچ سوئیچ یا
متغیر محیطی (به‌جز فایل `runtime/LIVE_ENABLED`) حالت را به live نمی‌برد.
متغیر `SOCIAL_STUDIO_FORCE_DRY=1` هم فقط به سمت dry-run اثر دارد.

### ۸.۴ گردش‌کارهای n8n (۹ فایل)

| فایل | Trigger | کاری که واقعاً می‌کند | نودهای کلیدی |
|---|---|---|---|
| `wf-00-guardian.json` | هر ۱۵ دقیقه + دستی | `runtime/PAUSED`/`DRY_RUN` را با `fs.existsSync` می‌خواند، JSONهای config را بازرسی می‌کند، سقف روزانه را از `post.publish.results` می‌شمارد، `runtime/health.json` را می‌نویسد و `guardian.checked` را audit می‌کند. اگر `paused` بود، شاخهٔ «⛔ همه شاخه‌ها متوقف» می‌رود | Code → IF → NoOp |
| `wf-01-planner.json` | هر ۶ ساعت + دستی | ایده‌های سررسید را از تقویم انتخاب می‌کند (بدون تولید متن) | Code |
| `wf-02-generator.json` | هر ۱ ساعت + دستی | بریف چهارزبانه را آماده می‌کند، به یک LLM سازگار با OpenAI (`httpRequest`) می‌فرستد و پیش‌نویس را در `content/drafts/` ذخیره می‌کند؛ بدون بریف → NoOp | Code → IF → HTTP → Code |
| `wf-03-validator.json` | هر ۳۰ دقیقه + دستی | اعتبارسنجی قطعی: قواعد برند + سقف پلتفرم + هش، و نوشتن وضعیت `validated` در تقویم | Code |
| `wf-04-approval.json` | هر ۵ دقیقه + Telegram Trigger | پیام تأیید می‌سازد (`sendPhoto` یا `sendMessage`)، کلیک مالک را با فهرست مالک می‌سنجد، و approve/edit/reject/snooze را روی تقویم اعمال می‌کند | Code → IF → Telegram(readWriteFile) → Code → Telegram |
| `wf-05-publisher.json` | هر ۱۰ دقیقه + دستی | پست‌های `approved` را برمی‌دارد، هش را دوباره می‌سازد و با `approval.hash` می‌سنجد، caps و idempotency را چک می‌کند، `publishing` را می‌نویسد؛ سپس برای شاخهٔ API `lib/publish.mjs` را اجرا می‌کند و برای تلگرام مستقیم `sendMessage` می‌زند؛ نتیجه را در `publish.results` ثبت می‌کند | Code → IF → Switch → Code(×۳ گارد) → ExecuteCommand/Telegram → Code(×۳ ثبت) |
| `wf-06-verifier.json` | هر ۳۰ دقیقه + دستی | پست‌های `published` با URL را با یک `httpRequest` بررسی می‌کند و نتیجه را ثبت می‌کند | Code → IF → HTTP → Code |
| `wf-07-digest.json` | هر شب ۲۱:۰۰ + دستی | خلاصهٔ فارسی روز را می‌سازد و با نود تلگرام می‌فرستد | Code → Telegram |
| `wf-08-backup.json` | هر شب ۲:۳۰ + دستی | پشتیبان و هرس را **درون Code node** انجام می‌دهد (نه با `scripts/backup.mjs`) | Code |

**طراحی گارد، و دلیل تکرارش:** `wf-00-guardian` کل خط لوله را می‌سنجد و
`runtime/health.json` می‌سازد، اما «درِ واحد» نیست: هر شاخهٔ
`wf-05-publisher` پیش از ارسال، در یک Code node مستقل، دوباره
`runtime/PAUSED` و `DRY_RUN` را می‌خواند. `lib/http.mjs` هم پیش از
هر درخواست و بعد از هر انتظار backoff یک `stat` تازه می‌زند.

دلیل تکرار عمدی است: بین زمانی که guardian اجرا شده و زمانی که یک ارسال
واقعی شروع می‌شود ممکن است دقیقه‌ها فاصله باشد (یا اصلاً guardian در آن
اجرا شکست خورده باشد). اگر فقط یک نقطهٔ مرکزی باشد، `PAUSED`ی که «الان»
ساخته شده تا اجرای بعدی guardian دیده نمی‌شود. تکرار، سطح حمله را کم
می‌کند نه زیاد: هر لایه ارزان است (`stat`) و هیچ‌کدام تصمیم جدیدی
نمی‌گیرد.

**استثناهای امنیتی که باید بدانی:**

- گاردهای Code node از `fs.existsSync` استفاده می‌کنند. اگر فایل
  `PAUSED` به‌خاطر مجوز خوانده نشود، `existsSync` مقدار `false`
  می‌دهد؛ یعنی **fail-open**. `lib/guard.mjs` در همان حالت fail-closed
  است. مسیر امن، مسیر CLI است.
- شاخهٔ تلگرام در `wf-05` `platforms.json` را برای `enabled` نمی‌سنجد
  و از `allowedEndpoints` و `published-index` عبور نمی‌کند؛ idempotency
  آن فقط `publish.results` است.

### ۸.۵ چرا زمان‌بندی بومی پلتفرم استفاده نمی‌شود

Facebook و YouTube امکان می‌دهند پست را با زمان آینده بسپارید
(`scheduled_publish_time`, `publishAt`). ما این کار را نمی‌کنیم، حتی
وقتی آداپتور فنی‌اش را دارد:

- اگر پست به زمان‌بند پلتفرم سپرده شود، `runtime/PAUSED` دیگر نمی‌تواند
  جلویش را بگیرد. کل کیل‌سوئیچ بی‌اثر می‌شود.
- منبع حقیقت دو جا می‌شود: زمان در calendar و صف داخل پلتفرم.
- لغو یا اصلاح، به رابط کاربری پلتفرم نیاز پیدا می‌کند؛ یعنی کار دستی.

پس: `local` همیشه. «+native» در ماتریس فقط یعنی این گزینه وجود دارد و
آگاهانه خاموش است. آداپتورها هیچ‌جا `scheduled_publish_time` یا
`publishAt` نمی‌فرستند و زمان‌بندی صرفاً با زمان‌بند n8n انجام می‌شود.

---

## ۹. وضعیت پیاده‌سازی

این بخش مرجع وضعیت است: هر جا سند با کد فرق دارد، اینجا ثبت شده. اعداد
جدول سوم از خروجی واقعی `node scripts\contract-test.mjs --docs` در همین
نسخه می‌آید: **۳۵ از ۳۵ بررسی قرارداد گذشت** و **۱۳ اسکریپت مستندشده
هنوز ساخته نشده‌اند**.

### ۹.۱ ساخته‌شده و اثبات‌شده

| جزء | چه چیزی را ثابت می‌کند | اسکریپت اثبات |
|---|---|---|
| کیل‌سوئیچ | با `PAUSED` هیچ ارسالی نمی‌رود؛ برداشتنش ارسال را برمی‌گرداند؛ وسط backoff هم می‌گیرد | `prove-killswitch.mjs` |
| dry-run | صفر `fetch`، صفر سوکت، audit درست، و سناریوی کنترل live واقعاً `fetch` می‌زند | `prove-dryrun.mjs` |
| دروازهٔ ایمنی | `decide()` برای PAUSED/DRY_RUN/LIVE_ENABLED/مقصد تأییدنشده | `lib/guard.selftest.mjs` |
| قرارداد | ۹ گردش‌کار، ۹ آداپتور (`publish`+`verify`)، ۷ config، ۱۱ ماژول lib، صفر `fetch` خام | `contract-test.mjs` |
| مسیر کامل | validate → approve → publish(dry) → verify روی کپی موقت | `smoke.mjs` |
| نوشتن اتمیک تقویم | قفل + فایل موقت + `rename` + «فیلد گم نشود» | `smoke.mjs` (غیرمستقیم) |
| حذف/ویرایش ممنوع | متدهای مجاز و فیلتر مسیر در `lib/http.mjs` | `contract-test.mjs` |

### ۹.۲ ساخته‌شده، بدون اثبات خودکار

صادقانه: این‌ها کد دارند ولی تستی که ادعایشان را ثابت کند ندارند.

| جزء | چه چیزی کار می‌کند | چه چیزی اثبات نشده |
|---|---|---|
| `lib/adapters/*.mjs` (۹ فایل) | ساخت بدنه، allowlist، مسیر dry | هیچ‌کدام با API واقعی در تست اجرا نشده‌اند؛ پارامترها با کامنت `VERIFY` علامت خورده‌اند |
| `wf-00`..`wf-08` | ساختار JSON، sticky note، import | رفتار واقعی در n8n تست نشده؛ فقط ساختار بازرسی شده |
| `review/review.mjs` + `index.html` | سه حالت build/serve/from-file | تست خودکار ندارد؛ با چشم مالک اثبات می‌شود |
| `scripts/backup.mjs` / `restore.mjs` | پوشه + manifest + preview | بازیابی کامل فقط با تمرین دستی اثبات می‌شود |
| `live-enable` / `confirm-target` | ساخت فایل با شرط، audit | تست واحد ندارد |
| `scripts/reconcile.mjs` | توکن، دو خروجی، `attempt` | سناریوی ریبوت واقعی تست نشده |
| `scripts/analytics.mjs` / `report-weekly.mjs` | شمارش از audit | عدد از API پلتفرم نمی‌آید (فاز ۴ کامل نشده) |

### ۹.۳ طراحی‌شده، ساخته‌نشده

هر ۱۳ مورد، از خروجی `contract-test --docs`. «چرا بلاک نیست» یعنی امروز
چه چیزی جای آن را می‌گیرد.

| اسکریپت | چه کاری می‌کرد | چرا فعلاً بلاک نیست |
|---|---|---|
| `scripts/plan.mjs` | انتخاب اسلات و ایده‌های سررسید | `wf-01` همین کار را در Code node می‌کند (تست‌پذیر نیست) |
| `scripts/generate.mjs` | تولید چهارزبانه از بریف | `wf-02` با LLM انجام می‌دهد؛ متن را می‌توان دستی نوشت |
| `scripts/verify.mjs` | تأیید خواندن **و مقایسهٔ متن** | `wf-06` + `adapter.verify` خواندن را تأیید می‌کنند؛ فقط مقایسهٔ متن نیست |
| `scripts/auth-meta.mjs` | گرفتن توکن بلندمدت Meta | توکن را دستی در متغیر محیطی می‌گذاری |
| `scripts/refresh-tokens.mjs` | تازه‌سازی هفتگی توکن‌ها | `status.mjs` انقضا را نشان می‌دهد؛ تازه‌سازی دستی است |
| `scripts/publish-assets.mjs` | کپی دارایی تأییدشده به پوشهٔ عمومی | فقط پلتفرم‌های `publicUrl` لازم دارند؛ `publicUrl` را دستی می‌دهی |
| `scripts/prune-public.mjs` | پاکسازی دارایی عمومی پس از TTL | پوشهٔ عمومی وجود ندارد که پاک شود |
| `scripts/tunnel.mjs` | بالا نگه‌داشتن تونل HTTPS | تونل یک سرویس بیرونی است و دستی مدیریت می‌شود |
| `scripts/prepare-video.mjs` | برش/کاور/زیرنویس ویدیو | ویدیو را دستی آماده می‌کنی (OPERATIONS بند ۶) |
| `scripts/mark-deleted.mjs` | ثبت رسمی حذف پس از حذف دستی | رویهٔ موقت در SAFETY بند R1 آمده |
| `scripts/cooldown.mjs` | خنک‌کردن پلتفرم بعد از ۴۲۹ | `minGapMinutes` و caps روزانه هنوز جلوی ارسال پشت‌سرهم را می‌گیرند |
| `scripts/rotate-audit.mjs` | فشرده‌کردن audit قدیمی | فایل هنوز کوچک است؛ append-only می‌ماند |
| `scripts/migrate-legacy-queue.mjs` | انتقال `posted:false` از پیش‌نمونهٔ قبلی | `tools/n8n/` مستقل است و دست‌نخورده می‌ماند |

**شکاف‌هایی که کد را ضعیف‌تر از این سند می‌کنند** (جزئیات در
`SAFETY.md`): تأیید زندهٔ هویت حساب، اجرای انقضای تأیید، یک‌بارمصرف
بودن تأیید، بازیابی خودکار `publishing` در `wf-05`، نبود
cooldown/circuit-breaker، مقایسهٔ متن در verify، G13/G14، سقف بایت
رسانه، و fail-open بودن `existsSync` در Code nodeها. هیچ‌کدام از الزام
سند حذف نشده‌اند؛ همه به‌عنوان کار باقی‌مانده ثبت شده‌اند.

---

## ۱۰. دامنه‌های خطا و timeout

### ۱۰.۱ جدول

| دامنه | مقدار در کد | تشخیص | نتیجه |
|---|---|---|---|
| یک درخواست HTTP | ۳۰ ثانیه (`DEFAULTS.timeoutMs`) | `AbortError`/`TimeoutError` | گذرا؛ تا ۵ تلاش با backoff |
| آپلود رسانه | ۱۲۰ ثانیه (تصویر لینکدین)، ۳۰۰ ثانیه (ویدیو) | `AbortError` | گذرا |
| `Retry-After` | هدر `retry-after` یا `x-rate-limit-reset` | عدد یا تاریخ HTTP | همان مقدار، سقف ۳۰ دقیقه |
| backoff | base ۳۰s، ×۲، jitter ±۲۰٪، سقف ۳۰ دقیقه، ۵ تلاش | — | — |
| poll وضعیت container | **وجود ندارد** — طراحی: هر ۵s تا ۱۲۰s | — | **وضعیت: پیاده‌سازی نشده** |
| کل یک انتشار (deadline) | **وجود ندارد** — طراحی: ۱۰ دقیقه | — | **وضعیت: پیاده‌سازی نشده** |
| timeout گردش‌کار n8n | تنظیم نشده (Workflow Settings خالی است) | — | **وضعیت: پیاده‌سازی نشده** |
| قفل calendar | کهنه بعد از ۳۰s؛ انتظار ۱۵s | `mtime` قفل | آزادسازی با شکستن قفل کهنه |
| آستانهٔ «گیرکرده» در `publishing` | ۱۰ دقیقه (`status.mjs`، `policy.publishingTimeoutMinutes` یا پیش‌فرض) | `publishingSince` | فقط گزارش؛ هیچ تغییری نمی‌دهد |
| بازیابی خودکار `publishing` در n8n | ۳۰ دقیقه (`PUBLISH_INFLIGHT_TIMEOUT_MINUTES`) | `publish.inFlight.at` | **خودکار به `approved` برمی‌گردد** — بخش ۱۰.۲ |

هیچ timeoutی «بی‌نهایت» نیست، ولی یک ناهم‌خوانی عمدی ثبت شده: `status.mjs`
بعد از ۱۰ دقیقه پست را «گیرکرده» نشان می‌دهد، در حالی که گردش‌کار تا ۳۰
دقیقه دست به آن نمی‌زند. یعنی بین دقیقهٔ ۱۰ و ۳۰ فقط هشدار می‌بینی، نه
اقدام.

### ۱۰.۲ سه سناریوی مفصل

**الف) تلگرام قطع است.**

تأیید یک ورودی در `calendar.json` است، پس انتشار پست‌های تأییدشده ادامه
می‌یابد. آنچه می‌شکند «مسیر تأیید جدید» است:

1. `wf-04-approval` در نود تلگرام خطا می‌گیرد؛ پیام تأیید ارسال نمی‌شود و
   صف `validated` بزرگ می‌شود. هیچ پستی بی‌تأیید منتشر نمی‌شود — این
   رفتار درست است، نه خرابی.
2. جایگزین دستی: `node review\review.mjs` صفحه می‌سازد یا با
   `--serve` روی `127.0.0.1:8099` سرو می‌کند؛ تصمیم‌ها در
   `runtime/approvals/` نوشته می‌شوند و `node scripts\approve.mjs`
   همان زنجیرهٔ `validated → quoted → approved` را ثبت می‌کند.
3. فایل `runtime/APPROVAL_MODE` و سوییچ خودکار به حالت آفلاین **وجود
   ندارد**؛ انتقال به مسیر آفلاین دستی است. **وضعیت: پیاده‌سازی نشده**.
4. بعد از بازگشت تلگرام، پیام‌های تأییدنشده دوباره ارسال می‌شوند؛
   `approval.notifiedHash` و `notifiedAt` جلوی تکرار بی‌مورد را می‌گیرند
   (یادآوری پیش‌فرض ۱۲ ساعت، `APPROVAL_REMIND_HOURS`).

**ب) API عدد 429 می‌دهد.**

1. `lib/http.mjs` هدر `Retry-After` را می‌خواند، منتظر می‌ماند و تا ۵
   بار تلاش می‌کند (jitter ±۲۰٪، سقف ۳۰ دقیقه).
2. بعد از هر انتظار، `PAUSED` دوباره و تازه خوانده می‌شود؛ اگر وسط
   backoff توقف ساخته شود، درخواست بعدی نمی‌رود.
3. اگر همهٔ تلاش‌ها تمام شود، نتیجهٔ شکست به `wf-05` برمی‌گردد و در
   `publish.results[]` با `retryable: true` ثبت می‌شود؛ وضعیت پست
   `failed` می‌شود و `nextRetryHint` پانزده دقیقه بعد است.
4. فایل `runtime/cooldown/<platform>.json` و circuit breaker سه‌خطای
   پشت‌سرهم **وجود ندارند**. **وضعیت: پیاده‌سازی نشده**؛ نتیجه این است که
   اگر سهمیه تمام شده باشد، هر ۱۰ دقیقه یک دستهٔ جدید دوباره تلاش می‌کند
   و همان 429 را می‌گیرد. محافظ فعلی فقط caps روزانه/هفتگی است.

**ج) ماشین وسط انتشار ریبوت می‌شود.**

این خطرناک‌ترین حالت است و کد فعلی با طراحی فرق دارد:

1. `wf-05` پیش از ارسال `post.state = "publishing"` و
   `post.publish.inFlight = {at, runId, platforms}` را با
   `writeFileSync`+rename می‌نویسد. `lib/publish.mjs` مسیر CLI هم
   `approved → scheduled → publishing` را با `lib/state.mjs` ثبت
   می‌کند. پس تقریباً همیشه می‌دانیم درخواستی فرستاده شده است.
2. در اجرای بعدی، `wf-05` هر `publishing`ی که `inFlight.at` آن
   بیش از ۳۰ دقیقه گذشته باشد را **خودکار** به `approved` برمی‌گرداند،
   `inFlight` را پاک می‌کند و `publisher.recovered_stale` را audit
   می‌کند؛ سپس همان پست دوباره قابل ارسال است.
3. `scripts/reconcile.mjs` مسیر انسانی است: آستانهٔ پیش‌فرض ۱۰ دقیقه،
   توکن هشت‌کاراکتری با پنجرهٔ ۱۵ دقیقه، و دو خروجی
   `--outcome not-published` (→ `failed` با `retryable: true`) یا
   `--outcome published --remote-id` (→ `published`).

**انحراف ثبت‌شده:** طراحی می‌گفت «هیچ تلاش مجدد خودکار؛ نتیجهٔ نامشخص
یعنی توقف». کد فعلی بعد از ۳۰ دقیقه خودکار به `approved` برمی‌گردد و
ممکن است پست را دوباره بفرستد. این ضعیف‌تر از الزام `SAFETY.md` بند R3
است و به‌عنوان شکاف باز در بخش ۹ ثبت شده. تا اصلاح، توصیهٔ عملیاتی:
`PUBLISH_INFLIGHT_TIMEOUT_MINUTES` را بزرگ بگذار (مثلاً ۱۴۴۰) و بعد از
هر ریبوت `node scripts\reconcile.mjs` را دستی اجرا کن.

## ۱۱. مشاهده‌پذیری و ممیزی

`runtime/audit.jsonl` یک خط JSON به ازای هر رویداد، با این فیلدهای اجباری:

```jsonc
{ "id":"aud_01JCH5…", "at":"2026-11-25T09:30:04Z", "type":"publish.succeeded",
  "postId":"01JCH3…", "platformId":"linkedin-company:company", "runId":"run_01JCH5…",
  "actor":"system", "payloadHash":"sha256:9f2c…", "detail":{ } }
```

فهرست بستهٔ `type` (هر مقدار جدید نیاز به به‌روزرسانی این سند دارد):

`plan.slot_assigned` · `draft.generated` · `validation.passed` ·
`validation.failed` · `quarantine.created` · `approval.requested` ·
`approval.granted` · `approval.rejected` · `approval.invalidated` ·
`approval.expired` · `approval.channel_degraded` · `schedule.assigned` ·
`publish.blocked` · `publish.started` · `publish.dry_run` ·
`publish.succeeded` · `publish.failed` · `publish.unknown` ·
`publish.rolled_back` · `reconcile.resolved` · `verify.ok` ·
`verify.mismatch` · `caps.exceeded` · `cooldown.set` · `pause.created` ·
`pause.cleared` · `live_enabled.granted` · `backup.created` ·
`restore.applied` · `config.changed` · `lock.stale` · `state.illegal`.

سه نمای روزانه که `scripts/status.mjs` می‌سازد و `OPERATIONS.md` از آن‌ها
استفاده می‌کند:

1. صف: چند پست در هر حالت، نزدیک‌ترین `publishAt`.
2. سلامت: آخرین `whoami` هر حساب، انقضای توکن، وضعیت PAUSED/DRY_RUN،
   مصرف caps امروز.
3. خطا: ۱۰ رویداد آخر با `type` در `{publish.failed, publish.unknown,
   verify.mismatch, approval.invalidated}`.

---

## ۱۲. تصمیم‌های ثبت‌شده

| # | تصمیم | جایگزینی که رد شد | دلیل |
|---|---|---|---|
| ADR-1 | تأیید روی hash محتوا، مستقل از زمان | تأیید روی متن خام | متن می‌تواند بی‌صدا تغییر کند؛ زمان عوض می‌شود و نباید تأیید را باطل کند |
| ADR-2 | یک adjudication مرکزی در `lib/publish.mjs` | چک ایمنی داخل هر آداپتور | هر پلتفرم جدید یک حفرهٔ جدید می‌شود |
| ADR-3 | وضعیت در فایل JSON | SQLite از روز اول | سادگی، پشتیبان، بازبینی با Notepad؛ مسیر مهاجرت تعریف‌شده |
| ADR-4 | آداپتور دو فازه (prepare/execute/finalize) | تابع یکپارچهٔ `publish()` | فاز خالص قابل تست است و برای نودهای بومی n8n هم کار می‌کند |
| ADR-5 | نود بومی n8n فقط جایی که OAuth را مدیریت می‌کند | استفادهٔ حداکثری از نودهای بومی | refresh توکن LinkedIn/YouTube کار زیادی است؛ بقیه با HTTP ساده‌تر و تست‌پذیرترند |
| ADR-6 | هیچ زمان‌بندی بومی پلتفرم | سپردن به `scheduled_publish_time` | کیل‌سوئیچ باید تا آخرین ثانیه کار کند |
| ADR-7 | `runtime/LIVE_ENABLED` جدا از نبود `DRY_RUN` | یک متغیر `DRY_RUN=false` | دو کلید؛ خطای تک‌فایلی نمی‌تواند سیستم را زنده کند |
| ADR-8 | رسانه content-addressed | نام فایل انسانی | hash خودکار باطل می‌شود، dedupe رایگان، حذف تصادفی بی‌معنا |
| ADR-9 | تأیید یک پست برای کل فهرست targetها | تأیید جدا به ازای هر پلتفرم | مالک یک‌بار تصمیم می‌گیرد؛ نسخهٔ چهارزبانه یک واحد است |
| ADR-10 | reconcile دستی برای نتیجهٔ نامشخص | تلاش مجدد خودکار | پست تکراری بدتر از پست دیرتر است |

---

## ۱۳. آنچه خارج از این معماری است

- **کامنت و پاسخ خودکار.** سیستم فقط ایجاد و خواندن می‌کند. تعامل
  (reply، DM) عمداً بیرون است؛ ریسک برند و نیاز به نظارت انسانی دارد.
- **تبلیغات و بودجه.** هیچ اندپوینت تبلیغاتی در allowlist نیست.
- **چند کاربر و نقش.** مدل «یک مالک» است. چند تأییدکننده یعنی مهاجرت به
  SQLite و بازطراحی approval.
- **میزبانی ابری.** ماشین مالک است. تونل HTTPS فقط برای سرو کردن رسانهٔ
  عمومی است، نه برای اجرای سیستم.
- **پیش‌نمونهٔ قبلی.** `tools/n8n/linkedin-autopost.json` و
  `tools/n8n/README-FA.md` پیش‌نمونهٔ مبتنی بر `queue.json` هستند. Social
  Studio جایگزین آن‌هاست، اما آن فایل‌ها دست‌نخورده می‌مانند تا وقتی
  فاز ۱ تحویل شود؛ مهاجرت پست‌های `posted:false` در `PLAN.md` آمده است.
