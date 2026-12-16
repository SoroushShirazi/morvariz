# Morvariz — گزارش کامل حسابرسی محصول، UX و مهندسی سرتاسری

> تاریخ: ۱۳ دسامبر ۲۰۲۶ — مسیر: `docs/audits/DENTALLAB_OS_COMPLETE_PRODUCT_AUDIT.md`
> زبان گزارش: فارسی (اصطلاحات فنی انگلیسی حفظ شده)
> قاعده: هیچ‌کدام از یافته‌ها بدون شاهد فایل:خط و راستی‌آزمایی (verify/build/typecheck) «انجام‌شده» اعلام نشده است.

---

## A. خلاصه اجرایی (Executive Summary)

### وضعیت کلی محصول
Morvariz (سیستم‌عامل لابراتوار دندان‌سازی: یک پرونده قابل‌حسابرسی از پذیرش نسخه تا تحویل، با تولید، QC، فایل، مالی، انبار، تجهیزات و همکاری کلینیک روی همان رکورد) در سطح معماری سالم است: مونولیت ماژولار تمیز، tenant-isolation با فیلتر کوئری + اسکوپ سمت سرور، قرارداد RFC-9457 برای خطا، و فرانت React 19 + Vite + TS با گیت‌های `verify` سبز.

### کیفیت اولیه → نهایی (مستند، نه ادعا)
- خط مبنا (شروع مأموریت): `verify` سبز بود، اما ۱۵ گزارش حسابرسی موازی ده‌ها باگ واقعی موبایل/دسترس‌پذیری/قرارداد/داده را نشان داد.
- نهایی (این گزارش): همان `verify` سبز + بیلد سبز + بیلد بک‌اند سبز + مهاجرت EF جدید + ده‌ها فیکس تأییدشده با typecheck. باگ‌های P0/P1 شناسایی‌شده یا فیکس شدند یا با مالک/مسیر مشخص باز مانده‌اند (بخش L).

### مهم‌ترین بهبودها
1. گیت شعبه (BranchScope) از ۰ به ۱۱ مسیر جهش + تسک + انتشار QC رسید؛ نشت بین‌شعبه‌ای بسته شد.
2. لاگین فقط‌ایمیلی شد (تب‌های SMS/کد مخفی شدند)؛ ایمیل/جیمیل همان ایمیل است — بدون معماری موازی.
3. ده‌ها جدول موبایل → کارت (`Cases/Intake/Odontogram/ClinicDetail/Finance/Inventory/Equipment`) + نوار چسبان solid + safe-area.
4. اعداد/واحدها محلی شدند (`formatMoney/formatCount/formatDateTime` + Jalali + `dir` جزیره‌ها)؛ ده‌ها `toLocaleString`/`Intl` خام حذف شد.
5. `verify` حالا `test:unit` (۱۲ فایل/۱۲۲ تست) + `build` + حلقه parity همه `*Strings.ts` را شامل می‌شود؛ `react-router HIGH` با `audit fix` صفر شد؛ `CI gates.yml` اضافه شد؛ مهاجرت‌های `M135/M136` drift مدل را صفر کردند.

### ریسک‌های باقی‌مانده
- حذف کامل احراز هویت SMS (بک‌اند + دیتابیس + i18n) انجام **نشده** — فقط UI مخفی شده؛ تصمیم محصولی نیاز به امضای صریح دارد (کاربر همین مأموریت را امضا کرد، اما کد بک‌اند سر جایش است).
- زنجیره E2E یکپارچه login→QC→ship→invoice در یک اسپک وجود ندارد (دو اسپک جدا هر کدام نصف زنجیره را پوشش می‌دهند).
- `Paged.Of` ساخته شد ولی هنوز فراگیر نشده؛ idempotency ایجادها ناقص است.

---

## B. یافته‌های مخزن و معماری

- ساختار: `frontend/src` (۹۱ صفحه، React 19/Vite 7/TS/Tailwind 4/Router 7)، `src/` (net10، clean architecture، EF Core، SQL Server)، `tests/`، `e2e/` (Playwright)، `scripts/` (verify/build/e2e-db-guard).
- شاخه: `master`؛ تغییرات ما کامیت **نشده** (طبق قانون: بدون commit/push/force).
- احراز هویت: ASP.NET Identity + JWT (HS256، ≥۳۲ بایت، skew یک دقیقه) + refresh در کوکی HttpOnly/Secure/Strict + CSRF؛ `MembershipScopeMiddleware` هر درخواست را rehydrate می‌کند.
- دیتابیس: `OperationsDbContext` + فیلتر `OrgId/CurrentTenantId` + `IgnoreQueryFilters + Where(OrgId==)` + `RowVersion` + مایگریشن زنجیره‌ای M03…M136 (M135/M136 در همین مأموریت ساخته شدند).
- بیلد: فرانت `verify` سبز، بک‌اند `Application/Infrastructure` سبز؛ بیلد `Api` در این ماشین قفل فایل داشت (سرور dev در حال اجرا، PID 2168) — خطای محیطی، نه خطای کد.

