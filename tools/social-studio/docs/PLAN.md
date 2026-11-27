# Social Studio — نقشهٔ اجرا

مرجع معماری: `ARCHITECTURE.md`. مرجع کنترل‌های ایمنی: `SAFETY.md`.
مرجع کار روزمرهٔ مالک: `OPERATIONS.md`.

این سند ترتیب ساخت را تعیین می‌کند. قاعدهٔ کلی: **هیچ فازی بدون عبور از
دروازهٔ پذیرش (exit gate) فاز قبل شروع نمی‌شود.** فازها عمداً پلتفرم‌محور
هستند، نه لایه‌محور، چون ارزش واقعی در «یک پست سالم روی یک پلتفرم واقعی»
است، نه در «ده آداپتور نیمه‌کاره».

راهنمای حجم: S ≈ نیم‌روز، M ≈ یک تا دو روز، L ≈ سه تا پنج روز کار متمرکز.

---

## اصل حاکم بر ترتیب

```
Phase 0  پایه و ایمنی        ← بدون این، هر انتشار یک ریسک است
Phase 1  LinkedIn end-to-end ← یک مسیر کامل، همهٔ حالت‌ها
Phase 2  Meta + Threads      ← سخت‌ترین آداپتور (رسانهٔ عمومی + container)
         + Pinterest            و پلتفرم‌های تصویرمحور
Phase 3  ویدیو (YT/TikTok/X) ← زمان‌بندی و پردازش رسانه
Phase 4  آنالیتیکس و یادگیری ← فقط بعد از وجود داده واقعی
Phase 5  پلتفرم‌های ایرانی    ← بازاستفادهٔ آداپتور تلگرام
```

دلیل اینکه Meta قبل از ویدیو است: کاروسل تصویری IG تمام مکانیزم‌های
سخت را می‌آزماید (URL عمومی، poll، چند مرحله، تأیید خواندنی). اگر این
درست شود، ویدیو فقط یک نوع رسانهٔ دیگر است.

---

## وضعیت امروز (خلاصهٔ صادقانه)

| فاز | وضعیت | یعنی چه |
|---|---|---|
| 0 | **بخشی** | `lib/guard`، `lib/http`، `lib/calendar`، `lib/canonical`، `lib/state`، `preflight`، `doctor`، `status`، `backup`، `restore`، `prove-killswitch`، `prove-dryrun`، `contract-test`، `smoke` ساخته و اجرا شده‌اند. نبودها: چرخش audit، `quarantine/` واقعی، اسکن راز |
| 1 | **بخشی** | آداپتور LinkedIn، `lib/publish.mjs`، `approve.mjs`، صفحهٔ `review`، ۹ گردش‌کار و آداپتور تلگرام کار می‌کنند. نبودها: planner/generator مستقل، `verify` با مقایسهٔ متن، مهاجرت پیش‌نمونهٔ قبلی |
| 2 | **بخشی** | آداپتورهای Meta/Threads/Pinterest نوشته شده‌اند و کاروسل IG وجود دارد. نبودها: میزبانی دارایی عمومی، انتظار container، گرفتن توکن Meta |
| 3 | **بخشی** | آداپتورهای YouTube/TikTok/X نوشته شده‌اند. نبودها: آماده‌سازی ویدیو، SOP ثبت دستی |
| 4 | **شروع نشده** | `analytics` و `report-weekly` (گزارش از audit، نه از API) |
| 5 | **بخشی** | آداپتور Aparat + بازاستفادهٔ تلگرام برای Bale/Eitaa در `platforms.json` با `enabled: false` |

جزئیات هر شکاف در `ARCHITECTURE.md` بخش ۹ آمده است. این جدول جای
TODO را می‌گیرد: هیچ‌چیز «فراموش‌شده» نیست، همه‌چیز یا ساخته شده یا
ثبت شده که ساخته نشده.

---

## Phase 0 — Preflight و Hardening

**هدف:** ساخت اسکلتی که می‌تواند «نه» بگوید. در پایان این فاز، سیستم
هیچ چیزی منتشر نمی‌کند و این ویژگی اصلی آن است.

**حجم:** M

### خروجی‌ها

| # | خروجی | مسیر |
|---|---|---|
| 0.1 | ساختار پوشه‌ها + `.gitignore` برای `runtime/`, `quarantine/`, `config/secrets.local.json` | `tools/social-studio/` |
| 0.2 | اسکیمای calendar + مهاجرت نسخه + نوشتن اتمیک + قفل | `lib/calendar.mjs`, `lib/state.mjs` |
| 0.3 | canonical JSON + hashing با نسخهٔ صریح | `lib/canonical.mjs`, `lib/hash.mjs` |
| 0.4 | لایهٔ HTTP با allowlist و حالت dry-run | `lib/http.mjs` |
| 0.5 | guard مرکزی (PAUSED / DRY_RUN / LIVE_ENABLED / caps / cooldown) | `lib/guard.mjs`, `scripts/guard.mjs` |
| 0.6 | audit append-only + چرخش | `lib/audit.mjs`, `scripts/rotate-audit.mjs` |
| 0.7 | configهای نمونه و اعتبارسنجی schema | `config/*.json` |
| 0.8 | preflight و doctor با خروجی فارسی | `scripts/preflight.mjs`, `scripts/doctor.mjs`, `scripts/status.mjs` |
| 0.9 | پشتیبان و بازیابی | `scripts/backup.mjs`, `scripts/restore.mjs` |
| 0.10 | تست اثبات کیل‌سوئیچ | `scripts/prove-killswitch.mjs` |
| 0.11 | تست اثبات dry-run | `scripts/prove-dryrun.mjs` |
| 0.12 | چهار سند مهندسی (همین پوشه) | `docs/*.md` ✅ |

