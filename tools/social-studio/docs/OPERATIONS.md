# Social Studio — راهنمای عملیات (برای مالک)

این سند برای کسی نوشته شده که برنامه‌نویس نیست. هر دستوری که در بلوک
خاکستری می‌بینی، **وجود دارد** و همین حالا اجرا می‌شود. اگر جایی رفتاری
طراحی شده ولی ساخته نشده، صریح نوشته‌ام: «ساخته نشده».

سه فایل دیگر کنار همین سند هستند:

- `ARCHITECTURE.md` — سیستم چطور ساخته شده و چه چیزی هنوز ساخته نشده
  (بخش ۹: وضعیت پیاده‌سازی).
- `PLAN.md` — ترتیب ساخت.
- `SAFETY.md` — چرا سیستم جلوی خودش را می‌گیرد.

**یک قانون بالاتر از همه:** اگر شک داری، توقف کن. یک فایل `runtime\PAUSED`
هیچ چیزی را خراب نمی‌کند. انتشار اشتباه خراب می‌کند.

---

## ۰. دستورهایی که واقعاً وجود دارند

همه از پوشهٔ `tools\social-studio` اجرا می‌شوند:

```powershell
cd "E:\Dental Lab Management\tools\social-studio"
```

| کار | دستور |
|---|---|
| وضعیت کلی | `node scripts\status.mjs` (یا `--json`) |
| بازرسی پیش از راه‌اندازی | `node scripts\preflight.mjs` |
| عیب‌یابی عمیق | `node scripts\doctor.mjs` |
| بررسی یک پست | `node scripts\validate.mjs --post <id>` |
| تأیید از خط فرمان | `node scripts\approve.mjs --post <id> --approver "owner:…"` |
| صفحهٔ مرور آفلاین | `node scripts\build-review.mjs` |
| همان صفحه به‌صورت سرور محلی | `node scripts\review-server.mjs` |
| خواندن فایل تصمیم‌ها | `node scripts\build-review.mjs --from-file decisions.json` |
| توقف / برداشتن توقف | `node scripts\guard.mjs --pause --reason "…"` / `--unpause --confirm` |
| بررسی دروازه | `node scripts\guard.mjs --check paused,dry-run,live --json` |
| انتشار یک پست (CLI) | `node scripts\publish.mjs --post <id> --platform <id>` |
| انتشار آزمایشی | `node scripts\publish.mjs --post <id> --platform <id> --dry-run` |
| حل پست گیرکرده | `node scripts\reconcile.mjs --post <id>` |
| مجوز اولین انتشار مقصد | `node scripts\confirm-target.mjs --platform <id> --yes` |
| فعال‌کردن حالت واقعی | `node scripts\live-enable.mjs --days 7 --yes` |
| لغو حالت واقعی | `node scripts\live-enable.mjs --revoke --yes` |
| پشتیبان | `node scripts\backup.mjs` |
| بازیابی (پیش‌نمایش) | `node scripts\restore.mjs` |
| بازیابی (واقعی) | `node scripts\restore.mjs <name> --yes` |
| گزارش هفتگی | `node scripts\report-weekly.mjs` |
| آمار خام | `node scripts\analytics.mjs` |
| صف زمان‌بندی | `node scripts\schedule.mjs` |
| آزمون دود | `node scripts\smoke.mjs` |
| تست قرارداد | `node scripts\contract-test.mjs` |
| اثبات کیل‌سوئیچ | `node scripts\prove-killswitch.mjs` |
| اثبات dry-run | `node scripts\prove-dryrun.mjs` |
| خودآزمایی دروازه | `node lib\guard.selftest.mjs` |
| اجرای n8n | `scripts\start-n8n.cmd` |

---

## ۱. هر روز در سه دقیقه

### ۱.۱ صبح: وضعیت را ببین

```powershell
node scripts\status.mjs
```

پنج بخش چاپ می‌شود:

```
۱) کلیدهای ایمنی
   PAUSED / DRY_RUN / LIVE_ENABLED و تاریخ انقضا

۲) پست‌ها
   تعداد پست در هر وضعیت (idea، drafted، validated، approved، …)

۳) صف تأیید
   پست‌هایی که در validated منتظر شما هستند

۴) سقف انتشار (Asia/Tehran)
   linkedin-company: امروز ۰/۱ — این هفته ۰/۵

۵) رویدادهای آخر
   پنج خط آخر runtime\audit.jsonl
```