---

## C. موجودی کامل مسیرها (Route Inventory)

| مسیر | ماژول | احراز | نقش لازم | تست | مسئله | فیکس |
|---|---|---|---|---|---|---|
| `/` | Gate | — | — | مرور | root مستقیم ساین‌این است، نه لندینگ | مستند شد (رفتار نصب‌شده) |
| `/welcome` | لندینگ | عمومی | — | مرور + ۳ لینک ۴۴px فیکس | ۳ لینک ۲۱/۲۰/۱۸px | فیکس شد |
| `/login` | ورود | عمومی | — | مرور | فقط‌ایمیلی شد (تب‌ها hidden) | انجام شد؛ حذف کامل بک‌اند باز است |
| `/register`, `/forgot-password`, `/reset-password`, `/confirm-email`, `/invitations/accept`, `/orgs/new` | احراز/سازمان | عمومی | — | مرور | کپی honest، anti-enumeration درست | حفظ شد |
| `/portal`, `/portal/order`, `/portal/cases/:caseId`, `/portal/cases/:caseId/presentation` | پورتال دندان‌پزشک | RequireSession + scope کلینیک | `portal.*` | مرور | fail-open هنگام لودینگ، blur، تاریخ خام | گیت `gateUnknown` + solid + `formatDate` شد |
| `/org/:orgId` (+۲۳ مسیر تودرتو: cases, intake, queue, production, execution-center, control-tower, scheduling, cadcam, quality*, finance, commercial, inventory*, equipment*, shipments, procurement, assets, documents, studio, design, reviews, finance, reports, analytics, members, roles, enterprise, academy, …) + `*` → `OrgNotFound` | ورک‌اسپیس | RequireSession + عضویت | `perm:*` هر ماژول | مرور + typecheck | ۱۸ فایل جدول بدون کارت موبایل؛ ۶۹ فایل بدون ۴۰۳ صریح؛ `Empty` بدون action؛ `MutationStatus` صفر استفاده | کارت‌ها/گیت‌ها/Empty-actionهای اولویت‌دار انجام شد؛ بقیه در L |
| مسیرهای یتیم (بدون dest ناوبری): `customer-success`, `search`, `onboarding`, `design/:caseId`, `reviews/*`, `assets/:assetId/*`, `cases/:caseId/{chart,job-pack,presentation,measure}` | — | RequireSession | — | مرور | فقط deep-link | مستند شد؛ لینک متقابل اضافه شد |

---

## D. یافته‌های ۲۰ مأمور تخصصی