**نام واقعی فایل‌های تحویل‌شده:** `lib/guard.mjs`، `lib/http.mjs`،
`lib/calendar.mjs`، `lib/state.mjs`، `lib/canonical.mjs` (هش هم
همین‌جاست، فایل جدا ندارد)، `lib/idempotency.mjs`، `lib/queue.mjs`،
`lib/guard.selftest.mjs`، `scripts/preflight.mjs`، `scripts/doctor.mjs`،
`scripts/status.mjs`، `scripts/backup.mjs`، `scripts/restore.mjs`،
`scripts/guard.mjs`، `scripts/prove-killswitch.mjs`،
`scripts/prove-dryrun.mjs`، `scripts/contract-test.mjs`،
`scripts/smoke.mjs`، `scripts/validate-config.mjs`.
`lib/audit.mjs` و `scripts/rotate-audit.mjs` ساخته نشدند (چرخش audit
هنوز وجود ندارد).

### معیار پذیرش (مالک غیر‌توسعه‌دهنده می‌تواند چک کند)

1. `node scripts\preflight.mjs` با کد خروج ۰ تمام شود و همهٔ بخش‌های
   ضروری سبز باشند. اگر `DRY_RUN` نبود، خودش می‌سازد (تغییر فقط به سمت
   ایمنی).
2. `node scripts\doctor.mjs` با کد ۰ تمام شود؛ هر بررسی یک خط
   `[OK]` یا `[!]` چاپ می‌کند و آخر جمع‌بندی می‌آید.
3. `node scripts\guard.mjs --pause --reason "تست"` → exit 3؛
   `node scripts\guard.mjs --check paused` → exit 3؛
   `node scripts\guard.mjs --unpause --confirm` → exit 0.
4. `node scripts\prove-killswitch.mjs` چهار سناریو (K5-a/d/b/c) را پاس
   کند و خروجی نهایی «کیل‌سوئیچ اثبات شد» باشد.
5. `node scripts\prove-dryrun.mjs` صفر `fetch` و صفر سوکت نشان دهد و
   سناریوی کنترل (live) حداقل یک `fetch` بدهد.
6. `node scripts\backup.mjs` یک پوشهٔ `runtime\backups\<تاریخ>` با
   `manifest.json` بسازد و `node scripts\restore.mjs` (بدون `--yes`)
   فقط پیش‌نمایش بدهد.
7. `node scripts\contract-test.mjs` بگوید `۳۵ از ۳۵`.

**نرسیده‌ها (همان فاز):** چرخش `audit.jsonl`، پوشهٔ `quarantine/`،
اسکن راز (`guard --check secrets`). این‌ها در بخش ۹ معماری به‌عنوان
«طراحی‌شده، ساخته‌نشده» فهرست شده‌اند.

### صراحتاً خارج از دامنه

- هر انتشار واقعی، حتی در حالت live.
- تولید متن (generator واقعی) — در این فاز فقط یک draft دستی کافی است.
- اتصال به n8n. در این فاز همه‌چیز با CLI تست می‌شود.
- رابط کاربری. `review/index.html` در فاز ۱ می‌آید.

---

## Phase 1 — یک پلتفرم، سرتاسری (LinkedIn)

**هدف:** یک پست واقعی از `idea` تا `verified` روی صفحهٔ شرکتی LinkedIn،
با تأیید مالک و بدون امکان انتشار تکراری. این فاز «قهرمان عمودی» است:
همهٔ لایه‌ها با یک پلتفرم واقعی اثبات می‌شوند.

**حجم:** L

### خروجی‌ها