سه چیز را نگاه کن: **کلیدهای ایمنی**، **صف تأیید**، **سقف‌ها**.
اگر `DRY_RUN فعال است` را دیدی، هیچ چیز واقعی منتشر نمی‌شود — این
پیش‌فرض ایمن است، نه خرابی.

### ۱.۲ آخرین نتیجه را چک کن

`status.mjs` سوئیچ `--last` ندارد. برای دیدن نتیجهٔ هر مقصد، به
`publish.results` در تقویم نگاه کن یا:

```powershell
Select-String -Path runtime\audit.jsonl -Pattern '"event":"publisher\.(published|failed|dry_run)"' |
  Select-Object -Last 10
```

وضعیت‌هایی که باید بشناسی:

| وضعیت | معنا | کار تو |
|---|---|---|
| `verified` | منتشر شد و خوانده شد | هیچ |
| `published` | منتشر شد | هیچ |
| `failed` | خطا خورد (`publish.lastError`) | بخش ۸ |
| `publishing` | در حال ارسال | اگر بیش از ۳۰ دقیقه ماند، بخش ۸ |
| `quarantined` | یک قاعده جلویش را گرفت | بخش ۲.۷ |

---

## ۲. چرخهٔ تأیید روزانه

### ۲.۱ پیام تأیید چه شکلی است

در تلگرام، از ربات:

```
🗂 درخواست تأیید انتشار
شناسه: 2026-12-01-case-story
هش: 9f2c41a0b3d1
پلتفرم‌ها: linkedin-personal, linkedin-company
زمان: 2026-12-01T10:00:00+03:30

🇮🇷 فارسی
[۳۰۰ کاراکتر اول متن]

🇬🇧 English
[۱۸۰ کاراکتر اول]

📎 فایل: case-story-01.jpg
```

زیر پیام چهار دکمه است: **تأیید**، **ویرایش**، **رد**، **۱ ساعت بعد**.
اگر پستی متن یا رسانه نداشته باشد، پیام تأیید برایش ساخته نمی‌شود.

**هش** همان اثر انگشت محتواست. اگر همان پست دو بار آمد، هش را مقایسه کن:
یکی هستند = یک محتوا.

### ۲.۲ تأیید (Approve)

دکمهٔ **تأیید** را بزن. ربات جواب می‌دهد:

```
✅ تأیید شد
شناسه: 2026-12-01-case-story
هش: 9f2c41a0b3d1
مقصد: linkedin-company, linkedin-personal
منتشرکننده فقط با همین هش اقدام می‌کند.
```

**معنای تأیید، دقیقاً این است:** «همین متن، با همین رسانه، به همین
مقصدها». نه بیشتر.

از خط فرمان هم می‌شود (همان زنجیره را ثبت می‌کند):

```powershell
node scripts\approve.mjs --post 2026-12-01-case-story --approver "owner:hiroy" --note "تأیید صبح"
```

اگر بعد از تأیید متن عوض شود، گردش‌کار تأیید را باطل می‌کند و پیام
می‌آید:

```
⚠️ محتوای این پست بعد از ارسال پیام تغییر کرده است. تأیید انجام نشد؛
پیام تازه‌ای با نسخهٔ فعلی ارسال می‌شود.
```

این خرابی نیست؛ محافظ است. **همیشه پیام جدید را تأیید کن.**

### ۲.۳ ویرایش (Edit)

دکمهٔ **ویرایش** جواب می‌دهد:

```
✏️ درخواست ویرایش ثبت شد.
شناسه: 2026-12-01-case-story
فایل: content/drafts/2026-12-01-case-story.json
فایل پیش‌نویس را اصلاح کنید؛ سپس نسخهٔ تازه برای تأیید ارسال می‌شود.
```

یعنی ویرایش در تلگرام **متن‌نویسی نیست**؛ پرچم ویرایش می‌زند. فایل
پیش‌نویس را با Notepad باز کن، متن همان locale را عوض کن، ذخیره کن.
گردش‌کار نسخهٔ تازه را اعتبارسنجی و پیام جدید می‌فرستد. تأیید قبلی
بی‌اثر شده است.

### ۲.۴ رد (Reject)

دکمهٔ **رد** پست را `archived` می‌کند:

```
🗄 رد شد و بایگانی گردید.
شناسه: 2026-12-01-case-story
```

دلیل رد در پیام پرسیده نمی‌شود؛ اگر دلیل مهم است، در همان لحظه برای
خودت یادداشت کن. رد کردن همیشه بهتر از تأیید با شک است.

### ۲.۵ یک ساعت بعد (Snooze)

دکمهٔ **۱ ساعت بعد** پیام را به تعویق می‌اندازد (مقدار پیش‌فرض ۶۰ دقیقه،
`APPROVAL_SNOOZE_HOURS`). برخلاف طراحی، **سقف سه‌بار وجود ندارد**؛
می‌توانی بی‌نهایت به تعویق بیندازی. پس خودت حواست باشد: پستی که ماه‌ها
در صف می‌ماند، تأیید کهنه است.

### ۲.۶ اگر تلگرام قطع بود (صفحهٔ آفلاین)

```powershell
node scripts\build-review.mjs
# صفحه ساخته شد: review\index.html — با file:// هم باز می‌شود
```

سه حالت دارد:

| حالت | دستور | نوشتن تصمیم |
|---|---|---|
| ساخت صفحه | `node scripts\build-review.mjs` | دانلود `decisions.json` و بعد `--from-file` |
| سرور محلی | `node scripts\review-server.mjs` | دکمه‌ها مستقیم در `runtime\approvals\<postId>.json` می‌نویسند (پورت ۸۰۹۹؛ `--port` برای تغییر) |
| خواندن فایل | `node scripts\build-review.mjs --from-file decisions.json` | همان پرونده‌های تأیید را می‌نویسد |

هر سه، در نهایت از `review\review.mjs` استفاده می‌کنند؛ آن فایل مرجع
است و این دو اسکریپت فقط پوستهٔ خط فرمان‌اند.

`--serve` فقط روی `127.0.0.1` گوش می‌دهد و به اینترنت نیاز ندارد.
تصمیم‌های نوشته‌شده در `runtime\approvals\` با
`node scripts\approve.mjs` ثبت نهایی می‌شوند (یا گردش‌کار تأیید آن‌ها را
می‌خواند، اگر پیکربندی شده باشد).

### ۲.۷ وقتی پست در قرنطینه است

از `status.mjs` یا پیام تلگرام کد خطا را می‌بینی (مثل
`E_PRICE_UNSOURCED` یا `CLINICAL_OUTCOME`). پوشهٔ `quarantine\` در کد
فعلی ساخته **نمی‌شود**؛ دلیل کامل اینجاست:

```powershell
node scripts\validate.mjs --post 2026-12-01-case-story
# هر نقض: کد، فیلد، و دلیل فارسی
```

متن یا دارایی را در `content\drafts\<id>.json` اصلاح کن و دوباره
`validate.mjs` بزن. اگر پاس شد، پست در صف تأیید برمی‌گردد.

### ۲.۸ اولین انتشار روی یک مقصد جدید

هیچ مقصدی بدون این مسیر زنده نمی‌شود. برای هر پلتفرم **یک‌بار**:

1. `node scripts\preflight.mjs` — باید همه سبز باشد.
2. مطمئن شو `runtime\DRY_RUN` وجود دارد (preflight خودش می‌سازد).
3. `node scripts\publish.mjs --post <postId> --platform <platformId> --dry-run`
4. `runtime\runs\<runId>\requests.jsonl` را باز کن؛ باید ببینی چه
   درخواستی **می‌رفت** (`wouldSend: true`) و هیچ سوکتی باز نشده.
5. **در خود پلتفرم برو و ببین هیچ پست جدیدی نیست.** این گام حذف‌شدنی
   نیست؛ تنها اثبات انسانی dry-run همین است.
6. `node scripts\confirm-target.mjs --platform <platformId> --yes` — این
   دستور فقط وقتی کار می‌کند که در `runtime\audit.jsonl` یک
   `publish.dry_run` موفق برای همان مقصد باشد.
7. `runtime\DRY_RUN` را پاک کن (یا بگذار بماند تا وقتی مطمئنی).
8. `node scripts\live-enable.mjs --days 7 --yes`.
9. یک پست واقعی بفرست و با چشم در پلتفرم ببین.

### ۲.۹ روشن کردن حالت زنده

```powershell
# ۱) توقف را بردار (اگر هست)
node scripts\guard.mjs --unpause --confirm

