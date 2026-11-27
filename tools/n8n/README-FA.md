# اتوپست لینکدین با n8n — راهنمای فارسی (روی همین ویندوز)

## سوءتفاهم مهم
n8n پیج نمی‌سازه. پیج رو خودت باید دستی بسازی. n8n فقط پست آماده رو سر ساعت می‌ذاره.

تو گفتی: هر دو پیج. پس این‌جوری میشه:
- **پیج شخصی تو = فارسی** (تعامل بالا)
- **پیج شرکتی Morvariz = انگلیسی** (رسمی)
- عربی و آلمانی = چرخشی، هفته‌ای یکی، روی پیج شرکتی

## تو فقط ۲ کار دستی داری (۵ دقیقه)

### ۱. پیج شرکتی رو بساز (اگه نداری)
1. تو لینکدین برو: For Business > Create a Company Page
2. اسم: Morvariz — لوگو و کاور بذار
3. خودت باید Admin اون پیج باشی

### ۲. یک App تو LinkedIn Developers بساز (برای وصل شدن n8n)
1. برو به `developer.linkedin.com` > Create app
2. اسم: `morvariz-autopost` — همون Company Page رو بهش وصل کن
3. تب Products: این‌ها رو فعال کن:
   - Share on LinkedIn
   - Sign In Using LinkedIn
4. تب Auth: این آدرس رو تو Redirect URLs بذار:
   - `http://localhost:5678/rest/oauth2-credential/callback`
5. از تب Auth این دو تا رو کپی کن نگه دار:
   - Client ID
   - Client Secret
6. Scopes لازم: `openid profile email w_member_social w_organization_social r_organization_social`

همین. بقیه‌ش با من و n8n هست.

## نصب n8n روی همین ویندوز

پاورشل تو به‌خاطر ExecutionPolicy خطا داد. با CMD نصب کن:

```cmd
npm install -g n8n
n8n start
```

بعد برو به: `http://localhost:5678`

اگر پورت اشغاله:
```cmd
set N8N_PORT=5679
n8n start
```

یوزر و پسورد اول رو خودت بذار و نگه دار.

## وصل کردن لینکدین تو n8n (۲ تا Credential)

تو n8n برو Credentials > New > LinkedIn OAuth2:

1. **Credential اول = شخصی:**
   - اسم: `LinkedIn-Personal`
   - Client ID و Secret همون App بالا
   - OAuth رو بزن، با اکانت شخصی خودت لاگین کن

2. **Credential دوم = شرکتی:**
   - اسم: `LinkedIn-Company`
   - همون Client ID و Secret
   - OAuth رو بزن، تیک مدیریت Company Page رو بده

## ورک‌فلو آماده

فایل `linkedin-autopost.json` رو تو n8n ایمپورت کن:
Workflows > Import from File > انتخاب فایل

کاری که می‌کنه:
```
شنبه/دوشنبه/چهارشنبه ساعت ۹ صبح
  -> بعدی‌ترین پست پست‌نشده رو از queue.json بخون
  -> اگه فارسیه -> پست به پیج شخصی
  -> اگه انگلیسی/عربی/آلمانیه -> پست به پیج شرکتی
  -> تو queue.json علامت بزن posted + تاریخ
```

عکس‌ها از پوشه `marketing/linkedin/out/` خونده می‌شن.
n8n خودش آپلود عکس رو انجام میده، لازم نیست لینک عمومی بسازی.

## من محتوا رو از کجا به n8n میدم؟

من هر سری ۱۴ تا پست آماده می‌کنم تو این فایل:
`marketing/queue/linkedin-queue.json`

فرمت هر پست:
```json
{
  "id": "fa-001",
  "target": "personal",
  "lang": "fa",
  "text": "قلاب + متن + CTA + هشتگ",
  "image": "E:/Dental Lab Management/marketing/linkedin/out/carousel-a-01.png",
  "posted": false
}
```

تو هیچ کاری نمی‌کنی. n8n هر بار یک `posted:false` رو برمی‌داره و پست می‌کنه.

## برنامه زمانی پیشنهادی (هر دو پیج)

| روز | پیج شخصی (فارسی) | پیج شرکتی (انگلیسی) |
|-----|------------------|---------------------|
| شنبه | کاروسل فارسی | — |
| دوشنبه | — | پست انگلیسی + عکس محصول |
| چهارشنبه | ویدیو / تک‌عکس فارسی | — |
| پنجشنبه | — | پست انگلیسی (چرخشی یک هفته عربی، یک هفته آلمانی) |

یعنی بدون دخالت تو، ماهی ~۱۶ پست میره بالا.

## اخطار مهم: فول‌اتوماتیک محض نذار

لینکدین اگه ببینه ربات‌وار و پشت‌سرهم پست می‌ذاری، ریچ رو کم می‌کنه.
و از نظر محصول: ما اجازه نداریم عدد ساختگی، گواهی، یا قول CAD/AI بدیم.

پیشنهاد من:
- هفته اول: حالت Test — ورک‌فلو فقط Draft می‌سازه، تو با یک کلیک Approve می‌کنی
- از هفته دوم: اتومات کامل

اگه خواستی تایید با تلگرام بذاریم، بگو تا نود Telegram Approval رو اضافه کنم.