| # | خروجی | مسیر |
|---|---|---|
| 1.1 | planner با پنجرهٔ انتشار | `scripts/plan.mjs`, `config/calendar-policy.json` |
| 1.2 | generator چهارزبانه با قالب‌های محلی (بدون Drive) | `scripts/generate.mjs`, `content/templates/` |
| 1.3 | validator کامل با همهٔ قواعد `SAFETY.md` بند G | `lib/guardrails.mjs`, `lib/text-count.mjs`, `lib/media.mjs` |
| 1.4 | آداپتور LinkedIn (personal + company) | `lib/adapters/linkedin.mjs` |
| 1.5 | publisher با idempotency، caps، reconcile | `scripts/publish.mjs`, `lib/caps.mjs`, `scripts/reconcile.mjs` |
| 1.6 | verifier | `scripts/verify.mjs` |
| 1.7 | سطح تأیید تلگرام (inline keyboard) + صفحهٔ آفلاین | `workflows/wf-04-approval.json`, `scripts/approve.mjs`, `review/review.mjs`, `review/index.html` |
| 1.8 | نُه گردش‌کار n8n با sticky note فارسی | `workflows/wf-0*.json` |
| 1.9 | مهاجرت پست‌های `posted:false` از پیش‌نمونهٔ قبلی | `scripts/migrate-legacy-queue.mjs` |
| 1.10 | آداپتور Telegram channel با `transport: n8n-node` (و `baseUrl` در config، برای Bale) | `lib/adapters/telegram.mjs`, `workflows/05-publish.json` |
| 1.11 | اجرای واقعی: ۳ پست متنی، ۱ پست تصویری روی LinkedIn + همان پست‌ها روی کانال تلگرام | `content/calendar.json` |

**نام واقعی فایل‌های تحویل‌شده:** `lib/publish.mjs` (به‌جای
`scripts/publish.mjs` — یک مسیر انتشار، نه دو)، `lib/guardrails.mjs`،
`lib/limits.mjs`، `lib/text-count.mjs`، `lib/adapters/linkedin.mjs`،
`lib/adapters/telegram.mjs`، `scripts/approve.mjs` + `_approve-core.mjs`،
`scripts/reconcile.mjs`، `scripts/validate.mjs` + `_validate-core.mjs`،
`review/review.mjs` + `review/index.html`، `scripts/live-enable.mjs`،
`scripts/confirm-target.mjs`.
ساخته نشدند: planner/generator مستقل (منطقشان در `wf-01`/`wf-02` است)،
`verify` به‌عنوان اسکریپت (منطقش در `wf-06` و `adapters/*.verify`)،
مهاجرت پیش‌نمونهٔ قبلی.

### معیار پذیرش

1. یک پست با `payload` در `review/index.html` یا تلگرام تأیید شود.
   `node scripts\status.mjs` باید آن را در بخش ۳ (صف) دیگر نشان ندهد و
   `node scripts\guard.mjs --check live --platform linkedin-company --json`
   مجوز مقصد را بدهد (اگر `targets\linkedin-company.confirmed` نباشد،
   exit 7).
2. `node lib\publish.mjs --post <id> --platform linkedin-company --dry-run`
   بزنیم: `runtime\runs\<runId>\requests.jsonl` ساخته شود و در LinkedIn
   **هیچ پست جدیدی نباشد** (مالک چشمی چک می‌کند).
3. `node lib\publish.mjs --post <id> --platform linkedin-company` با
   `LIVE_ENABLED` معتبر: پست روی صفحهٔ شرکت ظاهر شود و
   `state = published` با `remoteId`/URL ثبت شود. `verify` هنوز متن را
   مقایسه نمی‌کند؛ فقط خوانده شدن را تأیید می‌کند.
4. **تست تکراری:** همان دستور را دوباره بزنیم. باید
   `DUPLICATE` با `exit 4` و پیام «همین payload قبلاً … منتشر شده است»
   بدهد و پست دومی ساخته نشود.
5. **تست هش:** متن را در `content\drafts\<id>.json` عوض کنیم (بدون تأیید
   مجدد) و publish بزنیم → `exit 5` و
   `APPROVAL_HASH_MISMATCH` و بازگشت به `validated`.
6. **تست کیل‌سوئیچ:** وسط کار `runtime\PAUSED` بسازیم → `exit 3` و
   هیچ درخواستی نرود.
7. **تست ریبوت:** پروسه را وسط انتشار بکشیم. اجرای بعدی
   `wf-05` بعد از ۳۰ دقیقه پست را خودکار به `approved` برمی‌گرداند
   (**این با الزام SAFETY نمی‌خواند**)؛ راه درست امروز
   `node scripts\reconcile.mjs --post <id>` است.
8. audit: هر گذار یک خط دارد؛ `status.mjs` تعداد خطوط را نشان می‌دهد.
9. **مسیر دوم:** همان پست با مقصد `telegram-channel` از شاخهٔ تلگرام
   `wf-05` منتشر شود و متن فارسی در کانال ظاهر شود.

### صراحتاً خارج از دامنه

- Instagram، Facebook، X، YouTube، TikTok، Pinterest، Threads.
- ویدیو (فاز ۳).
- آنالیتیکس (فاز ۴). در این فاز فقط `verify` داریم.
- چند locale به‌طور هم‌زمان روی یک پست برای بیش از دو مقصد.

---

## Phase 2 — Meta و پلتفرم‌های تصویرمحور (Instagram, Facebook, Threads, Pinterest)