# ۲) dry-run را بردار — آگاهانه
Remove-Item runtime\DRY_RUN

# ۳) کلید زنده را صادر کن (اعتبار ۷ روز)
node scripts\live-enable.mjs --days 7 --yes
# ✅ LIVE_ENABLED ساخته شد … (هش هویت هر مقصد از accounts.json)
```

پیش‌شرط‌ها: `config\accounts.json` باید وجود داشته باشد و شناسهٔ حساب
داشته باشد (از `config\accounts.example.json` کپی کن). اگر `DRY_RUN`
بماند، `live-enable` با کد ۳ رد می‌کند.

هر ۷ روز باید دوباره اجرا شود. اگر فراموش کنی، کلید منقضی می‌شود و
سیستم **خودش** به dry-run برمی‌گردد — بدون خطا، فقط با کد
`LIVE_KEY_EXPIRED` در خروجی `guard.mjs`.

---

## ۳. بعد از انتشار: چه چیزی را چک کن

### ۳.۱ نتیجهٔ ارسال

`publish.results[]` در تقویم و `runtime\audit.jsonl`:

```powershell
(Get-Content content\calendar.json -Raw | ConvertFrom-Json).posts |
  Where-Object { $_.publish -and $_.publish.results } |
  ForEach-Object {
    "پست: $($_.id)  وضعیت: $($_.state)"
    $_.publish.results | Format-Table platform, ok, dryRun, externalId, url, error -AutoSize
  }