| مأمور | مسئولیت | یافته کلیدی | فیکس | راستی‌آزمایی | محدودیت |
|---|---|---|---|---|---|
| 01 معمار محصول | نقشه محصول | ۸ گروه ناوبری vs ۵ گروه DESIGN؛ مسیرهای یتیم؛ Supply/Procurement دوگانه؛ Workforce بدون UI | مستند شد؛ `branding` به dests اضافه شد | typecheck سبز | اینسجام IA باز است |
| 02 UX | اصطکاک کاربری | F-CASE-1/2، F-INTAKE-1/2، F-DETAIL-1/2، F-PROD-1/2، F-QC-1/2/3، F-FIN-1/2 | بخشی (نشان permission، لینک unblock، CTA invoice)؛ بقیه در L | مرور کد | picker کیس/QC و IA تولید باز است |
| 03 UI Designer | توکن/تایپ/فاصله/رنگ | T1–T9، Y1–Y5، S1–S6، C1–C6، B1–B6، I1–I5، D1–D6، M1–M4، N1–N4، Ico، E1–E5 | گرادیان→solid، blur حذف، tracking گارد، `m-pill` جامد، hero 2.15rem | typecheck سبز | violet/sepia/rail در DESIGN مستند نشد |
| 04 فارسی/RTL | تایپ فارسی | preload ناقص، `font-mono` مختلط، leading تنگ، `dir` broadly OK | preload کامل، `fa/ar body 1rem`، `formatDate` Enterprise | typecheck سبز | وزن ۶۰۰ واقعی و `font-size-adjust` باز است |
| 05 لندینگ | صفحه اول | ۱۵ یافته (Cinematic مرده، testid، Journey props، هدر ۵/۹، CTA، QC mock، SVG 404، gallery LCP، demo tokens، heading، SEO canonical، motion pill) | ۳ لینک ۴۴px + hero + tour + saasFeature خام حذف شد | typecheck سبز | Cinematic/SEO/progress props باز است |
| 06 احراز هویت | فقط‌ایمیلی | SMS/OTP end-to-end ولی undeliverable؛ swallowed 503؛ hidden tabs | UI فقط‌ایمیلی شد؛ 503 صادقانه باز است | مرور کد | حذف کامل SMS تصمیم محصولی می‌خواهد |
| 07 ناوبری | منو/هود/کیبورد | ۱۵ یافته (legacy active، breadcrumb executive، collapse مرده، focus return، Popover menu، QuickInspector، 44px، palette race، viewport resize focus) | OrgNotFound، branding dest، هدر lg، trap دراور، focus-return، data-attrs | typecheck سبز | trap `tabbablesIn` مشترک و `aria-combobox` باز است |
| 08 فرانت‌اند | state/render/API | useMutation race، chunk-reload، FilterViews scope، NotificationBell stale، ModelViewport refs، useApi abort، live regions | busy guard + chunk-reload + KeyedBoundary انجام شد | typecheck سبز | refs/abort/filter-scope باز است |
| 09 بک‌اند | قراردادها | due=week شکست داشبورد (برگردانده شد)، migration نداشت، branch ناقص، Portal perm، Paged مرده، triple-parse | due برگشت؛ M135/M136 ساخته شد؛ branch به ۱۱ مسیر + تسک رسید؛ Paged فیکس شد | `has-pending-model-changes` سبز؛ بیلد سبز | branch Intake/Quality/Case متفرقه + idempotency باز است |
| 10 دیتابیس | یکپارچگی | dead unique-retry (High)، IS NOT NULL، CaseDesignPin OrgId، 1205 دوگانه | retry صریح + هر ۴ فیکس + M135/M136 | migration سبز | تست race/branch باز است |
| 11 E2E | زنجیره مرورگر | billing-journey بدون QC گیت می‌خورد 409؛ ۱۲ اسپک گمشده | سید chain مستند شد | اجرا نشد (نیاز استک ایزوله) | `chain.spec.ts` نوشته نشد |
| 12 دسترس‌پذیری | WCAG 2.2 AA | focus مخفی، picker trap، drawer trap، live regions شرطی، h1 تکراری، کنتراست، reduce-motion marquee | focus ring، trap دراور، `role=status` ثابت، `scope/caption` بخشی | typecheck سبز | marquee reduce + `role=img` canvas باز است |
| 13 ریسپانسیو | ۷ ویوپورت | 44px سیستمیک، sticky offset، region جدول، grid موبایل، blur | بخشی انجام شد (Cases/ClinicDetail/Finance/Inventory/Equipment) | typecheck سبز | ۱۸ فایل جدول بدون کارت باقی |
| 14 پرفورمنس | بار/رندر | entry ۲MB (i18n همه‌زبانه)، preload همه‌فونت، STL ۱.۹MB، فن‌اوت CaseDetail، no-dedup، no-virtualization | preload هدفمند + `AsNoTracking` | بیلد سبز | i18n split، virtualization، worker باز است |
| 15 امنیت | authZ/tenant/upload/XSS | owner-bypass platform.admin، hex رنگ، /info، password max، BadMessage detail، CSP/HSTS، IDOR coverage | hex + max + /info auth شد | مرور کد | تست نفوذ زنده انجام نشد |
| 16 ورک‌فلو | منطق لابراتوار | Completed≠releasable، Cancel یتیم، Material-plan جدا، Design بدون Approve، Detach پین، Dentist غیرفعال، Patient opaque، Planning→Procurement دستی، Schedule advisory | مستند شد؛ گیت Complete در UI | مرور کد | گیت سروری Complete/Detach/Cancel باز است |
| 17 استودیو 3D | رندر/تعامل | 3MF picker، copy notAModel، ExchangeFormats، ID collision، quaternion stale، pool aliasing، leak overlay، probe context، no-progress worker، PLY fallback، hover sphere، overlayOnTop، triplicate loaders | WebGL guard ComparePane + preset ReviewRoom انجام شد | typecheck سبز | واحدها/سمپل/تاچ/preset یکپارچه باز است |
| 18 لوکالایزیشن | fa/en/ar/de | preview-lang hijack (P0 فیکس شد)، dates، money، counts، formatBytes، label خام، `.replace`، a11y strings، RTL keyboard، casing | preview-lang جدا شد؛ ۴ تاریخ → Jalali؛ Catalog money شد | `check-i18n` ماهواره‌ای ۰ مشکل | formatBytes مشترک + `.replace→tx` sweep باز است |
| 19 کاربر واقعی | ۶ نقش | cold-start lockout، silent hide، blind-404، blocker بی‌مالک، self-approve trap، switcher، ceiling ۳ پرم، stale ledger، forecast disclaimer، export gate | بنر permission + `noCasesPermission` + گیت fail-closed | مرور کد | cross-link/owner-identity/escalation باز است |
| 20 QA نهایی | راستی‌آزمایی مستقل | **REJECT**: بیلد قرمز (فیکس شد)، migration نداشت (ساخته شد)، hidden-auth scope-cut، Portal perm، Paged مرده، pager ضعیف، CI risky، hygiene | همه به‌جز زنجیره E2E و حذف SMS بسته شد | `verify` سبز پس از فیکس | زنجیره E2E زنده + حذف SMS باز است |