**هدف:** سخت‌ترین آداپتور: رسانهٔ عمومی HTTPS، انتشار چندمرحله‌ای، poll،
و کاروسل. Threads همان مدل توکن/container را دارد و Pinterest تصویرمحور
است، پس هر سه در یک فاز می‌آیند. پس از این فاز، «پلتفرم جدید» دیگر یک
پروژهٔ ناشناخته نیست.

**حجم:** L

### خروجی‌ها

| # | خروجی | مسیر |
|---|---|---|
| 2.1 | تونل HTTPS برای `runtime/public/` + اسکریپت انتشار دارایی | `scripts/publish-assets.mjs`, `scripts/tunnel.mjs` |
| 2.2 | آداپتور Meta مشترک (IG + FB) با container و poll | `lib/adapters/meta.mjs` |
| 2.3 | مدیریت توکن long-lived + بازتازه‌سازی هفتگی | `scripts/auth-meta.mjs`, `scripts/refresh-tokens.mjs` |
| 2.4 | پاکسازی دارایی عمومی پس از ۷ روز | `scripts/prune-public.mjs` |
| 2.5 | workflow بازبینی خودکار URL عمومی (HEAD + content-type) | در `validate.mjs` |
| 2.6 | اجرای واقعی: ۱ پست تک‌تصویری IG، ۱ کاروسل ۳ تصویری IG، ۱ پست FB | — |
| 2.7 | آداپتور Threads (`graph.threads.net`، همان الگوی container) | `lib/adapters/threads.mjs` |
| 2.8 | آداپتور Pinterest (v5، تصویر + مقصد لینک، بدون کاروسل) | `lib/adapters/pinterest.mjs` |

### معیار پذیرش

1. `node scripts/preflight.mjs --platform instagram` وقتی
   `PUBLIC_ASSET_BASE_URL` تنظیم نشده، با پیام فارسی روشن و کد ۲ رد کند:
   `⛔ برای اینستاگرام آدرس عمومی رسانه لازم است.`
2. یک کاروسل ۳ تصویری تأیید و منتشر شود، و `verify` لینک
   `instagram.com/p/…` را با متن یکسان تأیید کند.
3. مرورگر روی URL عمومی تصویر، `Content-Type: image/jpeg` بدهد؛ سپس
   `node scripts/prune-public.mjs --older-than 0 --dry-run` همان فایل را
   نامزد پاک‌سازی نشان دهد و پس از اجرای واقعی، همان URL ۴۰۴ شود، اما
   پست IG سالم بماند.
4. `node scripts/status.mjs` مصرف caps را نشان دهد: `instagram: 1/1 امروز`
   و تلاش دوم با پیام `⛔ سقف روزانهٔ اینستاگرام پر است.` و کد ۳ رد شود.
5. اگر رسانه ۲:۱ باشد (نسبت ۲.۰۰، بیرون از بازه)، validator **قبل از
   تأیید** رد کند:
   `⛔ نسبت تصویر ۲.۰۰ مجاز نیست (بازهٔ مجاز: ۰.۸ تا ۱.۹۱).`
6. تلاش برای انتشار کاروسل با ۱۱ تصویر رد شود
   (`⛔ حداکثر ۱۰ تصویر برای کاروسل.`).
7. FB Page: پست متنی بدون تصویر منتشر شود (این چیزی است که IG نمی‌تواند).
8. Threads: یک پست متنی ۵۰۰ کاراکتری منتشر شود و `verify` لینک
   `threads.net/...` را تأیید کند؛ پست ۵۰۱ کاراکتری **قبل از تأیید** رد شود.
9. Pinterest: یک پین با تصویر و لینک مقصد منتشر شود؛ تلاش برای کاروسل
   با `E_UNSUPPORTED` قبل از تأیید رد شود.

### صراحتاً خارج از دامنه

- Instagram Stories و Reels (Reels در فاز ۳).
- تبلیغات، boost، بودجه.
- کامنت و پاسخ.
- ساخت خودکار تونل بدون تأیید مالک (تونل یک تصمیم امنیتی است؛
  `tunnel.mjs` فقط راهنما و بررسی وضعیت می‌دهد، خودش سرویس نصب نمی‌کند).

---

## Phase 3 — ویدیو (YouTube Shorts, TikTok, X)

**هدف:** رسانهٔ سنگین. چالش‌ها: آپلود chunked، زمان پردازش، محدودیت‌های
دسترسی برنامه، و اینکه ویدیو را نمی‌توان «فوراً» تأیید کرد.

**حجم:** L

### خروجی‌ها