```

یا ساده‌تر: `runtime\audit.jsonl` را با `Select-String` روی
`publisher.published` ببین. هر رکورد `externalId`، `url` و زمان دارد.

روی لینک بزن. سه چیز را ببین: متن درست، تصویر درست، مقصد درست.
اگر یکی غلط بود → فوراً بخش ۸، ردیف «پست اشتباه».

### ۳.۲ اگر هیچ خبری نیامد

```powershell
node scripts\status.mjs
node scripts\reconcile.mjs --post <postId>
```

اگر `publishing` بود و بیش از ۳۰ دقیقه گذشته → بخش ۸.

---

## ۴. نگهداری هفتگی (۱۵ دقیقه، جمعه‌ها)

| # | کار | دستور | انتظار |
|---|---|---|---|
| ۱ | وضعیت کلی | `node scripts\status.mjs` | هیچ هشدار قرمز |
| ۲ | بازرسی محیط | `node scripts\preflight.mjs` | «همه بررسی‌های ضروری سبز» |
| ۳ | عیب‌یابی | `node scripts\doctor.mjs` | وابستگی‌ها و نصب n8n سالم |
| ۴ | اعتبار کلید | `node scripts\guard.mjs --check live --json` | `LIVE_KEY_VALID` یا انقضای نزدیک |
| ۵ | پشتیبان هفته | `node scripts\backup.mjs` | پوشهٔ جدید در `runtime\backups\` |
| ۶ | تمرین بازیابی | `node scripts\restore.mjs` | فقط پیش‌نمایش؛ چیزی عوض نمی‌شود |
| ۷ | گزارش هفته | `node scripts\report-weekly.mjs` | خلاصهٔ فارسی + شمارنده‌ها |
| ۷.۱ | آمار خام | `node scripts\analytics.mjs` | شمارش از audit، بدون فراخوانی API |
| ۸ | اثبات کیل‌سوئیچ | `node scripts\prove-killswitch.mjs` | ✅ چهار سناریو |
| ۹ | اثبات dry-run | `node scripts\prove-dryrun.mjs` | ✅ صفر `fetch` واقعی |
| ۱۰ | تست قرارداد | `node scripts\contract-test.mjs` | ۳۵ از ۳۵ |
| ۱۱ | صف تأیید | `node scripts\status.mjs` بخش ۳ | بیش از ۵ پست منتظر نماند |

ماهی یک‌بار:

- **تمرین بازیابی واقعی روی یک کپی:** پوشهٔ `runtime\backups\<name>` را
  در یک مسیر موقت تست کن؛ روی نسخهٔ اصلی `--yes` نزن مگر لازم شود.
- **بازبینی هشدارهای گاردریل:** اگر یک الگو مکرر گیر می‌دهد، در
  `config\guardrails.json` تنظیمش کن (بدون تغییر کد).
- **پاک کردن `PAUSED` فراموش‌شده:** `Test-Path runtime\PAUSED` — اگر هست
  و یادت نیست چرا، دلیل داخلش را بخوان.

---

## ۵. کارهایی که هرگز نباید بکنی

| هرگز | چرا | به‌جایش |
|---|---|---|
| **پوشهٔ `runtime\` را پاک نکن** | `published-index.json` دفتر ضد تکرار است. پاک شود، سیستم می‌تواند همان پست را دوباره بفرستد | پشتیبان بگیر و فایل‌های قدیمی را جدا کن |
| **وسط انتشار `calendar.json` را دستی ویرایش نکن** | گردش‌کار همان لحظه دارد فایل را می‌نویسد؛ ویرایش تو گم می‌شود | اول `node scripts\guard.mjs --pause --reason "…"`، بعد ویرایش، بعد `--unpause --confirm` |
| **متن یک پست `approved` را در فایل عوض نکن** | هش نمی‌خواند؛ نتیجه‌اش ابطال تأیید است، نه انتشار | از دکمهٔ ویرایش استفاده کن |
| **پوشه را در OneDrive / Dropbox / Google Drive نگذار** | همگام‌سازی با قفل فایل سازگار نیست؛ `calendar.json` می‌تواند نصفه شود | مسیر محلی مثل `E:\Dental Lab Management` |
| **`runtime\PAUSED` را «برای تست» بساز و پاک کن** | اگر یادت برود، سیستم ماه‌ها خاموش می‌ماند | `status.mjs` همیشه خط کلیدها را نشان می‌دهد |
| **ربات تلگرام را با کسی شریک نشو** | هر کسی در آن چت می‌تواند تأیید کند | یک چت خصوصی، فقط خودت؛ `TELEGRAM_OWNER_ID` را ست کن |
| **`config\accounts.json` را در git نگذار** | شناسه و مسیر توکن | `.gitignore` ریشه همین را می‌گیرد؛ فقط `accounts.example.json` بماند |
| **`content\assets\` را پاک نکن** | پست‌های زنده به همان فایل‌ها ارجاع دارند | فایل‌ها فقط اضافه می‌شوند |
| **حالت `publishing` را با Notepad «درست» نکن** | idempotency و state از هم جدا می‌شوند | `node scripts\reconcile.mjs --post <id>` |
| **توکن را در تلگرام یا فایل متنی نفرست** | هر کسی که ببیند می‌تواند به‌جای تو منتشر کند | فقط متغیر محیطی؛ در صورت لو رفتن، `SAFETY.md` بند R4 |
| **وسط انتشار لپ‌تاپ را نخوابان** | شبکه قطع می‌شود و نتیجه نامشخص می‌ماند | اگر خواباندی، بعد از بیدار شدن `reconcile` بزن |
| **`npm` را بدون `.cmd` اجرا نکن** | Execution Policy اسکریپت `npm.ps1` را بلاک می‌کند | `npm.cmd …` |

---

## ۶. آپلود دستی TikTok (وقتی حساب تأیید نشده)

TikTok برای انتشار عمومی از طریق API نیاز دارد برنامه‌اش تأیید شده باشد.
تا آن زمان، و تا وقتی اسکریپت آماده‌سازی خودکار ساخته شود:

1. متن چهارزبانه و رسانه را از `content\drafts\<postId>.json` بردار.
   (اسکریپت `prepare-video` **ساخته نشده**؛ کپشن و ویدیو را دستی آماده کن.)
2. ویدیو را با گوشی یا مرورگر در TikTok آپلود کن و کپشن را همان‌جا
   بگذار. ترجمهٔ جدید نساز؛ همان متنی را بگذار که تأیید شده.
3. لینک پست را جایی ثبت کن. ثبت خودکار
   (`register-manual`) **ساخته نشده**؛ حداقل یک خط در
   `runtime\audit.jsonl` با دستی اضافه کن:
   ```powershell
   Add-Content runtime\audit.jsonl '{"event":"manual.upload","platform":"tiktok","postId":"2026-12-01-case-story","url":"https://www.tiktok.com/@…/video/…"}'
   ```
4. `node scripts\status.mjs` را ببین؛ پست در تقویم `approved` می‌ماند.
   برای بستن پرونده، با تأیید خودت و در حالت `PAUSED`، وضعیت را دستی
   `published` کن — این استثنای مستند است چون ابزارش نیست.

قاعده: آپلود دستی یعنی «یک پست»، نه «ده پست». سقف همان پلتفرم رعایت
می‌شود.

---

## ۷. به‌روزرسانی n8n و بازگشت

n8n **محلی** نصب است، نه global: `tools\n8n\runtime`، و داده‌اش در
`tools\social-studio\runtime\n8n`. آپدیت یک عملیات با ریسک است.

### ۷.۱ قبل از هر آپدیت

```powershell
cd "E:\Dental Lab Management\tools\social-studio"