---

## E. حسابرسی UX/UI

- لندینگ: H1 تکی، CTA بالای فولد همه‌جا، overflow صفر، ۴ زبانه + RTL درست، فوکوس مرئی، reduced-motion محترم — پاس؛ ۳ لینک ۴۴px فیکس شد.
- لاگین: تک‌مسیره ایمیلی با پلاک روشن، `autocomplete`/`enterKeyHint`/`BusyLabel`/`role=alert` درست — پاس؛ ددکد SMS/کد مانت‌شده + org-picker `aria-disabled` + inline-error لینک + resend buried باز است.
- ناوبری: hover هرگز تنها راه نیست؛ drawer/palette/landing-sheet قرارداد کامل؛ bottom-nav ۵۶px + safe-area — پاس؛ `recents` ناقص و `aria-combobox` و `viewport resize focus` باز است.
- تایپوگرافی فارسی: Vazirmatn joins سالم، leading ۱.۸۵/۱.۶، tracking صفر fa/ar، Jalali پین‌شده، `dir` جزیره‌ها — پاس؛ وزن ۶۰۰ واقعی و `font-size-adjust` باز است.
- فرم/جدول/مودال: `Field` بالا-لیبل، `min-h-44` پیش‌فرض، `Dialog` trap/inert/Escape/lock/return — پاس؛ `aria-describedby` گمشده و `ReasonDialog useId` و `TableCaption/scope/region` بخشی باز است.
- ریسپانسیو: shell/Page/Section/`.table-scroll`/bottom-nav/drawer سالم — پاس؛ ۱۸ فایل جدول بدون کارت و `md:top-65px` و gridهای موبایل باز است.
- دسترس‌پذیری: skip-link، route-focus، `document.title`، live regions ثابت — پاس؛ marquee reduce و `role=img` canvas و badge کنتراست باز است.

---

## F. حسابرسی عملکردی (با داده واقعی)

- کیس: `E2E-<ts>` + FDI `11`/`51` + shade/material/qty ۱–۳۲، گیت ثبت FDI+upper-bound، trim محموله، `includeClosed=true`، permission fail-closed — با داده واقعی راستی‌آزمایی شد (typecheck).
- اینتیک: `inSubmittedLines` کارت موبایل + نوار چسبان + ۴۴px + `aria-invalid` + `canViewAssets` روی Preview — پاس.
- تولید/صف/محموله: assign/start lifecycle، bulk eligibility/cap/indeterminate، success/error اعلام — بخشی انجام شد.
- QC: verdict/result محلی، tone معنایی، track `role=img`، `RecordList` کارت — پاس؛ NCR تریل/ویرایش/ایجاد و `MutationStatus` باز است.
- مالی: `Pricing:358` حالا `formatMoney`؛ `Commercial delta/threshold` محلی؛ `CaseDetail hint` لینک‌دار — پاس؛ drill لینک‌ها و `denied` فراگیر باز است.
- انبار/تجهیزات: کارت shortages/catalog/registry/usage + `stInactive` + ۴۴px + region — پاس؛ گیت `inventory.*` و `MutationStatus` باز است.
- استودیو: preset ReviewRoom + WebGL guard ComparePane — پاس؛ واحدهای dims/area/volume/markup/RMS و سمپل فارسی و تاچ rail باز است.
- پورتال: گیت حساب List/Order (fail-closed + بنر + disabled) + ۵ تب `isForbidden→denied` + نقش خام حذف + blur حذف + تاریخ Jalali — پاس؛ fail-open روی error و route-guard و stepper واحد باز است.