| # | خروجی | مسیر |
|---|---|---|
| 3.1 | خط لولهٔ آماده‌سازی ویدیو (برش عمودی، کاور، زیرنویس محلی) | `scripts/prepare-video.mjs`, `lib/media.mjs` |
| 3.2 | آداپتور YouTube (نود بومی برای آپلود + HTTP برای thumbnail) | `lib/adapters/youtube.mjs` |
| 3.3 | آداپتور TikTok با مدیریت وضعیت audit برنامه | `lib/adapters/tiktok.mjs` |
| 3.4 | مسیر ویدیو در آداپتور X (آپلود رسانه + پست) | `lib/adapters/x.mjs` |
| 3.5 | کنترل «ویدیو بلندتر از سقف پلتفرم» در validator | `lib/guardrails.mjs` |
| 3.6 | SOP آپلود دستی TikTok برای حساب بدون audit تأییدشده | `docs/OPERATIONS.md` بند ۶ |

### معیار پذیرش

1. یک ویدیو ۳۰ ثانیه‌ای عمودی (۱۰۸۰×۱۹۲۰) روی YouTube به‌صورت Shorts
   منتشر شود و `verify` لینک `youtube.com/shorts/…` را تأیید کند.
2. ویدیوی افقی ۱۶:۹ برای Shorts رد شود با پیام
   `⛔ ویدیوی Shorts باید عمودی یا مربع باشد.`
3. ویدیوی ۴ دقیقه‌ای برای Shorts رد شود (`⛔ حداکثر ۳ دقیقه.`).
4. TikTok: اگر `tiktok.auditStatus != "audited"` باشد، preflight هشدار بدهد
   که انتشار فقط خصوصی است و آداپتور با `E_TIKTOK_UNAUDITED` متوقف شود؛
   مسیر جایگزین، ارسال فایل به مالک برای آپلود دستی است.
5. X: پست با ویدیو منتشر شود، و شمارش کاراکتر لینک ۲۳ لحاظ شود:
   پستی با ۲۷۰ کاراکتر + یک URL باید رد شود.
6. هر سه پلتفرم در `status.mjs` با زمان پردازش (`processingMs`) دیده شوند؛
   ویدیویی که پلتفرم هنوز پردازش می‌کند باید `published` با
   `platformState: processing` باشد (چون شناسهٔ پست گرفته شده)، نه
   `failed` و نه `publishing` گیرکرده. `verify` بعداً آن را `verified`
   می‌کند.

### صراحتاً خارج از دامنه

- تدوین ویدیو، موشن‌گرافیک، تولید صدا.
- Live streaming.
- TikTok photo mode (به فاز ۲ بازمی‌گردد اگر لازم شد — آداپتور Meta
  الگویش را دارد).

---

## Phase 4 — آنالیتیکس و حلقهٔ یادگیری

**هدف:** بستن حلقه: دادهٔ واقعی پلتفرم → تصمیم برنامه‌ریزی. بدون این فاز
سیستم «کار می‌کند» ولی «یاد نمی‌گیرد».

**حجم:** M

### خروجی‌ها

| # | خروجی | مسیر |
|---|---|---|
| 4.1 | جمع‌آوری شمارنده‌ها از هر پلتفرم (فقط اعداد گزارش‌شده) | `scripts/analytics.mjs`, `lib/analytics.mjs` |
| 4.2 | ذخیرهٔ سری زمانی | `runtime/analytics/<YYYY-MM>.jsonl` |
| 4.3 | گزارش هفتگی فارسی (متن تلگرام + `review/analytics.html`) | `scripts/report-weekly.mjs` |
| 4.4 | سیگنال برنامه‌ریزی: بهترین روز/ساعت بر اساس دادهٔ واقعی خودمان | `lib/planner-signals.mjs` |
| 4.5 | مقایسهٔ تعامل به ازای پلتفرم، بدون ادعای علّیت | در گزارش |

### معیار پذیرش

1. `node scripts/report-weekly.mjs` یک پیام تلگرام بسازد که برای هر پست
   منتشرشده فقط اعداد پلتفرم را نشان دهد، با برچسب منبع و زمان برداشت.
   نمونهٔ قالب (اعداد واقعی از API می‌آید، نه از این سند):
   `LinkedIn — <عدد> نمایش (برداشت ۱۴۰۵/۰۹/۰۷ ۰۲:۰۰)`.
2. هیچ عددی در گزارش نباشد که از API نیامده باشد. بازبینی
   `scripts/analytics.mjs` و `scripts/report-weekly.mjs` باید نشان دهد هر
   عدد یک منبع (`source`) و زمان برداشت دارد؛ و تا فاز ۴ کامل نشود،
   گزارش امروز فقط از `runtime/audit.jsonl` می‌خواند و همین را هم صریح
   می‌نویسد.
3. اگر یک پلتفرم آنالیتیکس ندهد (یا خطا بدهد)، گزارش آن پلتفرم را با
   `داده در دسترس نیست` نشان دهد، نه صفر. صفر جعلی ممنوع.
4. سیگنال برنامه‌ریزی (فاز ۴، ساخته نشده) فقط وقتی اعمال شود که حداقل
   ۸ پست منتشرشده در آن بازهٔ زمانی وجود داشته باشد؛ وگرنه پیام
   `داده کافی نیست، از الگوی پیش‌فرض استفاده شد.`
5. حذف یک پست از گزارش ممکن نباشد مگر با `archived` شدن آن در calendar.

