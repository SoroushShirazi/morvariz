# lib — راهنمای کوتاه و جدول کد خروج

این پوشه منطق مشترک Social Studio است. هیچ وابستگی بیرونی ندارد؛ فقط Node
built-in و ESM (`.mjs`). هر ماژول یک مسئولیت دارد و همان را کامل انجام می‌دهد.

## نقشهٔ فایل‌ها

| فایل | مسئولیت |
|---|---|
| `guard.mjs` | تنها نقطهٔ تصمیم ایمنی: PAUSED، DRY_RUN، LIVE_ENABLED، تأیید مقصد |
| `http.mjs` | تنها لایهٔ شبکه: allowlist، کیل‌سوئیچ دوباره‌خوانده، backoff، dry-run بدون سوکت |
| `calendar.mjs` | تنها نویسندهٔ `content/calendar.json` (قفل + fsync + rename با تلاش دوباره) |
| `queue.mjs` | فقط `export * from './calendar.mjs'` برای سازگاری کد قدیمی |
| `state.mjs` | گذارهای مجاز چرخهٔ عمر پست و خط audit |
| `guardrails.mjs` | قواعد برند G01..G15 در حد پیاده‌شده (ادعا، قیمت، آمار، لوکیل، هشتگ…) |
| `limits.mjs` | سقف متن/رسانه/نسبت تصویر هر پلتفرم |
| `text-count.mjs` | شمارندهٔ مشترک کاراکتر: `utf16`، `grapheme`، `x-weighted` |
| `canonical.mjs` | JSON کانونیک و sha256 پایدار |
| `idempotency.mjs` | کلید یکتاسازی و ایندکس انتشار |
| `publish.mjs` | CLI انتشار؛ از `guard` و `http` استفاده می‌کند |
| `guard.selftest.mjs` | اثبات عملی دروازهٔ ایمنی با آداپتور جعلی |
| `adapters/*.mjs` | یک فایل به ازای هر نوع پلتفرم؛ فقط `http` می‌بینند، هرگز `fetch` |

## قواعد ثابت

1. **PAUSED مقدم است.** هر بررسی یک `stat` تازه است؛ نتیجه cache نمی‌شود.
   خطای خواندن (`EPERM`/`EACCES`) یعنی «متوقف»، نه «آزاد».
2. **حالت فقط از یک راه بالا می‌رود:** `runtime/LIVE_ENABLED` معتبر
   (JSON سالم، `expiresAt` در آینده، عمر حداکثر ۷ روز، `identityHashes`،
   `targets` شامل مقصد). `--dry-run` و `SOCIAL_STUDIO_FORCE_DRY=1` فقط
   حالت را پایین می‌آورند. هیچ سوئیچی حالت را به live نمی‌برد.
3. **اولین انتشار واقعی هر مقصد** نیاز به `runtime/targets/<platformId>.confirmed`
   دارد. نبودش یعنی exit 7 و پیام فارسی که دقیقاً نام فایل را می‌گوید.
4. **هیچ آداپتوری `fetch` ندارد.** همهٔ درخواست‌ها از `http.mjs` رد می‌شوند؛
   allowlist متد + هاست + پیشوند مسیر را می‌سنجد و متدهای حذف/ویرایش/تبلیغ را
   حتی اگر در allowlist باشند رد می‌کند.
5. **dry-run هیچ سوکتی باز نمی‌کند.** پاسخ مصنوعی با `dryRun: true` و یک خط
   در `runtime/runs/<runId>/requests.jsonl` ثبت می‌شود.

## جدول کد خروج (قرارداد n8n)

| کد | نام | معنا | n8n چه می‌کند |
|---|---|---|---|
| 0 | `OK` | موفق، یا dry-run کامل | ادامه |
| 1 | `USAGE` | آرگومان ناقص/ناشناس، ترکیب نامجاز سوئیچ‌ها | توقف + لاگ، بدون alert |
| 2 | `CONFIG` | فایل تنظیمات گم/خراب، پلتفرم خاموش، شناسه یا راز نبود | توقف + alert «نیاز به رسیدگی فنی» |
| 3 | `PAUSED` | `runtime/PAUSED` (یا ناخوانا) | توقف بی‌صدا، فقط audit |
| 4 | `RULE_VIOLATION` | نقض قواعد برند، سقف پلتفرم، سقف روزانه، محتوای تکراری | مسیر quarantine، بدون alert فوری |
| 5 | `APPROVAL_INTEGRITY` | هش تأیید نمی‌خواند / تأیید باطل شده | توقف + alert فوری به مالک |
| 6 | `ADAPTER_FAILURE` | خطای شبکه/پلتفرم یا پاسخ نامعتبر آداپتور | تلاش مجدد با backoff |
| 7 | `NEEDS_HUMAN` | مقصد تأییدنشده، وضعیت نامجاز، یا publishing رهاشده | توقف + پیام «اقدام لازم است» |

stdout همیشه **یک خط JSON** است و خطوط فارسی روی stderr می‌روند:

```json
{"ok":true,"code":"OK","error":null,"retryable":false,"dryRun":true,"externalId":"dryrun-…","url":"","data":{"wouldSend":true}}
```

## اجرای خودآزمایی

```powershell
node lib/guard.selftest.mjs
```

اگر یکی از سناریوها شکست بخورد، خروج غیرصفر می‌دهد و پوشهٔ موقت را برای
بررسی نگه می‌دارد.