# ۱) توقف
node scripts\guard.mjs --pause --reason "n8n update"

# ۲) مطمئن شو چیزی وسط انتشار نیست
node scripts\status.mjs
# در بخش ۲ نباید پستی در publishing باشد

# ۳) پشتیبان داده‌های خودمان
node scripts\backup.mjs

# ۴) پشتیبان n8n (workflowها + پایگاه‌دادهٔ خودش)
New-Item -ItemType Directory -Force runtime\backups\n8n | Out-Null
Copy-Item runtime\n8n\.n8n\database.sqlite runtime\backups\n8n\database.sqlite -Force
```

نسخهٔ فعلی را ثبت کن:

```powershell
node -e "console.log(require('../../tools/n8n/runtime/node_modules/n8n/package.json').version)"
```

### ۷.۲ آپدیت

```powershell
cd "E:\Dental Lab Management\tools\n8n\runtime"
npm.cmd install n8n@<نسخهٔ هدف>
node -e "console.log(require('./node_modules/n8n/package.json').version)"
```

بعد برگرد و **قبل از هر چیز**:

```powershell
cd "E:\Dental Lab Management\tools\social-studio"
node scripts\doctor.mjs
node scripts\contract-test.mjs
node scripts\smoke.mjs
```

اگر همه سبز بود، `PAUSED` را بردار و یک dry-run بزن:

```powershell
node scripts\guard.mjs --unpause --confirm
node scripts\publish.mjs --post <postId> --platform <platformId> --dry-run
```

### ۷.۳ بازگشت (اگر چیزی شکست)

```powershell
node scripts\guard.mjs --pause --reason "n8n rollback"

cd "E:\Dental Lab Management\tools\n8n\runtime"
npm.cmd install n8n@<نسخهٔ قبلی>