### صراحتاً خارج از دامنه

- پیش‌بینی، scoring با مدل، A/B testing خودکار.
- خرید تبلیغات بر اساس عملکرد.
- هر عدد مشتق‌شده‌ای که قابل ردیابی به API نباشد (نرخ رشد، ROI، …).

---

## Phase 5 — پلتفرم‌های ایرانی (Aparat, Bale, Eitaa)

**هدف:** بازار اصلی. کم‌ریسک‌ترین فاز از نظر معماری چون همهٔ الگوها
ساخته شده‌اند؛ ریسک در جزئیات API محلی است.

**حجم:** M

### خروجی‌ها

| # | خروجی | مسیر |
|---|---|---|
| 5.1 | آداپتور Aparat (ویدیو) | `lib/adapters/aparat.mjs` |
| 5.2 | آداپتور Bale با بازاستفاده از آداپتور تلگرام (`baseUrl`) | `lib/adapters/bale.mjs` |
| 5.3 | آداپتور Eitaa | `lib/adapters/eitaa.mjs` |
| 5.4 | locale پیش‌فرض این پلتفرم‌ها `fa` + کنترل RTL در متن | `config/platforms.json` |
| 5.5 | تست قرارداد هر سه + یک انتشار واقعی هر کدام | — |

### معیار پذیرش

1. یک پست فارسی روی کانال Bale منتشر شود و `verify` لینک پیام را تأیید کند.
2. همان پست روی Eitaa منتشر شود؛ اگر آداپتور تلگرام بازاستفاده شده،
   هیچ کد تکراری‌ای اضافه نشده باشد (بررسی: `git diff --stat` فقط یک
   فایل آداپتور جدید و یک ردیف در `config/platforms.json` نشان دهد).
3. یک ویدیوی کوتاه روی Aparat آپلود شود و لینک آن در calendar ثبت شود.
4. متن فارسی با `letter-spacing: 0` و بدون شکست دوجهته در پیش‌نمایش
   `review/index.html` دیده شود (چشمی).
5. `doctor` هر سه پلتفرم را با هویت تأییدشده نشان دهد.

### صراحتاً خارج از دامنه

- پلتفرم‌های ایرانی که API عمومی ندارند.
- پرداخت و اشتراک.
- ترجمهٔ خودکار محتوای فارسی به عربی/آلمانی بدون بازبینی انسانی.

---

## فهرست وظایف به ترتیب وابستگی

ستون «وابسته به» اجباری است: هیچ وظیفه‌ای قبل از وابستگی‌اش شروع نمی‌شود.
شناسه‌ها در commit message و در `status.mjs` قابل ارجاع‌اند.