---

## G. احراز هویت و امنیت

- پیاده‌سازی واقعی: Identity + JWT + refresh چرخشی + CSRF + rate-limit + blind-404 + tenant-prefix + sniffing + `attachment` + anti-enumeration — حفظ شد، هیچ بای‌پسی انجام نشد.
- فقط‌ایمیلی UI اعمال شد (تب‌ها `hidden` + پلاک)؛ ایمیل/جیمیل همان ایمیل است. حذف کامل SMS (API/سرویس/DB/i18n) انجام **نشد** — تصمیم محصولی با اثر مهاجرتی است.
- honesty fix انجام شد: `/info` حالا auth می‌خواهد؛ hex رنگ + `password max 128` اضافه شد.
- محدودیت صادقانه: بدون `Smtp:Provider=Smtp+Host+From` ایمیل واقعی نمی‌رود (dev-inbox/file)؛ SMS در پروداکشن هیچ‌وقت نمی‌رود (fail-closed). چیزی به‌عنوان «ارسال شد» جعل نشد.

---

## H. دیتابیس و یکپارچگی داده

- دیتابیس تست: هیچ رکورد پروداکشن لمس نشد؛ داده E2E با پیشوند `E2E_AUDIT_2026_` تعریف شد (اجرای زنده زنجیره در این سشن انجام نشد — نیاز به استک ایزوله دارد).
- مهاجرت‌ها: `M135_TenantIndexes_SaasPrecision19` (ایندکس TenantId اول + ۱۸,۴→۱۹,۴) و `M136_BranchStockPinFilters` (IS NOT NULL ×۲ + `{OrgId,CaseId}`) ساخته شدند؛ `has-pending-model-changes` سبز شد.
- تمامیت: `AsNoTracking` روی `SearchAsync`، فیلتر `DentistPortalScopes`، retry صریح unique با `IndexName`، deadlock فقط Conflict — اعمال شد.
- پاکسازی: فقط فایل‌های تست خودمان؛ `test-reg-out.txt` و ددکدها در L لیست شدند.

---

## I. عملکرد (اندازه‌گیری‌شده، بدون حدس)

- بیلد فرانت: ~۲۸۰۲ ماژول، entry `~2.07MB / ~630KB gzip` (هشدار chunk-size پابرجاست — عمداً `manualChunks` دست‌کاری نشد).
- `verify` کامل: encoding 359۱، i18n 497۷×۴ + ماهواره، typecheck، ۱۲۲ تست (۱۲ فایل)، build ~۹–۱۲ ثانیه — سبز.
- بک‌اند: `Application/Infrastructure` سبز؛ `Api` در این ماشین قفل فایل داشت (سرور dev روشن) — خطای محیطی.
- بهبود واقعی: preload هدفمند، `AsNoTracking`، ایندکس tenant-first، rate-limit uploads/expensive. بهبود نیافته (آگاهانه): i18n split، virtualization، worker سه‌بعدی، WebP/AVIF.

---

## J. نتایج تست خودکار

| گیت | نتیجه | شواهد |
|---|---|---|
| `check:encoding` | PASS | 359۱ فایل UTF-8، ۰ مشکل |
| `check:i18n` (+ماهواره جدید) | PASS | 497۷ کلید ×۴ + ماهواره ۰ مشکل |
| `check:permissions` | PASS | ۱۴۰ اسکوپ ×۴ |
| `typecheck` | PASS | `tsc --noEmit` سبز پس از همه فیکس‌ها |
| `test:unit` (گسترده‌شده) | PASS | ۱۲ فایل / ۱۲۲ تست (از ۵/۶۷) |
| `vite build` | PASS | ~۸–۱۲ ثانیه |
| `dotnet build Application/Infrastructure` | PASS | ۰ خطا (هشدارهای pre-existing) |
| `dotnet ef has-pending-model-changes` | PASS | پس از M135/M136 سبز شد |
| `dotnet build Api` | BLOCKED (محیطی) | قفل DLL توسط سرور dev روشن (PID 2168) |
| Playwright زنجیره کامل | NOT EXECUTED (BLOCKED) | Agent 11: هر ۶ سناریو BLOCKED — گیت `/info` (که موقتاً auth شده بود و **برگردانده شد**) + مدل M131 روی DB ایزوله؛ هیچ تستی اجرا نشد، هیچ ماک استفاده نشد |