cd "E:\Dental Lab Management\tools\social-studio"
Copy-Item runtime\backups\n8n\database.sqlite runtime\n8n\.n8n\database.sqlite -Force
node scripts\doctor.mjs
node scripts\contract-test.mjs
```

قواعد بازگشت:

- **نسخهٔ n8n و فایل `database.sqlite` یک جفت‌اند.** n8n قدیمی را با
  پایگاه‌دادهٔ آپدیت‌شده اجرا نکن (و برعکس).
- اگر آپدیت major بود، بازگشت همیشه شامل برگرداندن پایگاه‌داده است.
- قبل از برداشتن `PAUSED`، `status.mjs` را ببین که پستی در `publishing`
  گیر نکرده باشد.
- آپدیت را در روزی انجام بده که پست زمان‌بندی‌شده نداری.

---

## ۸. خطاهای رایج و کاری که باید بکنی

| پیام / نشانه | معنا | کار |
|---|---|---|
| `exit 3` / `PAUSED` | کیل‌سوئیچ روشن است | دلیل داخل `runtime\PAUSED` را بخوان؛ اگر حل شد `node scripts\guard.mjs --unpause --confirm` |
| حالت dry-run با اینکه انتظار «زنده» داشتی | `DRY_RUN` هست یا `LIVE_ENABLED` منقضی/نامعتبر | `node scripts\guard.mjs --check live --json` کد را نشان می‌دهد، بعد `node scripts\live-enable.mjs --days 7 --yes` |
| `TARGET_UNCONFIRMED` / `exit 7` | مقصد هنوز `targets\<id>.confirmed` ندارد | اول dry-run، بعد `node scripts\confirm-target.mjs --platform <id> --yes` |
| `سمت حساب … نیست` / `ACCOUNT_ID_MISSING` (exit 2) | `accounts.json` شناسه ندارد | از `accounts.example.json` کپی و شناسهٔ واقعی را بگذار |
| `SECRET_MISSING` (exit 2) | متغیر محیطی توکن ست نیست | نام متغیر را در پیام می‌بیند؛ همان را در محیط n8n/شل بگذار |
| `E_APPROVAL_HASH_MISMATCH` / `exit 5` | محتوا بعد از تأیید عوض شده | پیام جدید را تأیید کن؛ اگر عمدی نبود، بررسی کن |
| `STATE_*` / `exit 7` | پست در وضعیت نامناسب است (مثلاً `idea`) | اول تولید و اعتبارسنجی؛ ترتیب: idea → drafted → validated → quoted → approved |
| `E_PRICE_UNSOURCED` (exit 4) | قیمت یا واژهٔ «رایگان/تخفیف» بی‌منبع | از متن بردار یا `productId` معتبر بگذار؛ برای قیمت از کاتالوگ استفاده کن |
| `E_FACT_UNSOURCED` (exit 4) | عدد + اسم بدون رکورد در `facts.json` یا قدیمی‌تر از ۱۸۰ روز | عدد را حذف کن یا در `facts.json` با `verifiedAt` تازه ثبت کن |
| `E_CHARS_OVER` | متن از سقف پلتفرم بلندتر است | کوتاه کن |
| `CAP_PER_DAY` / `CAP_PER_WEEK` | سقف پلتفرم پر است | `config\platforms.json` را عوض نکن؛ فردا خودکار آزاد می‌شود |
| `E_TIMEOUT` / `E_NETWORK` مکرر | شبکه یا پلتفرم | `status.mjs` ببین؛ اگر تکرار شد `PAUSED` |
| `publishing` بیش از ۳۰ دقیقه | نتیجه نامشخص | `node scripts\reconcile.mjs --post <id>` و خروجی را بخوان |
| `IG_PUBLIC_URL_REQUIRED` | رسانهٔ IG/Threads/Pinterest باید URL عمومی داشته باشد | `asset.publicUrl` را روی یک آدرس عمومی بگذار (میزبانی خودکار ساخته نشده) |
| `LINKEDIN_VIDEO_CHUNKING` | ویدیو به بیش از یک قطعه نیاز دارد | ویدیوی کوتاه‌تر بده؛ آپلود چندقطعه‌ای پیاده نشده |
| `MEDIA_REQUIRED` | اینستاگرام بدون رسانه پست نمی‌گیرد | تصویر یا ویدیو اضافه کن |
| `E_ALLOWLIST_EMPTY` (exit 2) | آداپتور `allowedEndpoints` ندارد | تنظیم پلتفرم را درست کن؛ بدون allowlist انتشار واقعی ممنوع است |
| `EADDRINUSE 5678` | n8n قبلاً در حال اجراست | پنجرهٔ قبلی را ببند |
| دیسک پر | پشتیبان‌های قدیمی | `node scripts\backup.mjs --keep=8` |
| **پست اشتباه منتشر شد** | بدترین حالت | `SAFETY.md` بند R1 — دقیقاً به همان ترتیب |

---

## ۹. چه زمانی کمک بخواه

خودت می‌توانی حل کنی: هر پیامی که در جدول بخش ۸ هست.

کمک لازم است، اگر:

- `node scripts\doctor.mjs` قرمز است و دلیلش را نمی‌فهمی.
- `reconcile` نتیجهٔ `published` یا `not-published` نمی‌دهد.
- در audit رویداد `approval.granted` می‌بینی که خودت تأییدش نکردی.
- دو بار پشت‌سرهم بازیابی از پشتیبان شکست خورد.
- `prove-killswitch.mjs` یا `prove-dryrun.mjs` شکست می‌خورد.

در این حالت‌ها:

```powershell
node scripts\guard.mjs --pause --reason "نیاز به بررسی"
node scripts\status.mjs --json > runtime\diag-status.json
Get-Content runtime\audit.jsonl -Tail 50 > runtime\diag-audit.txt
```

این دو فایل را بفرست؛ توکن و متن پیش‌نویس در آن‌ها نیست (اگر هست، دستی
پاک کن). `collect-diag.mjs` که در طراحی بود **ساخته نشده**.

قاعدهٔ آخر: توقف، همیشه جواب درست است. هیچ‌کس به‌خاطر یک پست دیرتر
ناراحت نمی‌شود؛ اما یک پست اشتباه روی صفحهٔ شرکت، ماه‌ها یادش می‌ماند.