| ID | وظیفه | فاز | وابسته به | حجم | آرتیفکت |
|---|---|---|---|---|---|
| T0.1 | ساختار پوشه + gitignore + `package.json` بدون وابستگی سنگین | 0 | — | S | درخت `tools/social-studio/` |
| T0.2 | اسکیمای calendar + جدول گذار حالت | 0 | T0.1 | M | `lib/calendar.mjs`, `lib/state.mjs` |
| T0.3 | نوشتن اتمیک + قفل + تست EPERM ویندوز | 0 | T0.2 | S | همان |
| T0.4 | `lib/canonical.mjs` + `lib/hash.mjs` + بردارهای تست | 0 | T0.1 | S | تست واحد |
| T0.5 | `lib/audit.mjs` + چرخش | 0 | T0.1 | S | `runtime/audit.jsonl` |
| T0.6 | `lib/http.mjs` با allowlist + dry-run + timeout | 0 | T0.4 | M | همان |
| T0.7 | `lib/guard.mjs` + `scripts/guard.mjs` | 0 | T0.2, T0.5 | M | سه کلید |
| T0.8 | `config/*.json` + اعتبارسنجی schema | 0 | T0.1 | M | ۱۰ فایل config + `accounts.example.json` |
| T0.9 | `preflight.mjs` + `doctor.mjs` + `status.mjs` + `smoke.mjs` | 0 | T0.8 | M | خروجی ۸ خطی + آزمون دود |
| T0.10 | `backup.mjs` + `restore.mjs` + manifest | 0 | T0.3 | S | zip + manifest |
| T0.11 | `prove-killswitch.mjs` | 0 | T0.7 | S | تست اثبات |
| T0.12 | `prove-dryrun.mjs` | 0 | T0.6 | S | تست اثبات |
| T0.13 | `contract-test.mjs` (خالص‌بودن، allowlist، نبود delete) | 0 | T0.6 | M | تست |
| T0.14 | تست‌های اثبات ایمنی: hash، idempotency، approver، targets، live-gate، caps | 0 | T0.7, T0.11 | M | `scripts/prove-*.mjs` |
| T0.15 | `gen-hash-fixtures.mjs` + فیکسچرهای canonical (فارسی/عربی/آلمانی/ایموجی) | 0 | T0.4 | S | `lib/__fixtures__/canonical/` |
| T1.1 | `plan.mjs` + `calendar-policy.json` | 1 | T0.2 | S | اسلات‌ها |
| T1.2 | `generate.mjs` + قالب‌های چهارزبانه محلی | 1 | T1.1 | L | drafts |
| T1.3 | `lib/text-count.mjs` (utf16/grapheme/x-weighted) | 1 | T0.4 | S | تست شمارش |
| T1.4 | `lib/media.mjs` (ابعاد، MIME، hash، alt) | 1 | T0.4 | M | metadata |
| T1.5 | `lib/guardrails.mjs` — قواعد G01..G15 | 1 | T1.3, T1.4 | L | `E_*` codes |
| T1.6 | `lib/adapters/linkedin.mjs` (personal + company) | 1 | T0.6, T1.5 | L | آداپتور |
| T1.7 | `lib/caps.mjs` + `cooldown` | 1 | T0.5 | S | شمارنده‌ها |
| T1.8 | `scripts/publish.mjs` (adjudication مرکزی) | 1 | T1.6, T1.7, T0.7 | L | انتشار |
| T1.9 | `scripts/reconcile.mjs` + lease + `stuck/` | 1 | T1.8 | M | بازیابی |
| T1.10 | `scripts/verify.mjs` | 1 | T1.8 | S | تأیید |
| T1.11 | `scripts/approve.mjs` + `build-review.mjs` + `review/index.html` | 1 | T0.4, T1.5 | L | تأیید |
| T1.12 | workflow 00..07 با sticky note فارسی | 1 | T1.8, T1.11 | L | JSONها |
| T1.13 | `migrate-legacy-queue.mjs` | 1 | T0.2 | S | مهاجرت |
| T1.14 | انتشار واقعی ۴ پست LinkedIn + ثبت نتایج | 1 | T1.12 | M | audit واقعی |
| T1.15 | اسکریپت‌های عملیاتی: `live-enable`, `confirm-target`, `cooldown`, `mark-deleted`, `archive-draft`, `audit-scan`, `collect-diag`, `review-server`, `register-manual` | 1 | T1.11 | M | `scripts/*.mjs` |
| T1.16 | `lib/adapters/telegram.mjs` با `transport: n8n-node` و `baseUrl` قابل‌تنظیم | 1 | T1.6, T1.8 | M | آداپتور + انتشار کانال |
| T1.17 | `scripts/schedule.mjs` (پنجرهٔ انتشار، caps، cooldown، `targets/*.confirmed`) | 1 | T1.7, T1.11 | M | صف زمان‌بندی |
| T2.1 | `publish-assets.mjs` + `prune-public.mjs` + سرو `runtime/public/` | 2 | T1.5 | M | URL عمومی |
| T2.2 | `auth-meta.mjs` (توکن long-lived + هویت صفحه) | 2 | T0.8 | M | توکن |
| T2.3 | `lib/adapters/meta.mjs` — IG single + carousel + FB | 2 | T2.1, T1.6 | L | آداپتور |
| T2.4 | `refresh-tokens.mjs` + هشدار انقضا در status | 2 | T2.2 | S | — |
| T2.5 | تست قرارداد Meta + تست container resume | 2 | T2.3 | M | تست |
| T2.6 | انتشار واقعی IG/FB | 2 | T2.5 | S | audit |
| T2.7 | `lib/adapters/threads.mjs` (متن/تصویر/کاروسل) | 2 | T2.3 | M | آداپتور |
| T2.8 | `lib/adapters/pinterest.mjs` (پین تصویری + لینک) | 2 | T2.1, T1.6 | M | آداپتور |
| T2.9 | انتشار واقعی Threads و Pinterest | 2 | T2.7, T2.8 | S | audit |
| T3.1 | `prepare-video.mjs` (برش/کاور/زیرنویس) | 3 | T1.4 | L | فایل‌های آماده |
| T3.2 | `lib/adapters/youtube.mjs` | 3 | T3.1 | M | آداپتور |
| T3.3 | `lib/adapters/tiktok.mjs` + auditStatus gating | 3 | T3.1 | L | آداپتور |
| T3.4 | `lib/adapters/x.mjs` (متن + رسانه) | 3 | T1.3 | L | آداپتور |
| T3.5 | SOP آپلود دستی TikTok در OPERATIONS | 3 | T3.3 | S | سند |
| T3.6 | انتشار واقعی سه پلتفرم ویدیو | 3 | T3.2, T3.3, T3.4 | M | audit |
| T4.1 | `lib/analytics.mjs` + `scripts/analytics.mjs` | 4 | T1.10 | M | `runtime/analytics/` |
| T4.2 | `report-weekly.mjs` + `review/analytics.html` | 4 | T4.1 | M | گزارش |
| T4.3 | `lib/planner-signals.mjs` + آستانهٔ ۸ پست | 4 | T4.1, T1.1 | M | سیگنال |
| T4.4 | تست «هیچ عدد بدون منبع» | 4 | T4.1 | S | تست |
| T5.1 | `lib/adapters/aparat.mjs` | 5 | T3.1, T1.6 | M | آداپتور |
| T5.2 | `lib/adapters/bale.mjs` (baseUrl روی تلگرام) | 5 | T1.6 | S | آداپتور |
| T5.3 | `lib/adapters/eitaa.mjs` | 5 | T5.2 | M | آداپتور |
| T5.4 | کنترل RTL و locale پیش‌فرض fa | 5 | T1.3 | S | config |
| T5.5 | انتشار واقعی سه پلتفرم | 5 | T5.1, T5.3 | S | audit |