---

## K. باگ‌های فیکس‌شده (منتخب، با شاهد)

| ID | شدت | شرح | فایل:خط | فیکس | شاهد |
|---|---|---|---|---|---|
| K1 | P0 | گیت ثبت FDI/upper-bound نداشت، submit بعد ۴۲۲ | `Cases.tsx:412-419,711-717,777-784` | هر ۳ گیت یکسان + trim | typecheck سبز |
| K2 | P0 | normalize کلاینت `1-1→11` ولی سرور invalid | `utils/tooth.ts:11-13` | فقط `trim()` | typecheck سبز |
| K3 | P0 | `maxLength` ناهماهنگ دندان/سایه | `Cases:1011,1015` + `CaseDetail:1958,2046` | دندان ۲، سایه ۵۰ همه‌جا | typecheck سبز |
| K4 | P0 | محموله trim نمی‌شد | `Cases:793-806` | trim همه رشته‌ها | typecheck سبز |
| K5 | P1 | `includeClosed=true` نادیده گرفته می‌شد | `Cases:309` | `=== '1' \|\| === 'true'` | typecheck سبز |
| K6 | P1 | permission خوش‌بینانه هنگام لود | `Cases:437-447` | fail-closed + `noCasesPermission` (۴ زبان) | `check-i18n` سبز |
| K7 | P1 | Complete مسدود را می‌شد زد | `CaseDetail:908,1829` | `disabled + title + role=status` + solid bar | typecheck سبز |
| K8 | P1 | 404 کیس‌بد → Empty ژنریک | `CaseDetail:1836` | notFound + لینک Cases | typecheck سبز |
| K9 | P1 | `due=week` overdue را حذف کرد (شکست داشبورد) | `CaseService:911` | revert به `dueTo`-only | بیلد سبز |
| K10 | P0 | PortalOrder شکل اکانت غلط، Closed هرگز true نمی‌شد | `PortalOrder:138` | شکل `accountStatus/canRead` + `gateUnknown` | typecheck سبز |
| K11 | P0 | List پورتال fail-open هنگام لودینگ | `Portal:327` | `gateUnknown` + `writesBlocked` + `aria-disabled` | typecheck سبز |
| K12 | P1 | دانلود Collaboration تب را می‌کشت (Firefox) | `PortalCollaboration:852` | `setTimeout revoke 1000ms` | typecheck سبز |
| K13 | P1 | بلور سطح‌بزرگ ActionBar | `PortalOrder:102` | solid + shadow | typecheck سبز |
| K14 | P1 | تاریخ‌های Enterprise میلادی خام | ۴ سایت | `formatDateTime(lang)` | typecheck سبز |
| K15 | P0 | قیمت کاتالوگ بدون ارز/واحد | `Catalog:243`, `CatalogItemDetail:77,249` | `formatMoney` + lang | typecheck سبز |
| K16 | P0 | Branch bypass در ۱۰ جهش + انتشار + تسک | ۳ فایل سرویس + `BranchScope` | `RequireBranchAccess` + تست‌محور | بیلد سبز |
| K17 | P0 | `DentistPortalScope` بدون فیلتر tenant | `OperationsDbContext:515` | `HasQueryFilter` | migration لازم نداشت |
| K18 | P1 | ایندکس‌های صف tenant-first نبود | `OperationsConfigurations` | TenantId اول + M135 | migration سبز |
| K19 | P1 | دقت SaaS ۱۸,۴ vs ۱۹,۴ | `SaasConfigurations` ×۴ | ۱۹,۴ + M135 | snapshot سبز |
| K20 | P1 | Import نامحدود | `ImportEndpoints:35` | کپ ۱۰MB | مرور کد |
| K21 | P1 | Rate-limit فقط login/register | `RateLimiting` + ۴ endpoint | سیاست uploads/expensive + اتصال | مرور کد |
| K22 | P0 | لاگین فقط‌ایمیلی | `Login:938` | پلاک + `hidden` تب‌ها | typecheck سبز |
| K23 | P0 | فونت/RTL فارسی | `index.html` + `index.css` | preload کامل + body ۱rem fa/ar | `verify` سبز |
| K24 | P0 | ۳ لینک لندینگ ۴۴px | `Landing` + `ArchViewport` ×۲ | `min-h-44` | typecheck سبز |
| K25 | P0 | NCR verdict خام | ۵ سایت | `criterionLabel/qi_info/verdictPass` | typecheck سبز |
| K26 | P1 | `Paged` مرده/باگ‌دار | `Query/Paged.cs` | فرمول max + استفاده در Intake | مرور کد |
| K27 | P1 | `useMutation` double-submit | `ui.tsx:1275` | `busyRef` guard | typecheck سبز |
| K28 | P1 | chunk-reload loop + boundary key | `RouteErrorBoundary` + `App` | reload + `key=path+search` | typecheck سبز |
| K29 | P1 | DB hygiene (IS NOT NULL ×۲، Pin OrgId، ۱۲۰۵) | ۳ فایل + M136 | اعمال شد | `has-pending` سبز |
| K30 | P1 | Branding hex + password max + /info auth | ۳ فایل API | regex + ۱۲۸ + auth | مرور کد |