**مسیر بحرانی:** T0.4 → T0.6 → T1.5 → T1.6 → T1.8 → T1.12 → T1.14 → T2.3.

---

## Definition of Done — کل سیستم

سیستم وقتی «تمام» است که همهٔ این‌ها درست باشند. هیچ‌کدام قابل معاوضه با
دیگری نیست.

### عملکرد

- [ ] هر ۱۰ پلتفرم Tier 1 آداپتور فعال دارند و `contract-test` را پاس می‌کنند.
- [ ] حداقل یک پست واقعی روی هر پلتفرم از `idea` تا `verified` رفته است.
- [ ] پست چهارزبانه در یک اجرا به چهار مقصد مختلف منتشر شده است.
- [ ] کاروسل، ویدیو، متن تنها و متن+لینک هر چهار نوع روی حداقل یک
      پلتفرم واقعی کار کرده‌اند.

### ایمنی (قابل اثبات، نه ادعا)

- [ ] `prove-killswitch.mjs` و `prove-dryrun.mjs` در CI/`npm run verify` پاس.
- [ ] تلاش انتشار بدون تأیید → کد ۳ و هیچ درخواست شبکه‌ای.
- [ ] تغییر یک کاراکتر پس از تأیید → تأیید باطل، بازگشت به `validated`.
- [ ] انتشار دوبارهٔ همان payload به همان مقصد → مسدود (idempotency).
- [ ] قطع برق/ریبوت شبیه‌سازی‌شده وسط انتشار → هیچ پست تکراری ساخته نشده.
- [ ] `grep -rE "method:\s*'DELETE'|method:\s*'PATCH'" lib/adapters` خالی است.
- [ ] هر آداپتور `allowedEndpoints` دارد و HTTP کلاینت چیزی خارج از آن نمی‌فرستد.
- [ ] هیچ راز یا توکنی در repo نیست (`scripts/guard.mjs --check secrets`).

### داده

- [ ] `calendar.json` تنها منبع حقیقت است؛ هیچ نودی در n8n آن را نمی‌نویسد.
- [ ] پشتیبان روزانه خودکار ساخته می‌شود و یک بازیابی کامل با موفقیت
      آزمایش شده است.
- [ ] `audit.jsonl` بدون شکاف است: هر پست از `idea` تا وضعیت فعلی
      زنجیرهٔ رویداد کامل دارد.
- [ ] هیچ فایلی در `content/assets/` یا `content/drafts/` توسط سیستم حذف نشده.

### زبان و تجربهٔ مالک

- [ ] همهٔ پیام‌های CLI فارسی و با کد خروج درست.
- [ ] همهٔ پیام‌های تأیید تلگرام چهارزبانه و با پیش‌نمایش متن و تصویر.
- [ ] `review/index.html` آفلاین کار می‌کند (بدون اینترنت، بدون bot token).
- [ ] متن فارسی/عربی در پیش‌نمایش بدون شکست دوجهته و بدون letter-spacing.
- [ ] مالک می‌تواند فقط با `OPERATIONS.md` یک چرخهٔ کامل را انجام دهد
      (تأیید، ویرایش، رد، تعویق، بررسی نتیجه) بدون پرسیدن سؤال.

### عملیات

- [ ] `doctor` در ماشین تمیز (نصب تازه) کل سیستم را راه‌اندازی و تأیید می‌کند.
- [ ] رویهٔ «پست اشتباه» یک‌بار واقعاً تمرین شده است (روی یک حساب آزمایشی).
- [ ] رویهٔ «حالت publishing گیرکرده» یک‌بار تمرین شده است.
- [ ] نسخهٔ n8n و Node در `config/versions.json` ثبت و در `doctor` بررسی می‌شود.
- [ ] همهٔ workflowها روی نسخهٔ ثبت‌شدهٔ n8n import و اجرا می‌شوند.

### مستندات

- [ ] `ARCHITECTURE.md`, `PLAN.md`, `SAFETY.md`, `OPERATIONS.md` با کد
      هم‌خوان‌اند (نام اسکریپت‌ها، فایل‌ها، کدهای خروج).
- [ ] هیچ TODO، هیچ «بعداً»، هیچ عدد ساختگی در اسناد و گزارش‌ها نیست.
- [ ] `config/accounts.example.json` تنها فایل حساب در repo است.