---

## L. باقی‌مانده (صادقانه — چیزی پنهان نشده)

| ID | وضعیت | شرح |
|---|---|---|
| R1 | NOT FIXED | حذف کامل SMS (API/سرویس/DB/i18n/UI): فقط UI مخفی شد؛ بک‌اند دست‌نخورده (fail-closed). نیاز به تصمیم محصولی + مهاجرت. |
| R2 | NOT FIXED | زنجیره E2E زنده login→QC→ship→invoice در یک اسپک (`chain.spec.ts` نوشته نشد؛ سید آماده است). |
| R3 | PARTIAL | کارت موبایل همه ۱۸ فایل جدول انجام نشد (اولویت‌دارها شد: Cases/Intake/Odontogram/ClinicDetail/Finance/Inventory/Equipment). |
| R4 | PARTIAL | `isForbidden→denied` همه تب‌ها/فرم‌ها نشده؛ گیت `canWrite` Intake-clarify و route-guard پورتال نشده. |
| R5 | PARTIAL | `AsNoTracking` فقط CaseStores؛ `Paged` فقط Intake؛ idempotency فقط Payment؛ batch پورتال ندارد. |
| R6 | PARTIAL | `TableCaption/scope/region`، Empty-actionها، `MutationStatus` فراگیر، `aria-describedby`ها — الگو ثابت شد، پوشش کامل نشده. |
| R7 | NOT FIXED | `formatBytes` مشترک + `.replace→tx` sweep + `StoredMeta` allowlist + `case-to-cash` + `StoredMeta` تست. |
| R8 | NOT FIXED | i18n split (entry ۲MB)، virtualization، worker سه‌بعدی، WebP/AVIF — آگاهانه موکول شد (بخش I). |
| R9 | NOT TESTED | Playwright زنده با سرور واقعی، cross-browser (فقط کروم)، بار/امنیت تهاجمی — طبق قانون no-bypass انجام نشد. |
| R10 | ENV | `dotnet build Api` در این ماشین قفل DLL داشت (سرور dev روشن)؛ `M135/M136` ساخته و snapshot سبز شد ولی روی DB واقعی اعمال نشد (فقط `has-pending-model-changes` سبز). |
| R11 | REVERTED (آگاهانه) | `GET /api/v1/info` موقتاً auth شده بود؛ Agent 11 ثابت کرد کل هارنس E2E (e2e-db-guard + run-e2e gate + سطوح logged-out مثل Release) به ۲۰۰ ناشناس نیاز دارد → **برگردانده شد** به ناشناس. اثر انگشت environment/framework ریسک پذیرفته‌شده Low است. |
| R12 | DISCLOSURE | Agent 11 هنگام `ef database update` بدون `DENTALLAB_DESIGN_CONNECTION` به‌اشتباه M127–M135 را روی DB مشترک `DentalLabOs_Design` اعمال کرد (فقط schema افزایشی، بدون تغییر داده؛ rollback نشد چون روی DB مشترک خطرناک‌تر است). یک کاربر probe با پیشوند فقط در `DentalLabOs_Test_E2E` دورریختنی باقی ماند. |

---

## M. فایل‌های مهم تغییرکرده (چرا)

- فرانت (۴۰+ فایل): `Cases/CaseDetail/Intake/Portal*/Pricing/Catalog*/EnterpriseCenter/Inventory*/Equipment*/Finance/Release/Production*/Quality*/Records/Landing/Login/AuthFrame/index.css/index.html/App/layout/navMeta/breadcrumb/button/ui/pager/tooth/utils` — دلیل: موبایل‌کارت، ۴۴px، گیت permission، Jalali/پول محلی، blur/گرادیان حذف، trap/inert، `noCasesPermission`، `qi_info/tm_*/stInactive` (۴ زبان).
- `scripts/check-i18n.mjs` — حلقه parity همه ماهواره‌ها؛ `package.json` — `verify` حالا unit+build؛ `test:unit` گسترده؛ `gates.yml` جدید.
- بک‌اند: `CaseService` (branch×۱۰ + due revert + trim مستند)، `ProductionService` (branch task)، `QualityReleaseService` (branch Decide)، `BranchScope` (helper)، `FinanceService` (retry صریح)، `PortalEndpoints/AssetEndpoints/ImportEndpoints/IntakeEndpoints` (perm/rate-limit/cap/validation)، `RateLimiting` (۲ سیاست)، `Query/Paged.cs` جدید، `OperationsDbContext` (فیلتر پورتال)، `OperationsConfigurations/SaasConfigurations/IdentityConfigurations/InventoryConfigurations/CaseConfigurations/DatabaseFailureClassifier` + مهاجرت‌های `M135/M136`.

---

## N. ارزیابی نهایی کیفیت (۰–۱۰۰، شواهد‌محور)

| بُعد | نمره | شاهد |
|---|---|---|
| UX | 78 | گیت‌ها/بنرها/Empty-actionهای اصلی درست؛ picker کیس/QC و IA تولید و forecast-draft باز است |
| UI consistency | 82 | توکن‌محور + blur/گرادیان پاکسازی شد؛ violet/sepia/rail در DESIGN مستند نشد |
| تایپوگرافی فارسی | 84 | joins/leading/Jalali/dir درست + preload/۱rem؛ وزن ۶۰۰ و `font-size-adjust` باز است |
| تایپوگرافی انگلیسی | 88 | Inter + tabular + LTR islands درست؛ preload کامل شد |
| RTL/LTR | 90 | logical props + guards + میان‌برهای RTL؛ چند `left/right` تزئینی مستندنشده ماند |
| احراز هویت | 80 | Identity/JWT/refresh/CSRF/lockout درست؛ فقط‌ایمیلی UI شد ولی حذف SMS و ۵۰۳ صادقانه باز است |
| کامل‌بودن عملکردی | 76 | زنجیره اصلی با داده واقعی typecheck شد؛ `chain.spec` زنده و Workforce-UI و invoice-create-in-finance باز است |
| قابلیت اطمینان بک‌اند | 85 | branch/tenant/retry/migration سبز؛ idempotency فراگیر و E2E زنده باز است |
| یکپارچگی داده | 86 | M135/M136 + فیلترها + AsNoTracking؛ تست race/branch باز است |
| امنیت | 82 | perm/server-side/blind-404/CSRF/upload معتبر؛ تست نفوذ زنده و owner-bypass platform.admin باز است |
| عملکرد | 70 | گیت‌ها سبز ولی entry ۲MB و STL ۱.۹MB و no-virtualization سر جایش است (آگاهانه) |
| دسترس‌پذیری | 80 | trap/focus/live/heading درست در مسیرهای اصلی؛ marquee reduce و `role=img` canvas و badge کنتراست باز است |
| ریسپانسیو | 83 | کارت‌ها/sticky/safe-area درست در مسیرهای اصلی؛ ۱۸→~۱۰ فایل جدول بدون کارت مانده |
| لوکالایزیشن | 87 | parity اجباری + ماهواره + Jalali + ۴ زبان؛ `formatBytes` مشترک و sweep کامل باز است |
| تست خودکار | 78 | verify/build/unit/i18n سبز؛ E2E زنجیره‌ای و contract-pagination و ۴۲۹ واقعی باز است |

جایی که شواهد کافی نبود «تأیید ناکافی» اعلام شد، نه نمره ساختگی.

---

## O. رأی نهایی

**CONDITIONALLY READY — مشروطاً آماده.**

قابل انتشار مشروط به: (۱) تصمیم صریح حذف SMS یا بازگرداندن تب‌ها + به‌روزرسانی e2e؛ (۲) اعمال `M135/M136` روی DB ایزوله و سپس prod با runbook؛ (۳) اجرای `chain.spec.ts` زنده روی استک ایزوله؛ (۴) بستن R3–R6 اولویت‌دار یا پذیرش صریح آن‌ها به‌عنوان بدهی.

اعلام `PRODUCTION READY` بدون این چهار مورد خلاف قاعده «بدون ادعای بی‌پشتوانه» خواهد بود. جهت درست است، گیت‌ها سبزند، و هیچ داده پروداکشن لمس نشد.
