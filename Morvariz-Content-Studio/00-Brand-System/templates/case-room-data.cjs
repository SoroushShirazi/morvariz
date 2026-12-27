/*
 * CASE ROOM / اتاق پرونده — episode data for 18 ten-slide Instagram carousels (3 volumes).
 * Every episode is a synthetic demo case; no real patient or clinic data.
 */
module.exports = [
  {
    id: '2026-12-27-case-room-001-version',
    slug: 'cr-001-version',
    caseNo: '۰۰۱',
    caseEn: 'CR-001',
    scheduledAt: '2026-12-27T18:00:00+03:30',
    motif: 'version',
    accent: '#FF5B2E',
    genre: { fa: 'نسخه‌ها و تحویل کار', en: 'versions and handoffs', ar: 'النسخ والتحويل', de: 'Versionen und Übergaben' },
    coverTitle: 'نسخهٔ دوم را کی دید؟',
    coverHook: 'همان یک تغییر، سه جا پراکنده است؛ صف تولید هنوز نسخهٔ ۱ را می‌سازد.',
    coverStamp: 'پروندهٔ ۰۰۱ · اتاق پرونده',
    scene: {
      kicker: 'شروع پرونده · سه‌شنبه',
      time: '۱۶:۴۲',
      place: 'کلینیک ← لابراتوار',
      lead: 'دکتر زنگ می‌زند تا مطمئن شود تغییر رنگ رسیده. تکنسین می‌گوید آخرین چیزی که دیده نسخهٔ ۱ بوده. هیچ‌کس اشتباه نمی‌کند؛ هر کس فقط تکه‌ای از پرونده را در جیب خودش دارد.',
      lines: [
        { who: 'دکتر', text: 'رنگ را A2 کردم، فرم لبه هم عوض شد.' },
        { who: 'تکنسین', text: 'ما نسخهٔ ۱ را داشتیم.' },
        { who: 'پذیرش', text: 'فکر کردم پیام تلفنی کافی است.' },
      ],
    },
    evidence: {
      tag: 'سند ۱ / پیام و گفت‌وگو',
      stamp: 'ثبت‌نشده',
      title: 'تغییر رنگ، بیرون از پرونده',
      subtitle: 'بازسازی گفت‌وگوی نمایشی',
      visual: 'none',
      rows: [
        { k: 'کانال تغییر', v: 'پیام صوتی + تماس تلفنی' },
        { k: 'ثبت روی پرونده', v: 'هیچ‌کدام از تغییرها' },
        { k: 'نسخهٔ فعال تولید', v: 'نسخهٔ ۱ — رنگ A1، لبهٔ گرد' },
      ],
      notes: [
        { text: 'پیام صوتی روی پرونده نیست', cls: 'n1' },
        { text: 'برگهٔ کنار میز فقط دست تکنسین است', cls: 'n2' },
      ],
    },
    compare: {
      tag: 'سند ۲ / دو روایت از یک کار',
      leftTitle: 'نسخهٔ روی میز',
      leftTag: 'V2',
      rightTitle: 'نسخهٔ در تولید',
      rightTag: 'V1',
      rows: [
        { label: 'رنگ', a: 'A2', b: 'A1', bad: true },
        { label: 'فرم لبه', a: 'تیزتر', b: 'گرد', bad: true },
        { label: 'آخرین ثبت', a: 'برگهٔ دستی', b: 'نسخهٔ ۱', bad: false },
      ],
      verdict: 'اختلاف وارد تولید شد',
      note: 'نسخهٔ دوم نه روی پرونده ثبت شد، نه به صف تولید رسید؛ فقط در پیام و برگه ماند.',
    },
    root: {
      kicker: 'زنجیرهٔ اتفاق',
      statement: 'تصمیم در حافظهٔ سه نفر پخش شد و هیچ‌کدام مالکش نبود.',
      nodes: [
        { n: '۰۱', label: 'کلینیک', sub: 'پیام صوتی و شفاهی' },
        { n: '۰۲', label: 'پذیرش', sub: 'تماس بدون ثبت' },
        { n: '۰۳', label: 'تکنسین', sub: 'برگهٔ کنار میز' },
        { n: '۰۴', label: 'تولید', sub: 'هنوز روی نسخهٔ ۱', broken: true },
      ],
      breakNote: 'شکاف بین برگهٔ میز و صف تولید؛ تصمیم وارد پرونده نشد.',
      verdict: 'هر تغییر تا ثبت نشود، رسمی نیست.',
    },
    cost: {
      kicker: 'هزینهٔ واقعی',
      word: 'دوباره‌کاری',
      lead: 'هیچ عددی در گزارش نیامد؛ همین سه چیز کافی است که پرونده را گران کند.',
      impacts: ['نوبت بیمار عقب افتاد', 'یک پروتز دوباره ساخته شد', 'اعتماد بین دو تیم ترک خورد'],
      note: 'زمان + اعتماد',
    },
    rule: {
      label: 'قاعدهٔ اتاق پرونده · ۰۰۱',
      statement: 'یک پرونده، یک نسخهٔ معتبر.',
      points: [
        { title: 'ثبت کن', text: 'هر تغییر تا روی پرونده ثبت نشود، رسمی نیست.' },
        { title: 'نام ببر', text: 'تأییدکنندهٔ تغییر باید روی همان ردیف معلوم باشد.' },
        { title: 'نگه دار', text: 'نسخهٔ قبلی پاک نمی‌شود؛ کنارش می‌ماند تا قابل برگشت باشد.' },
      ],
    },
    morvariz: {
      label: 'در Morvariz',
      statement: 'تغییر روی همان پرونده می‌نشیند و نسخهٔ فعال را همه از یک جا می‌خوانند.',
      rows: [
        { time: '۱۶:۰۵', who: 'کلینیک', text: 'نسخهٔ ۱ ثبت شد', tag: 'ثبت' },
        { time: '۱۶:۳۸', who: 'دکتر', text: 'تغییر: A2، لبهٔ تیزتر', tag: 'تغییر' },
        { time: '۱۶:۴۱', who: 'تکنسین', text: 'تغییر روی پرونده ثبت شد؛ نسخهٔ قبلی هم کنارش ماند', tag: 'تأیید' },
        { time: '۱۶:۴۲', who: 'تولید', text: 'تولید از همان پرونده می‌خواند؛ سابقهٔ تغییر هم معلوم است', tag: 'تولید' },
      ],
      footer: 'پرسش «کدام نسخه معتبر است؟» دیگر به تماس تلفنی نیاز ندارد.',
    },
    bench: {
      label: 'کارت میز · ببر و بچسبان',
      title: 'قبل از شروع کار، این چهار خط را چک کن.',
      items: [
        'نسخهٔ فعال روی پرونده معلوم است',
        'نام تأییدکنندهٔ تغییر ثبت شده',
        'پیام صوتی به یک ردیف روی پرونده تبدیل شده',
        'تولید از آخرین تغییر خبر دارد',
      ],
      footer: 'اتاق پرونده · پروندهٔ ۰۰۱',
    },
    closing: {
      quote: 'حافظهٔ آدم‌ها جای نسخه‌ها نیست.',
      cta: 'این را برای تیمی بفرست که نسخه‌ها را در گفت‌وگو نگه می‌دارد.',
      next: 'پروندهٔ بعدی: اسکن ناقص',
      foot: 'CASE ROOM / اتاق پرونده · ۰۰۱',
    },
    caption: {
      fa: "— 2026-12-27-case-room-001-version\n\nتغییر رنگ و فرم لبه پیش‌تر گفته شده بود، اما روی میز ساخت فقط برگهٔ نسخهٔ اول دیده می‌شد. دکتر خیالش راحت بود که حرفش رسیده است؛ تکنسین هم نسخهٔ تازه‌ای ندیده بود.\n\nمشکل از آدم‌ها نبود. تصمیم تازه در یک پیام صوتی مانده بود، نسخهٔ قبلی روی برگه‌ای کنار میز بود و صف تولید از همان نسخهٔ قدیمی می‌خواند. وقتی کار با نشانهٔ اشتباه جلو رفت، هزینه‌اش به شکل دوباره‌کاری برگشت و نوبت بیمار هم جابه‌جا شد.\n\nMorvariz تغییر را روی همان پرونده می‌نشاند تا نسخهٔ فعال از یک رکورد خوانده شود. نسخهٔ قبلی هم کنارش می‌ماند تا برگشت به آن، اگر لازم شد، سخت نباشد.\n\nپایان شیفت، از تولید بپرس نسخهٔ فعال این کار را از کجا خوانده است. اگر پاسخ یک پیام یا یک برگهٔ کنار میز بود، همان‌جا جای تغییر را روی پرونده مشخص کن.\n\nاین پرونده نمایشی است و داده‌هایش ساختگی‌اند.",
      en: "— 2026-12-27-case-room-001-version\n\nOn Tuesday at 16:42, the clinic calls to check a shade change. The dentist had switched to A2 with a sharper edge, but that decision arrived only as a voice note. The bench technician still has version 1, A1 with a rounder edge, and production is working from version 1 as well. The slip beside the bench shows where the new decision went: it was not entered on the case record.\n\nRework can follow from that gap. An appointment moves, bench time is spent twice, and confidence between clinic and laboratory weakens. A change needs a place on the case record, with the approver named and the earlier version retained for reference. Morvariz records changes on the case record itself, so reception, the bench, and production see the same decision. Slide 9 has a bench card for the checks to make before work starts. If your team keeps versions in chat threads, pass this case to the person who usually tracks them down. This is a demonstration case, and the details shown are fictional.",
      ar: "— 2026-12-27-case-room-001-version\n\nالثلاثاء ١٦:٤٢. يتصل الطبيب بالمختبر: «عدّلت اللون إلى A2، هل وصلتكم؟» يقول الفني إنه رأى النسخة الأولى فقط، وهي الأخيرة التي اطّلع عليها.\n\nلا أحد يُخفي معلومة. القرار الجديد في رسالة صوتية، والنسخة السابقة على ورقة بجانب الطاولة، وقائمة انتظار الإنتاج ما زالت على النسخة الأولى. ثلاث ذاكرات تحمل ثلاث قطع من ملف الحالة، ولا أحد يملك الصورة كاملة.\n\nالنتيجة إعادة عمل: يتأخر موعد المريض، ويعيد الفني قضاء الوقت على العمل نفسه، وتنكسر ثقة الفريقين ببطء.\n\nالمطلوب أبسط من ذلك: نسخة فعّالة واحدة يراها الجميع، واسم المعتمِد مسجلًا على ملف الحالة، والنسخة السابقة محفوظة بجانبها بدل حذفها. في Morvariz يُكتب كل تعديل على ملف الحالة نفسه، فيقرأ الإنتاج النسخة التي وافق عليها الطبيب قبل دقائق.\n\nمرّر الشرائح واحفظ بطاقة الطاولة في الشريحة ٩، وشارك هذا المنشور مع فريق ما زالت نسخُه تعيش داخل المحادثات. هذا ملف حالة تجريبي، وبياناته افتراضية ولا تتضمن أي بيانات حقيقية لمريض أو عيادة.",
      de: "(`2026-12-27-case-room-001-version`)\n\nDienstag, 16:42. Die Praxis ruft an: „Ich habe den Farbton auf A2 geändert – ist die Änderung angekommen?\" Die Zahntechnikerin sagt, die letzte Version, die sie gesehen habe, sei die vom Montag gewesen.\n\nDie neue Entscheidung steckt in einer Sprachnachricht, die alte auf einem Zettel neben der Werkbank, und die Produktion arbeitet noch mit Version 1. Drei Erinnerungen halten drei Teilstücke; der Gesamtüberblick fehlt.\n\nEs folgt Nacharbeit: Ein Termin verschiebt sich, am selben Auftrag wird ein zweites Mal gearbeitet, und das Vertrauen zwischen Praxis und Labor bekommt einen Riss.\n\nDer Ausweg ist überschaubar: eine gültige Version, der Name der freigebenden Person und die vorherige Version – aufbewahrt statt gelöscht. In Morvariz landet eine Änderung auf derselben Fallakte, sodass Praxis und Labor denselben Stand lesen.\n\nBlättern Sie bis Folie 9: Dort liegt die Werkbankkarte für Ihr Team. Leiten Sie diese Folge gern weiter, wenn Versionen bei Ihnen noch in Chatverläufen gesucht werden.\n\n*Demo-Fall: Personen und Angaben sind frei erfunden. Gezeigt werden keine echten Patienten- oder Klinikdaten.*",
    },
    hashtags: {
      fa: ['#Morvariz', '#اتاق_پرونده', '#لابراتوار_دندانسازی'],
      en: ['#Morvariz', '#CaseRoom', '#DentalLab'],
      ar: ['#Morvariz', '#DentalLab', '#إدارة_الملفات'],
      de: ['#Morvariz', '#DentalLab', '#Fallakte'],
    },
  },

  {
    id: '2026-12-27-case-room-002-impression',
    slug: 'cr-002-impression',
    caseNo: '۰۰۲',
    caseEn: 'CR-002',
    scheduledAt: '2026-12-27T21:00:00+03:30',
    motif: 'arch',
    accent: '#7FE0D4',
    genre: { fa: 'ورودی و اسکن', en: 'intake and scans', ar: 'الاستقبال والاسكان', de: 'Annahme und Scans' },
    coverTitle: 'اسکن ناقص',
    coverHook: 'اسکن در صف بود، اما یک گوشهٔ قوس پوشش نداشت. کسی سؤال را نپرسید.',
    coverStamp: 'پروندهٔ ۰۰۲ · اتاق پرونده',
    scene: {
      kicker: 'شروع پرونده · صبح',
      time: '۰۹:۱۰',
      place: 'اتاق اسکن ← پذیرش',
      lead: 'فایل اسکن رسیده و در صف تولید است. مسئول اسکن می‌بیند یک سمت قوس ناقص است. اگر امروز کار شروع شود، فردا دیر است؛ اگر امروز بپرسد، شاید امروز حل شود.',
      lines: [
        { who: 'مسئول اسکن', text: 'یک گوشه از قوس افتاده؛ شروع کنم؟' },
        { who: 'پذیرش', text: 'دکتر عجله دارد.' },
        { who: 'مسئول اسکن', text: 'عجله‌اش با حدس من حل نمی‌شود.' },
      ],
    },
    evidence: {
      tag: 'سند ۱ / فایل اسکن',
      stamp: 'ناقص',
      title: 'پوشش قوس کامل نیست',
      subtitle: 'نمونهٔ نمایشی — بدون اطلاعات بیمار',
      visual: 'scan',
      rows: [
        { k: 'فایل', v: 'Lower_Arch_v2 (نمونه)' },
        { k: 'وضعیت پوشش', v: 'یک ناحیهٔ باز در یک سمت قوس' },
        { k: 'سؤال روی پرونده', v: 'هنوز ثبت نشده' },
      ],
      notes: [
        { text: 'ناحیهٔ ناقص با دایره مشخص شده', cls: 'n1' },
        { text: 'ادامه ندادن، تصمیم است؛ ثبتش کن', cls: 'n2' },
      ],
    },
    compare: {
      tag: 'سند ۲ / دو مسیر برای یک فایل',
      leftTitle: 'شروع با حدس',
      leftTag: 'امروز',
      rightTitle: 'توقف تا پاسخ',
      rightTag: 'همان روز',
      rows: [
        { label: 'وضعیت کار', a: 'در جریان، حدسی', b: 'در انتظار پاسخ', bad: true },
        { label: 'شاهد روی پرونده', a: 'یادداشت شخصی', b: 'سؤال و پاسخ ثبت‌شده', bad: true },
        { label: 'مسئول پیگیری', a: 'نامعلوم', b: 'مسئول اسکن و پذیرش', bad: false },
      ],
      verdict: 'توقف کوتاه، جلوی ساخت دوباره را می‌گیرد',
      note: 'هر روزی که ابهام بی‌جواب بماند، اصلاح فایل سخت‌تر و دیرتر می‌شود.',
    },
    root: {
      kicker: 'زنجیرهٔ اتفاق',
      statement: 'ابهام بی‌جواب وارد خط تولید شد و آن‌جا تبدیل به حدس شد.',
      nodes: [
        { n: '۰۱', label: 'دریافت فایل', sub: 'اسکن در صف' },
        { n: '۰۲', label: 'مشاهدهٔ نقص', sub: 'گوشهٔ قوس ناقص' },
        { n: '۰۳', label: 'تولید', sub: 'بدون پاسخ کلینیک', broken: true },
        { n: '۰۴', label: 'کشف دوباره', sub: 'بعد از شروع ساخت' },
      ],
      breakNote: 'بین مشاهدهٔ نقص و تولید، یک سؤال ثبت‌نشده فاصله انداخت.',
      verdict: 'ابهام را قبل از تولید بنویس، نه بعد از آن.',
    },
    cost: {
      kicker: 'هزینهٔ واقعی',
      word: 'توقف',
      lead: 'توقف کوتاه برای پرسیدن، از ساخت دوباره ارزان‌تر است؛ حتی وقتی دکتر عجله دارد.',
      impacts: ['زمان ساخت صرف حدس شد', 'فایل اصلاح‌شده دیرتر رسید', 'فشار به تکنسین و پذیرش منتقل شد'],
      note: 'یک سؤال، دو روز اختلاف',
    },
    rule: {
      label: 'قاعدهٔ اتاق پرونده · ۰۰۲',
      statement: 'ابهام را قبل از تولید بنویس، نه بعد از آن.',
      points: [
        { title: 'سؤال', text: 'سؤال را با جزئیات روی پرونده ثبت کن؛ «مشکل دارد» کافی نیست.' },
        { title: 'مسئول', text: 'معلوم باشد چه کسی منتظر پاسخ است و چه کسی پیگیری می‌کند.' },
        { title: 'انتظار', text: 'وضعیت کار تا رسیدن پاسخ «در انتظار» بماند، نه «در جریان».' },
        { title: 'پاسخ', text: 'جواب و فایل اصلاحی هم روی همان پرونده بماند.' },
      ],
    },
    morvariz: {
      label: 'در Morvariz',
      statement: 'سؤال و پاسخ کنار همان پرونده می‌مانند؛ تا پاسخ نیاید، تولید با همان فایل ناقص شروع نمی‌کند.',
      rows: [
        { time: '۰۹:۱۰', who: 'مسئول اسکن', text: 'سؤال ثبت شد: پوشش قوس ناقص', tag: 'سؤال' },
        { time: '۰۹:۱۲', who: 'پذیرش', text: 'سؤال برای کلینیک ارسال شد', tag: 'پیگیری' },
        { time: '۰۹:۳۵', who: 'کلینیک', text: 'اسکن اصلاح‌شده پیوست شد', tag: 'پاسخ' },
        { time: '۰۹:۳۶', who: 'تولید', text: 'تولید تا رسیدن اسکن اصلاح‌شده صبر کرد', tag: 'تولید' },
      ],
      footer: '«در انتظار پاسخ» یک حالت واقعی است، نه تأخیر پنهان.',
    },
    bench: {
      label: 'کارت میز · ببر و بچسبان',
      title: 'قبل از شروع با اسکن، این چهار خط را چک کن.',
      items: [
        'کامل بودن پوشش قوس و لبه‌ها چک شد',
        'سؤال با توضیح و تصویر روی پرونده ثبت شد',
        'مسئول پیگیری پاسخ معلوم است',
        'تولید تا رسیدن پاسخ آزاد نشد',
      ],
      footer: 'اتاق پرونده · پروندهٔ ۰۰۲',
    },
    closing: {
      quote: 'توقف یک روز، ارزان‌تر از ساخت دوباره است.',
      cta: 'این را برای مسئول پذیرش یا اسکن لابراتوار بفرست.',
      next: 'پروندهٔ بعدی: سفارش ۱۷:۵۰',
      foot: 'CASE ROOM / اتاق پرونده · ۰۰۲',
    },
    caption: {
      fa: "— 2026-12-27-case-room-002-impression\n\nگوشهٔ باز قوس را همان صبح دیدی و پذیرش هم گفت دکتر عجله دارد. شروع‌کردن کار وسوسه‌انگیز است؛ فایل در صف است و همه منتظرند تولید راه بیفتد. ولی اگر آن ناحیه بعد از شروع ساخت پیدا شود، راه برگشت از اصلاح فایل سخت‌تر و دیرتر می‌شود.\n\nسؤال را پیش از آزادکردن کار روی پرونده بنویس و روشن کن چه کسی جواب را پیگیری می‌کند. تا پاسخ نیامده، وضعیت کار در انتظار می‌ماند؛ این تعلل نیست، همان مکث کوتاهی است که جلوی ساخت دوباره را می‌گیرد. سؤال، پاسخ و اسکن اصلاح‌شده کنار هم روی پرونده می‌مانند؛ Morvariz لازم نمی‌گذارد حدس صبح در پایان کار توضیح داده شود.\n\nدفعهٔ بعد، پیش از رزرو دستگاه، ناحیهٔ ناقص را روی خود پرونده مشخص کن. اگر جواب هنوز نیامده، کار را در جریان نشان نده.\n\nاین پرونده نمایشی است و داده‌هایش ساختگی‌اند.",
      en: "— 2026-12-28-case-room-002-impression\n\nA scan reaches the laboratory and joins the production queue, but the scan technician can see that one corner of the arch has no coverage. Reception says the dentist is in a hurry. Urgency explains the pressure, without supplying the missing coverage. Starting on a guess may only delay discovery of the gap until fabrication is under way, when bench time has already been spent and the corrected file still has to arrive.\n\nLogging the question early gives the clinic a chance to respond that day. The question belongs on the case record, with a named person responsible for following it up. The case then stays in a waiting status until the reply arrives, and the answer is stored beside the question with the corrected file. Morvariz holds production release until that response is recorded on the case record. Slide 9 has a bench card with those checks. Forward this to scan or reception colleagues where urgent work often starts before questions are raised. This is a demonstration case, and the details shown are fictional.",
      ar: "— 2026-12-27-case-room-002-impression\n\nوصل ملف المسح وانضم إلى قائمة انتظار الإنتاج. لاحظ مسؤول المسح أن زاوية من القوس بلا تغطية. قالت الاستقبال إن الطبيب مستعجل، لكن الاستعجال لا يجيب عن سؤال ناقص.\n\nلو بدأ العمل اليوم لظهر النقص بعد التصنيع: ضاع وقت الفني، ووصل ملف المسح المصحح متأخرًا، وعاد العمل إلى البداية. أما لو سُجّل السؤال قبل البدء، فقد يصل الجواب في اليوم نفسه ويتقدم العمل على أساس صحيح.\n\nالطريق الثاني يحتاج عادة واحدة واضحة: اكتب السؤال في ملف الحالة مع صورة للموضع الناقص، وسمِّ المسؤول عن المتابعة، وأبقِ حالة العمل «بانتظار رد العيادة» حتى يصل الجواب. سجّل النقص بوصفه **عدم مطابقة** مفتوحة، وأرفق الرد وملف المسح المصحح بالسؤال نفسه عند إغلاقها.\n\nفي Morvariz يبقى السؤال والجواب على ملف الحالة، فلا ينطلق الإنتاج على تخمين. احفظ بطاقة الطاولة في الشريحة ٩، وشارك هذا المنشور مع مسؤول الاستقبال أو مسؤول المسح في مختبرك قبل بدء العمل التالي على عجل. هذا ملف حالة تجريبي، وبياناته افتراضية ولا تتضمن أي بيانات حقيقية لمريض أو عيادة.",
      de: "(`2026-12-27-case-room-002-impression`)\n\nEin Scan ist eingetroffen und steht in der Produktionsliste. Im Scanraum fällt auf: Eine Ecke des Bogens ist nicht erfasst. Die Annahme meldet, die Praxis habe es eilig. Eile ersetzt eine fehlende Antwort nicht.\n\nBeginnt die Arbeit heute, wird die Lücke erst nach der Fertigung sichtbar: Zeit ist verbraucht, die korrigierte Datei trifft später ein, der Auftrag beginnt von vorn. Wird die Frage vor Arbeitsbeginn in der Fallakte erfasst, kann eine Antwort noch am selben Tag vorliegen.\n\nDer zweite Weg braucht eine feste Gewohnheit: die Frage mit Details an der Fallakte notieren, die Zuständigkeit für die Nachfrage benennen und den Status bis zur Antwort auf „wartend\" setzen. Antwort und korrigierte Datei bleiben neben der ursprünglichen Frage.\n\nIn Morvariz bleiben Frage und Antwort an derselben Fallakte, damit die Produktion nicht auf Vermutungen startet.\n\nSehen Sie sich Folie 9 an und bewahren Sie die Werkbankkarte für den nächsten Scan mit Lücke auf.\n\n*Demo-Fall: Personen und Angaben sind frei erfunden. Gezeigt werden keine echten Patienten- oder Klinikdaten.*",
    },
    hashtags: {
      fa: ['#Morvariz', '#اتاق_پرونده', '#لابراتوار_دندانسازی'],
      en: ['#Morvariz', '#CaseRoom', '#DentalLab'],
      ar: ['#Morvariz', '#DentalLab', '#إدارة_الملفات'],
      de: ['#Morvariz', '#DentalLab', '#Fallakte'],
    },
  },

  {
    id: '2026-12-28-case-room-003-urgent',
    slug: 'cr-003-urgent',
    caseNo: '۰۰۳',
    caseEn: 'CR-003',
    scheduledAt: '2026-12-28T00:00:00+03:30',
    motif: 'clock',
    accent: '#F2B35C',
    genre: { fa: 'سفارش فوری', en: 'urgent orders', ar: 'الطلبات المستعجلة', de: 'Eilaufträge' },
    coverTitle: 'سفارش ۱۷:۵۰',
    coverHook: '«تا شب لازم دارم» با خودش چهار جای خالی دارد؛ عجله آن‌ها را پر نمی‌کند.',
    coverStamp: 'پروندهٔ ۰۰۳ · اتاق پرونده',
    scene: {
      kicker: 'شروع پرونده · عصر',
      time: '۱۷:۵۰',
      place: 'کلینیک ← پذیرش',
      lead: 'تماس می‌آید: «دکتر گفت تا امشب لازم داریم.» سفارش ثبت می‌شود، اما نه نسخهٔ نهایی معلوم است، نه کسی مسئول تحویل را می‌شناسد. عجله شروع می‌کند و خطا را جلو می‌اندازد.',
      lines: [
        { who: 'کلینیک', text: 'امشب لازمش داریم.' },
        { who: 'پذیرش', text: 'نسخهٔ تأییدشده را داریم؟' },
        { who: 'کلینیک', text: 'همان قبلی دیگر...' },
      ],
    },
    evidence: {
      tag: 'سند ۱ / فرم سفارش',
      stamp: 'ناقص',
      title: 'سفارش فوری، اطلاعات ناقص',
      subtitle: 'فرم نمایشی — بدون اطلاعات بیمار',
      visual: 'none',
      rows: [
        { k: 'سؤال‌های فایل', v: 'بی‌جواب' },
        { k: 'نسخهٔ تأییدشده', v: 'ندارد' },
        { k: 'رنگ و فرم', v: '«همان قبلی»' },
        { k: 'مسئول تحویل', v: '«یک نفر می‌آید»' },
      ],
      notes: [
        { text: 'فوریت جای نسخهٔ نهایی را نمی‌گیرد', cls: 'n1' },
        { text: 'تحویل بدون نام مسئول، زمان ندارد', cls: 'n2' },
      ],
    },
    compare: {
      tag: 'سند ۲ / دو نوع ورودی',
      leftTitle: 'ورودی فوریِ ناقص',
      leftTag: 'الان',
      rightTitle: 'ورودی آمادهٔ شروع',
      rightTag: 'همان عصر',
      rows: [
        { label: 'نسخه', a: 'معلوم نیست', b: 'تأییدشده', bad: true },
        { label: 'رنگ و فرم', a: 'ارجاع شفاهی', b: 'کد + عکس مرجع', bad: true },
        { label: 'تحویل', a: '«یک نفر»', b: 'مسئول + روش + ساعت', bad: true },
        { label: 'سؤال‌های فایل', a: 'بی‌جواب', b: 'جواب روی پرونده', bad: true },
      ],
      verdict: 'سفارش فوری با اطلاعات کامل شروع می‌شود',
      note: 'اگر یکی از این جواب‌ها خالی است، سفارش هنوز فوری نیست؛ ناقص است.',
    },
    root: {
      kicker: 'زنجیرهٔ اتفاق',
      statement: 'چهار جای خالی با حدس پر شد؛ همان حدس‌ها وسط کار برگشتند.',
      nodes: [
        { n: '۰۱', label: 'درخواست فوری', sub: 'بدون نسخهٔ نهایی' },
        { n: '۰۲', label: 'شروع با حدس', sub: 'رنگ و فرم شفاهی', broken: true },
        { n: '۰۳', label: 'تغییر وسط کار', sub: 'اطلاعات از راه می‌رسد' },
        { n: '۰۴', label: 'تحویل دیر', sub: 'هر دو تیم تحت فشار' },
      ],
      breakNote: 'بین درخواست و شروع، اطلاعات کامل ثبت نشد.',
      verdict: 'هر حدس، وسط کار برمی‌گردد.',
    },
    cost: {
      kicker: 'هزینهٔ واقعی',
      word: 'عجله',
      lead: 'عجله فقط تاریخ را جلو می‌اندازد؛ چیزی که کار را سریع‌تر تحویل می‌دهد وضوح است.',
      impacts: ['حدس وسط تولید به دوباره‌کاری تبدیل شد', 'مسئول تحویل تا آخرین لحظه معلوم نبود', 'استرس به تکنسین و پذیرش منتقل شد'],
      note: 'سرعت بی‌وضوح = تأخیر',
    },
    rule: {
      label: 'قاعدهٔ اتاق پرونده · ۰۰۳',
      statement: 'هر حدس، وسط کار برمی‌گردد.',
      points: [
        { title: 'نسخه', text: 'نسخهٔ نهایی و نام تأییدکننده روی پرونده ثبت شود.' },
        { title: 'مرجع', text: 'رنگ و فرم با کد و عکس مرجع مشخص شود، نه با «همان قبلی».' },
        { title: 'ابهام', text: 'سؤال‌های فایل و اسکن قبل از شروع پاسخ داده شوند.' },
        { title: 'تحویل', text: 'مسئول، روش ارسال و زمان واقعی از همان ابتدا نوشته شود.' },
      ],
    },
    morvariz: {
      label: 'در Morvariz',
      statement: 'در این پرونده، سفارش فوری تا کامل‌شدن اطلاعاتش صبر می‌کند؛ فوریت روی پرونده ثبت می‌شود، حدس نه.',
      rows: [
        { time: '۱۷:۵۰', who: 'پذیرش', text: 'سفارش فوری ثبت شد، اطلاعات ناقص علامت خورد', tag: 'ثبت' },
        { time: '۱۷:۵۲', who: 'کلینیک', text: 'نسخهٔ تأییدشده و عکس رنگ پیوست شد', tag: 'تکمیل' },
        { time: '۱۷:۵۵', who: 'تولید', text: 'ورودی کامل شد؛ کار فوری در صف جلو آمد', tag: 'تولید' },
        { time: '۱۸:۰۵', who: 'تحویل', text: 'تحویل‌گیرنده و روش ارسال برای زمان ارسال یادداشت شد', tag: 'تحویل' },
      ],
      footer: 'فوریت روی پرونده ثبت می‌شود؛ حدس نه.',
    },
    bench: {
      label: 'کارت میز · ببر و بچسبان',
      title: 'قبل از قبول سفارش فوری، این چهار جواب را بگیر.',
      items: [
        'نسخهٔ نهایی کدام است و چه کسی تأییدش کرده؟',
        'رنگ و فرم با چه کد و عکس مرجعی مشخص شده؟',
        'فایل یا اسکن جای سؤال دارد؟ جوابش کجاست؟',
        'تحویل با چه کسی، با چه روشی و چه زمانی است؟',
      ],
      footer: 'اتاق پرونده · پروندهٔ ۰۰۳',
    },
    closing: {
      quote: 'کار فوری با وضوح شروع می‌شود، نه با حدس.',
      cta: 'این را برای پذیرش یا مدیری بفرست که سفارش‌های فوری می‌گیرد.',
      next: 'پروندهٔ بعدی: رنگ A2 که A1 شد',
      foot: 'CASE ROOM / اتاق پرونده · ۰۰۳',
    },
    caption: {
      fa: "— 2026-12-28-case-room-003-urgent\n\nتماس عصر کوتاه بود: تا امشب لازم داریم. اما سفارش ناقص وارد شد؛ نسخهٔ نهایی تأیید نشده بود، رنگ و فرم با اشاره‌ای کلی به کار قبلی گفته شده بود و تحویل‌گیرنده هم مشخص نبود. سؤال‌های فایل هم بی‌جواب مانده بود.\n\nکار که با این حدس‌ها شروع شد، وسط تولید برگشتند؛ رنگ عوض شد، مسئول تحویل عوض شد و برنامهٔ عصر از دست رفت. عجله فقط ساعت تحویل را جلو کشیده بود.\n\nنسخهٔ تأییدشده و مرجع رنگ که روی پرونده باشند، Morvariz اولویت فوری را روی ورودی کامل باز می‌کند.\n\nپیش از واردکردن سفارش فوری به صف، از کلینیک بخواه نسخه و عکس مرجع را پیوست کند و تحویل را با نام مسئولش ببندد. اگر یکی از این‌ها حاضر نبود، سفارش را ناقص علامت بزن، نه آماده.\n\nاین پرونده نمایشی است و داده‌هایش ساختگی‌اند.",
      en: "— 2026-12-28-case-room-003-urgent\n\nAt 17:50 the clinic calls: the work is needed that night. Reception logs the order at once, yet several details are still open. Approval for a final version has not been recorded, shade and form are described only as “the same as before”, questions attached to the file await answers, and delivery is to be handed to “someone”. Those gaps may look minor under time pressure, but they tend to return later as changes during production.\n\nFour answers are worth getting before an urgent order is accepted. Confirm the final version and its approver, then the shade code with a reference photo, the replies to open file questions, and the delivery owner, method, and time. Writing those answers on the case record gives the deadline a clearer foundation. Morvariz opens urgent priority only when intake information is complete on the case record. Keep the bench card on slide 9 where it can be found during the next rush call. This is a demonstration case, and the details shown are fictional.",
      ar: "— 2026-12-28-case-room-003-urgent\n\nالساعة ١٧:٥٠ تتصل العيادة: «نحتاجه الليلة». يُسجَّل الطلب، لكن أربع خانات تبقى فارغة: لا نسخة نهائية معتمدة، واللون والشكل وُصفا بأنه «كالسابق»، وأسئلة ملف المسح بلا جواب، والمستلم «أحدهم».\n\nحين يبدأ العمل على التخمين تعود التخمينات في منتصف الإنتاج: يتبدل اللون، ويتبدل مسؤول التسليم، وتأتي إعادة العمل. الاستعجال قدّم الموعد على الورق، لكن الوضوح هو ما قدّم العمل فعليًا.\n\nقبل قبول طلب عاجل خذ إجابات عن أربعة أسئلة: ما النسخة النهائية ومن اعتمدها؟ ما رمز اللون وصورته المرجعية؟ هل في ملف المسح أسئلة مفتوحة، وأين جوابها؟ ومن يستلم، وبأي طريقة، ومتى؟ اكتب الإجابات الأربع على ملف الحالة نفسه.\n\nفي Morvariz لا تُفتح الأولوية العاجلة إلا بعد اكتمال مدخلات ملف الحالة. احفظ بطاقة الشريحة ٩ في متناول اليد، وشارك المنشور مع من يستقبل الطلبات العاجلة في مختبرك. هذا ملف حالة تجريبي، وبياناته افتراضية ولا تتضمن أي بيانات حقيقية لمريض أو عيادة.",
      de: "(`2026-12-28-case-room-003-urgent`)\n\nUm 17:50 ruft die Praxis an: „Wir brauchen es heute Abend.\" Der Auftrag wird erfasst, aber vier Angaben fehlen: Die finale Version ist nicht freigegeben, Farbton und Form sind nur als „wie vorher\" beschrieben, Dateifragen sind offen, und als Empfänger steht nur „jemand\" da.\n\nBeginnt die Arbeit auf Vermutungen, kommen diese mitten in der Produktion zurück: Der Farbton ändert sich, die Kontaktperson für die Übergabe wechselt, Nacharbeit entsteht. Eile hat nur den Termin vorgezogen; Klarheit bringt den Auftrag voran.\n\nBevor Sie einen Eilauftrag annehmen, klären Sie vier Punkte: finale Version und freigebende Person, Farbcode mit Referenzfoto, Antworten zu den offenen Dateifragen sowie Person, Weg und Zeitpunkt der Übergabe. Tragen Sie die Antworten an derselben Fallakte ein.\n\nIn Morvariz rückt ein Eilauftrag erst in die Priorität, wenn die nötigen Angaben in der Fallakte stehen.\n\nNotieren Sie sich die Werkbankkarte auf Folie 9 – beim nächsten Eilauftrag müssen Sie nicht erst suchen.\n\n*Demo-Fall: Personen und Angaben sind frei erfunden. Gezeigt werden keine echten Patienten- oder Klinikdaten.*",
    },
    hashtags: {
      fa: ['#Morvariz', '#اتاق_پرونده', '#مدیریت_لابراتوار'],
      en: ['#Morvariz', '#CaseRoom', '#LabManagement'],
      ar: ['#Morvariz', '#DentalLab', '#إدارة_المختبر'],
      de: ['#Morvariz', '#DentalLab', '#Laborleitung'],
    },
  },

  {
    id: '2026-12-28-case-room-004-shade',
    slug: 'cr-004-shade',
    caseNo: '۰۰۴',
    caseEn: 'CR-004',
    scheduledAt: '2026-12-28T03:00:00+03:30',
    motif: 'shades',
    accent: '#FF5B2E',
    genre: { fa: 'رنگ و مرجع تصویری', en: 'shade and visual reference', ar: 'اللون والمرجع البصري', de: 'Farbe und Bildreferenz' },
    coverTitle: 'رنگ A2 که A1 شد',
    coverHook: 'کد رنگ در یک پیام بود؛ عکس مرجع در گوشی دکتر ماند. هیچ‌کدام روی پرونده نبود.',
    coverStamp: 'پروندهٔ ۰۰۴ · اتاق پرونده',
    scene: {
      kicker: 'شروع پرونده · ظهر',
      time: '۱۱:۲۰',
      place: 'میز ساخت',
      lead: 'کار ساخته شده و رنگش با آنچه دکتر در ذهن داشته یکی نیست. کد A2 روی برگه هست، اما کدام عکس مرجع؟ «همان عکس دیروز» در گوشی دکتر است و کسی که لبهٔ کار را ساخته، آن عکس را ندیده.',
      lines: [
        { who: 'دکتر', text: 'رنگ همان A2 با عکس دیروز است.' },
        { who: 'تکنسین', text: 'من A2 روی برگه را دیدم.' },
        { text: 'عکس مرجع در پرونده نبود.' },
      ],
    },
    evidence: {
      tag: 'سند ۱ / کارت رنگ',
      stamp: 'بدون مرجع',
      title: 'A2 ثبت شده؛ عکس مرجع گم است',
      subtitle: 'کارت نمایشی — بدون اطلاعات بیمار',
      visual: 'shades',
      rows: [
        { k: 'کد ثبت‌شده', v: 'A2' },
        { k: 'عکس مرجع', v: 'فقط در گالری گوشی' },
        { k: 'نور عکس', v: 'زیر لامپ گرم' },
        { k: 'تأیید نهایی', v: 'شفاهی' },
      ],
      notes: [
        { text: 'کد بدون تصویر مرجع، دو معنی دارد', cls: 'n1' },
        { text: '«همان عکس قبلی» روی پرونده نیست', cls: 'n2' },
      ],
    },
    compare: {
      tag: 'سند ۲ / دو نوع ثبت رنگ',
      leftTitle: 'کد تنها',
      leftTag: 'A2',
      rightTitle: 'کد + تصویر مرجع',
      rightTag: 'A2 + عکس',
      rows: [
        { label: 'کد رنگ', a: 'A2 روی برگه', b: 'A2 روی پرونده', bad: false },
        { label: 'تصویر مرجع', a: 'در گوشی شخصی', b: 'پیوست همان پرونده', bad: true },
        { label: 'نور و شرایط', a: 'نامعلوم', b: 'توضیح داده شده', bad: true },
        { label: 'تأیید نهایی', a: 'شفاهی', b: 'ثبت‌شده روی نسخه', bad: true },
      ],
      verdict: 'وقتی مرجع نباشد، رنگ سلیقه‌ای می‌شود',
      note: 'دو نفر که یک کد را دیده‌اند، لزوماً یک تصویر در ذهن ندارند.',
    },
    root: {
      kicker: 'زنجیرهٔ اتفاق',
      statement: 'مرجع رنگ از پرونده جدا بود و در گالری شخصی یک نفر ماند.',
      nodes: [
        { n: '۰۱', label: 'انتخاب رنگ', sub: 'کد A2' },
        { n: '۰۲', label: 'گفت‌وگوی شفاهی', sub: 'ارجاع به عکس دیروز' },
        { n: '۰۳', label: 'ساخت روی برگه', sub: 'بدون دیدن عکس', broken: true },
        { n: '۰۴', label: 'اختلاف در تحویل', sub: 'رنگ A1 دیده شد' },
      ],
      breakNote: 'بین انتخاب رنگ و میز ساخت، تصویر مرجع پیوست نشد.',
      verdict: 'عکس مرجع نرسید؛ کار بی‌مرجع ساخته شد.',
    },
    cost: {
      kicker: 'هزینهٔ واقعی',
      word: 'اختلاف رنگ',
      lead: 'وقتی مرجع تصویری روی پرونده نباشد، هر دو طرف حق دارند و کار دوباره ساخته می‌شود.',
      impacts: ['پروتز دوباره ساخته شد', 'نوبت بیمار جابه‌جا شد', 'بحث «من گفتم، تو گفتی» شروع شد'],
      note: 'کد تنها کافی نیست',
    },
    rule: {
      label: 'قاعدهٔ اتاق پرونده · ۰۰۴',
      statement: 'رنگ را با کد و تصویر مرجع ببند.',
      points: [
        { title: 'کد', text: 'کد رنگ روی همان نسخهٔ معتبر پرونده ثبت شود.' },
        { title: 'تصویر', text: 'عکس مرجع به خود پرونده پیوست شود، نه به گالری گوشی.' },
        { title: 'شرایط', text: 'اگر نور یا شرایط عکس مهم است، همان‌جا توضیح داده شود.' },
        { title: 'تأیید', text: 'تأیید نهایی رنگ روی پرونده ثبت شود، نه فقط در تماس.' },
      ],
    },
    morvariz: {
      label: 'در Morvariz',
      statement: 'اگر روی پرونده بود، کد رنگ، عکس مرجع و تأیید نهایی کنار هم می‌ماندند.',
      rows: [
        { time: '۱۰:۴۰', who: 'کلینیک', text: 'کد A2 ثبت شد', tag: 'رنگ' },
        { time: '۱۰:۴۱', who: 'کلینیک', text: 'عکس مرجع پیوست شد', tag: 'فایل' },
        { time: '۱۰:۴۵', who: 'تکنسین', text: 'عکس را دید و سؤال پرسید', tag: 'بررسی' },
        { time: '۱۱:۰۰', who: 'کلینیک', text: 'تأیید رنگ روی همان پرونده ثبت شد', tag: 'تأیید' },
      ],
      footer: 'مرجع رنگ جای گالری شخصی، روی خود پرونده است.',
    },
    bench: {
      label: 'کارت میز · ببر و بچسبان',
      title: 'قبل از ساخت، مرجع رنگ را این‌طور ببند.',
      items: [
        'کد رنگ روی نسخهٔ فعال ثبت است',
        'عکس مرجع به همان پرونده پیوست شده',
        'نور و شرایط عکس توضیح داده شده',
        'تأیید نهایی رنگ روی پرونده ثبت است',
      ],
      footer: 'اتاق پرونده · پروندهٔ ۰۰۴',
    },
    closing: {
      quote: '«همان قبلی» مرجع نیست؛ کد و تصویر مرجع‌اند.',
      cta: 'این را برای تیمی بفرست که رنگ را فقط تلفنی تأیید می‌کند.',
      next: 'پروندهٔ بعدی: ترخیص با یک هشدار',
      foot: 'CASE ROOM / اتاق پرونده · ۰۰۴',
    },
    caption: {
      fa: "— 2026-12-28-case-room-004-shade\n\nظاهر کار تمام شده و رنگش با چیزی که دکتر در ذهن داشته نمی‌خواند. روی برگه کد A2 هست؛ عکس مرجعی هم که دکتر به آن اشاره می‌کند در گالری شخصی خودش مانده و تکنسین آن را ندیده است.\n\nکد به‌تنهایی مرجع کاملی نیست. نور اتاق، شرایط عکس و تصویری که دکتر موقع انتخاب دیده، می‌تواند برداشت دو نفر را از یک کد جدا کند.\n\nاگر کد رنگ، عکس مرجع و تأیید نهایی روی یک پرونده کنار هم بمانند، Morvariz کار را از حافظهٔ گالری گوشی جدا نگه می‌دارد.\n\nاین پرونده نمایشی است و داده‌هایش ساختگی‌اند.\n\nپیش از رنگ‌گذاری، عکس مرجع را روی پرونده ببین و اگر نور عکس برای دکتر مهم بوده، توضیحش را زیر همان عکس بنویس. ادامه‌دادن کار با عبارت «همان عکس قبلی» یعنی اختلاف را از همین حالا برای تحویل کنار گذاشته‌ای.",
      en: "— 2026-12-28-case-room-004-shade\n\nThe finished restoration does not match the shade the dentist expected. A2 is written on the work slip, which shows where part of the decision was recorded. The reference photo the clinic mentions is still in a personal phone gallery, and the technician who finished the edge had not seen it. Lighting in that photo is unclear, and final approval was verbal.\n\nWith a code but no image, two people may picture different results while agreeing on A2. That difference can lead to a second finishing session, a moved appointment, and an argument over what was agreed. The reference should be closed at the start: shade code on the valid version, reference photo attached to that version, lighting noted where it matters, and final approval recorded on the case record. Morvariz keeps those items together on the case record for the finishing bench. Slide 9 has a bench card for shade references. Share this with a finishing team that confirms shade by phone alone. This is a demonstration case, and the details shown are fictional.",
      ar: "— 2026-12-28-case-room-004-shade\n\nانتهى العمل، لكن اللون لا يطابق ما توقّعه الطبيب. رمز A2 مدوّن على الورقة، أما الصورة المرجعية التي يتحدث عنها الطبيب فموجودة في معرض هاتفه الشخصي ولم يرها الفني.\n\nحين يُسجَّل رمز اللون وحده، بلا صورة مرجعية وبلا وصف لظروف الإضاءة، يحمل كل شخص صورة مختلفة في ذهنه. من هنا يبدأ خلاف اللون، ثم إعادة الضبط والتشطيب، ثم جدال «أنت قلت وأنا قلت».\n\nأغلق مرجع اللون كاملًا: دوّن الرمز على النسخة الفعّالة من ملف الحالة، وأرفق الصورة المرجعية بملف الحالة نفسه، واشرح ظروف الإضاءة إن أثّرت في الصورة، وسجّل الاعتماد النهائي على الملف. في Morvariz تبقى هذه العناصر الثلاثة معًا، ليراها منفذ العمل قبل أن يبدأ.\n\nصوّر بطاقة الطاولة في الشريحة ٩ واحفظها في هاتفك قبل الطلب القادم، وشارك المنشور مع فريق يعتمد اللون هاتفيًا. هذا ملف حالة تجريبي، وبياناته افتراضية ولا تتضمن أي بيانات حقيقية لمريض أو عيادة.",
      de: "(`2026-12-28-case-room-004-shade`)\n\nDie Arbeit ist fertig, aber der Farbton trifft nicht das, was die Praxis im Kopf hatte. Der Code A2 steht auf dem Zettel; das Referenzfoto aus dem Gespräch liegt in der privaten Handygalerie der Praxis, ohne dass es im Labor gesehen wurde.\n\nWird ein Farbcode ohne Referenzbild und ohne Hinweis zum Licht erfasst, können zwei Personen unterschiedliche Bilder im Kopf haben. Das Ergebnis: Farbdisput, eine zweite Nachbearbeitung und ein Gespräch darüber, wer was gesagt hat.\n\nSchließen Sie die Referenz sauber ab: Code an die gültige Version der Fallakte, Referenzfoto als Anhang an dieselbe Fallakte, Lichtverhältnisse beschreiben, wenn sie für die Farbwirkung zählen, und die Endfreigabe erfassen. In Morvariz bleiben Code, Foto und Freigabe an einer Fallakte beisammen.\n\nMerken Sie sich die Werkbankkarte auf Folie 9 für den nächsten Auftrag, bei dem der Farbton telefonisch bestätigt wird.\n\n*Demo-Fall: Personen und Angaben sind frei erfunden. Gezeigt werden keine echten Patienten- oder Klinikdaten.*",
    },
    hashtags: {
      fa: ['#Morvariz', '#اتاق_پرونده', '#کیفیت_ساخت'],
      en: ['#Morvariz', '#CaseRoom', '#DentalLab'],
      ar: ['#Morvariz', '#DentalLab', '#جودة_التصنيع'],
      de: ['#Morvariz', '#DentalLab', '#Qualität'],
    },
  },

  {
    id: '2026-12-28-case-room-005-release',
    slug: 'cr-005-release',
    caseNo: '۰۰۵',
    caseEn: 'CR-005',
    scheduledAt: '2026-12-28T06:00:00+03:30',
    motif: 'release',
    accent: '#7FE0D4',
    genre: { fa: 'کنترل کیفیت و ترخیص', en: 'quality control and release', ar: 'مراقبة الجودة والإفراج', de: 'Qualitätskontrolle und Freigabe' },
    coverTitle: 'ترخیص با یک هشدار',
    coverHook: 'هفت بررسی از هشت آماده بود؛ یک مورد بازِ بازبینی هنوز باز بود. کسی نمی‌خواست دیده شود.',
    coverStamp: 'پروندهٔ ۰۰۵ · اتاق پرونده',
    scene: {
      kicker: 'شروع پرونده · شب',
      time: '۲۰:۰۵',
      place: 'اتاق کنترل کیفیت',
      lead: 'کار به مرحلهٔ ترخیص رسیده. مغایرت بزرگی نیست، اما یک مورد بازِ بازبینی باز است. تصمیم درست پاک‌کردن هشدار نیست؛ هشدار باید روی خود تصمیم بماند و بعد تصمیم با نام تصمیم‌گیرنده ثبت شود.',
      lines: [
        { who: 'مسئول کیفیت', text: 'بقیه‌اش آماده است؛ هشدار را برداریم؟' },
        { who: 'مدیر فنی', text: 'نه. بنویس چرا باقی است و چه کسی تصمیم می‌گیرد.' },
        { who: 'مسئول کیفیت', text: 'پس ترخیص با هشدار ثبت می‌شود.' },
      ],
    },
    evidence: {
      tag: 'سند ۱ / کارت آمادگی ترخیص',
      stamp: 'آماده با هشدار',
      title: 'هفت بررسی تأیید شده، یک هشدار باز',
      subtitle: 'کارت نمایشی — بدون اطلاعات بیمار',
      visual: 'gauge',
      rows: [
        { k: 'بررسی‌شده', v: 'هفت از هشت' },
        { k: 'هشدار باز', v: 'یک مورد تولید' },
        { k: 'تأیید نهایی', v: 'در انتظار تصمیم' },
        { k: 'تصمیم ثبت‌شده', v: 'ثبت نشده — در انتظار تصمیم' },
      ],
      notes: [
        { text: 'هشدار باقی‌مانده روی تصمیم می‌ماند', cls: 'n1' },
        { text: 'هشدار را برای تمیزیِ صفحه پنهان نکن', cls: 'n2' },
      ],
    },
    compare: {
      tag: 'سند ۲ / دو نوع ترخیص',
      leftTitle: 'ترخیص با هشدار پنهان',
      leftTag: 'تیک خاموش',
      rightTitle: 'ترخیص با هشدار ثبت‌شده',
      rightTag: 'تصمیم روشن',
      rows: [
        { label: 'وضعیت هشدار', a: 'حذف‌شده از دید', b: 'باز و قابل مشاهده', bad: true },
        { label: 'دلیل تصمیم', a: 'ثبت نشده', b: 'روی پرونده نوشته شده', bad: true },
        { label: 'تصمیم‌گیرنده', a: 'نامعلوم', b: 'مشخص و ثبت‌شده', bad: true },
      ],
      verdict: 'هشدار پنهان، ریسک را به مرحلهٔ بعد منتقل می‌کند',
      note: 'همه‌چیز را تیک بزنی ترخیص نشده‌ای؛ وضعیت را معلوم کن، بعد تصمیم بگیر.',
    },
    root: {
      kicker: 'زنجیرهٔ اتفاق',
      statement: 'فشار تحویل باعث شد هشدار به‌جای ثبت‌شدن، از صفحه حذف شود.',
      nodes: [
        { n: '۰۱', label: 'بازرسی', sub: 'هفت مورد تأیید' },
        { n: '۰۲', label: 'مورد بازِ بازبینی', sub: 'باز و بی‌تصمیم' },
        { n: '۰۳', label: 'ترخیص شتاب‌زده', sub: 'هشدار پنهان شد', broken: true },
        { n: '۰۴', label: 'تحویل', sub: 'ریسک منتقل شد' },
      ],
      breakNote: 'بین هشدار و تصمیم، ثبت دلیل و مسئولیت جا افتاد.',
      verdict: 'هشدارِ باز را با دلیل ثبت کن، بعد ترخیص کن.',
    },
    cost: {
      kicker: 'هزینهٔ واقعی',
      word: 'ریسک پنهان',
      lead: 'هشداری که از صفحه پاک شود، از واقعیت پاک نمی‌شود؛ فقط دیرتر پیدا می‌شود.',
      impacts: ['دلیلِ ترخیص روشن نیست که چه کسی تصمیم گرفت', 'مسئولیت بین تیم‌ها گم شد', 'بازگشت کار بعد از تحویل گران‌تر شد'],
      note: 'شفافیت = تصمیم قابل دفاع',
    },
    rule: {
      label: 'قاعدهٔ اتاق پرونده · ۰۰۵',
      statement: 'هشدار را پاک نکن؛ تصمیم را ثبت کن.',
      points: [
        { title: 'ببین', text: 'همهٔ بررسی‌ها را از روی واقعیت‌های همان پرونده ارزیابی کن.' },
        { title: 'نگه دار', text: 'هشدار باقی‌مانده روی تصمیم بماند، حتی اگر تحویل فوری باشد؛ ترخیص مشروط باید دلیل، تصمیم‌گیرندهٔ مجاز و تاریخ انقضا داشته باشد.' },
        { title: 'بنویس', text: 'دلیل تصمیم و نام تصمیم‌گیرنده روی پرونده ثبت شود.' },
      ],
    },
    morvariz: {
      label: 'در Morvariz',
      statement: 'در Morvariz ترخیص مشروط فقط با تصمیم ثبت‌شدهٔ مسئول مجاز، دلیل روشن و تاریخ انقضای مشخص انجام می‌شود؛ هشدار باز روی تصمیم می‌ماند.',
      rows: [
        { time: '۱۹:۴۰', who: 'بازرسی', text: 'بررسی‌ها ثبت شد؛ هفت مورد تأیید', tag: 'بازرسی' },
        { time: '۱۹:۵۲', who: 'مدیر فنی', text: 'هشدار باز علامت خورد؛ علت و شدت مشخص شد', tag: 'هشدار' },
        { time: '۲۰:۰۵', who: 'مسئول کیفیت', text: 'پذیرش مشروط ثبت شد: دلیل، تصمیم‌گیرنده و انقضا روی پرونده ماند', tag: 'تصمیم' },
        { time: '۲۰:۰۶', who: 'پرونده', text: 'تصمیم و هشدار قابل ردیابی ماند', tag: 'ثبت' },
      ],
      footer: 'هشدار روی تصمیم می‌ماند تا بعداً معلوم باشد چه چیزی دیده شد.',
    },
    bench: {
      label: 'کارت میز · ببر و بچسبان',
      title: 'قبل از زدن مهر ترخیص، این چهار خط را چک کن.',
      items: [
        'همهٔ بررسی‌های لازم ثبت شده‌اند',
        'هشدارهای باز پنهان نشده‌اند',
        'دلیل ترخیص روی پرونده نوشته شده',
        'نام تصمیم‌گیرنده مشخص است',
      ],
      footer: 'اتاق پرونده · پروندهٔ ۰۰۵',
    },
    closing: {
      quote: 'ترخیص یک تصمیم است، نه یک تیک.',
      cta: 'این را برای مسئول کیفیت یا مدیر فنی لابراتوار بفرست.',
      next: 'پروندهٔ بعدی: تحویل بی‌امضا',
      foot: 'CASE ROOM / اتاق پرونده · ۰۰۵',
    },
    caption: {
      fa: "— 2026-12-28-case-room-005-release\n\nبیشتر بررسی‌های ترخیص تمام شده بود، اما یک هشدار تولید هنوز باز مانده بود. پیشنهاد ساده این بود که هشدار را از صفحه برداریم تا صفحه تمیز دیده شود.\n\nمدیر فنی زیر بار نرفت و حق هم داشت. پنهان‌کردنش پیداشدن دیرترش را محتمل‌تر می‌کند، آن هم وقتی برگرداندنش سخت‌تر شده است. ترخیص می‌تواند با هشدار انجام شود، به شرطی که دلیلش نوشته شود و نام تصمیم‌گیرنده هم معلوم باشد.\n\nآمادگی ترخیص از بررسی‌های همان پرونده خوانده می‌شود و هشدار باز روی تصمیم می‌ماند؛ Morvariz همین ردپا را نگه می‌دارد. بعداً معلوم است چه چیزی دیده شده و چه کسی تصمیم گرفته است.\n\nاین پرونده نمایشی است و داده‌هایش ساختگی‌اند.\n\nمهر ترخیص را که می‌زنی، یک خط از دلیل تصمیم و نام خودت را همان‌جا بگذار. اگر دلیل هشدار باز را نمی‌توانی کوتاه بنویسی، هنوز وقت امضا نیست.",
      en: "— 2026-12-28-case-room-005-release\n\nThe case reaches release with seven of eight checks recorded. One production nonconformance is still open, and someone suggests clearing the warning so the screen looks complete. The technical lead asks for the reason to be written down, plus the name of the person making the decision. Hiding the warning would tidy the display, while the underlying issue would move into the next stage with less traceability.\n\nRelease with a warning can be recorded openly. The warning stays attached to the decision, the reason is entered on the case record, and the decision maker is named. If a corrective action is required, its owner should be recorded, so the open point remains visible after dispatch. Morvariz bases release readiness on the facts held on the case record and keeps the warning beside the decision for later review. The slide 9 bench card suits evenings when delivery pressure is high. Pass this to a quality lead or technical manager releasing work under time pressure. This is a demonstration case, and the details shown are fictional.",
      ar: "— 2026-12-28-case-room-005-release\n\nوصل العمل إلى **الإفراج**. الفحوص شبه مكتملة، لكن تنبيه إنتاج واحد ما زال مفتوحًا. اقترح أحدهم إخفاء التنبيه لتبدو الشاشة نظيفة. رفض المدير الفني وقال: اكتب أولًا سبب بقاء التنبيه مفتوحًا، ومن سيتخذ قرار الإفراج.\n\nإخفاء التنبيه لا يزيله من الواقع؛ إنه ينقله فقط إلى المرحلة التالية، حيث تكون المعالجة أغلى. القرار السليم أن يُسجَّل الإفراج مع التنبيه المفتوح، وأن يبقى سبب القرار واسم صاحبه على ملف الحالة، وأن يُفتح **إجراء تصحيحي** عند الحاجة ويرتبط بالقرار نفسه.\n\nفي Morvariz تُقرأ جاهزية الإفراج من وقائع ملف الحالة نفسه، ويبقى التنبيه المفتوح ظاهرًا على القرار، فيعرف من يراجع لاحقًا ما كان معلومًا وقت الإفراج ومن قرّره.\n\nاحفظ بطاقة الطاولة في الشريحة ٩ لأمسيات التسليم المستعجل، وشارك المنشور مع مسؤول الجودة أو المدير الفني في مختبرك. هذا ملف حالة تجريبي، وبياناته افتراضية ولا تتضمن أي بيانات حقيقية لمريض أو عيادة.",
      de: "(`2026-12-28-case-room-005-release`)\n\nDer Fall ist bei der Freigabe angekommen. Die meisten Prüfungen sind abgeschlossen, eine Produktionswarnung ist noch offen. Aus dem Team kommt der Vorschlag, die Warnung auszublenden, damit der Bildschirm sauber aussieht. Die technische Leitung lehnt ab: Erst wird notiert, warum die Warnung offen ist, wer entscheidet und ob eine Korrekturmaßnahme folgt.\n\nEine ausgeblendete Warnung verschwindet nicht aus der Realität; sie taucht nur in der nächsten Stufe wieder auf. Als Freigabe mit Warnung bleibt sie an der Fallakte nachvollziehbar – mit Begründung und mit der entscheidenden Person.\n\nIn Morvariz wird die Freigabebereitschaft aus den Fakten desselben Falls gelesen, und eine offene Warnung bleibt an der Entscheidung sichtbar. Später ist nachvollziehbar, was bekannt war und wer entschieden hat.\n\nSpeichern Sie die Werkbankkarte von Folie 9 für die nächste Freigabe, bei der es mit der Übergabe eilig wird.\n\n*Demo-Fall: Personen und Angaben sind frei erfunden. Gezeigt werden keine echten Patienten- oder Klinikdaten.*",
    },
    hashtags: {
      fa: ['#Morvariz', '#اتاق_پرونده', '#کنترل_کیفیت'],
      en: ['#Morvariz', '#CaseRoom', '#QualityControl'],
      ar: ['#Morvariz', '#DentalLab', '#مراقبة_الجودة'],
      de: ['#Morvariz', '#DentalLab', '#Qualitätskontrolle'],
    },
  },

  {
    id: '2026-12-28-case-room-006-delivery',
    slug: 'cr-006-delivery',
    caseNo: '۰۰۶',
    caseEn: 'CR-006',
    scheduledAt: '2026-12-28T09:00:00+03:30',
    motif: 'parcel',
    accent: '#F2B35C',
    genre: { fa: 'ارسال و تحویل', en: 'dispatch and delivery', ar: 'الشحن والتسليم', de: 'Versand und Lieferung' },
    coverTitle: 'تحویل بی‌امضا',
    coverHook: 'تنها چیزی که در پرونده نوشته شده بود: «فرستادیم». نه شمارهٔ ارسال، نه روش، نه نامی.',
    coverStamp: 'پروندهٔ ۰۰۶ · اتاق پرونده',
    scene: {
      kicker: 'شروع پرونده · ظهر',
      time: '۱۳:۳۰',
      place: 'پذیرش ← کلینیک',
      lead: 'کلینیک می‌گوید بسته نرسیده. لابراتوار می‌گوید تحویل داده. هیچ‌کدام دروغ نمی‌گویند؛ فقط هیچ‌جا نوشته نشده کدام سفارش، با کدام روش، به دست چه کسی رسید و چه زمانی.',
      lines: [
        { who: 'کلینیک', text: 'بسته‌ای به ما نرسیده.' },
        { who: 'پذیرش', text: 'ما فرستادیم؛ پیک برد.' },
        { who: 'کلینیک', text: 'کدام پیک؟ کد رهگیری کجاست؟' },
      ],
    },
    evidence: {
      tag: 'سند ۱ / برچسب ارسال',
      stamp: 'ناقص',
      title: 'محموله رفته، ولی نشانش نمانده',
      subtitle: 'برچسب نمایشی — بدون اطلاعات بیمار',
      visual: 'shipping',
      rows: [
        { k: 'روش ارسال', v: 'پیک — ثبت نشده' },
        { k: 'کد رهگیری', v: 'خالی' },
        { k: 'تحویل‌گیرنده', v: '«یک نفر»' },
        { k: 'زمان تحویل', v: 'تقریبی، تلفنی' },
      ],
      notes: [
        { text: '«فرستادیم» یک شاهد قابل پیگیری نیست', cls: 'n1' },
        { text: 'کد رهگیری روی همان پرونده می‌ماند', cls: 'n2' },
      ],
    },
    compare: {
      tag: 'سند ۲ / دو نوع تحویل',
      leftTitle: '«فرستادیم»',
      leftTag: 'شفاهی',
      rightTitle: 'چرخهٔ ثبت‌شدهٔ ارسال',
      rightTag: 'روی پرونده',
      rows: [
        { label: 'روش ارسال', a: 'معلوم نیست', b: 'ثبت‌شده', bad: true },
        { label: 'کد رهگیری', a: 'ندارد', b: 'پیوست همان ارسال', bad: true },
        { label: 'تحویل‌گیرنده', a: '«یک نفر»', b: 'نام و نقش مشخص', bad: true },
        { label: 'وضعیت', a: 'در حافظهٔ پذیرش', b: 'روی چرخهٔ ارسال', bad: true },
      ],
      verdict: 'تحویل ثبت‌نشده، پرونده را باز نگه می‌دارد',
      note: 'پیش‌نویس، آماده، تحویل به حامل، تحویل‌شده؛ به‌اضافهٔ برگشت یا ناموفق.',
    },
    root: {
      kicker: 'زنجیرهٔ اتفاق',
      statement: 'خروج بسته از لابراتوار بدون ثبت روی پرونده، آن را از تاریخچه حذف کرد.',
      nodes: [
        { n: '۰۱', label: 'آماده‌سازی', sub: 'بسته بسته‌بندی شد' },
        { n: '۰۲', label: 'تحویل به پیک', sub: 'بدون ثبت روش و کد', broken: true },
        { n: '۰۳', label: 'تحویل به حامل', sub: 'خارج از پرونده' },
        { n: '۰۴', label: 'اختلاف دریافت', sub: 'کلینیک و لابراتوار' },
      ],
      breakNote: 'بین خروج از لابراتوار و تحویل، هیچ ردی روی پرونده ثبت نشد.',
      verdict: 'ثبت‌نشده یعنی تمام‌نشده.',
    },
    cost: {
      kicker: 'هزینهٔ واقعی',
      word: 'بی‌نشان',
      lead: 'وقتی بسته‌ای نشان ندارد، هر دو تیم در تاریکی دنبال مسئول می‌گردند.',
      impacts: ['پیگیری به تماس‌های تلفنی افتاد', 'کار دوباره ساخته یا دیر تحویل شد', 'اعتماد به فرایند ارسال تضعیف شد'],
      note: 'رد پای بسته = آرامش دو تیم',
    },
    rule: {
      label: 'قاعدهٔ اتاق پرونده · ۰۰۶',
      statement: 'تحویل تا ثبت نشود، تمام نشده است.',
      points: [
        { title: 'چرخه', text: 'وضعیت ارسال حرکت کند: پیش‌نویس، آماده، تحویل به حامل، تحویل‌شده.' },
        { title: 'نشان', text: 'روش ارسال و کد رهگیری روی همان پرونده ثبت شود.' },
        { title: 'آدم', text: 'مسئول تحویل و دریافت‌کنندهٔ بسته معلوم باشد.' },
        { title: 'استثنا', text: 'برگشت یا تحویل ناموفق هم روی همان چرخه ثبت شود.' },
      ],
    },
    morvariz: {
      label: 'در Morvariz',
      statement: 'ارسال یک چرخهٔ صریح دارد و هر مرحله‌اش با مسئول و زمان روی همان پرونده می‌ماند.',
      rows: [
        { time: '۱۲:۱۰', who: 'تولید', text: 'محموله پیش‌نویس شد', tag: 'پیش‌نویس' },
        { time: '۱۲:۲۵', who: 'انبار', text: 'آمادهٔ ارسال شد', tag: 'آماده' },
        { time: '۱۲:۴۰', who: 'پیک', text: 'روش ارسال و کد رهگیری ثبت شد', tag: 'تحویل به حامل' },
        { time: '۱۳:۱۵', who: 'کلینیک', text: 'دریافت تأیید شد', tag: 'تحویل' },
      ],
      footer: 'تا دریافت با نام گیرنده ثبت نشود، ارسال تحویل‌شده حساب نمی‌شود.',
    },
    bench: {
      label: 'کارت میز · ببر و بچسبان',
      title: 'قبل از تحویل بسته به پیک، این چهار خط را کامل کن.',
      items: [
        'روش ارسال روی پرونده ثبت است',
        'کد رهگیری به همان محموله وصل است',
        'نام و نقش تحویل‌گیرنده نوشته شده',
        'وضعیت «تحویل‌شده» فقط با تأیید دریافت ثبت می‌شود',
      ],
      footer: 'اتاق پرونده · پروندهٔ ۰۰۶',
    },
    closing: {
      quote: 'پرونده تا تحویل ثبت‌شده باز است.',
      cta: 'این را برای پذیرش و انبار لابراتوار بفرست.',
      next: 'پروندهٔ بعدی: فاکتور بی‌شاهد',
      foot: 'CASE ROOM / اتاق پرونده · ۰۰۶',
    },
    caption: {
      fa: "— 2026-12-28-case-room-006-delivery\n\nکلینیک می‌گوید بسته نرسیده و پذیرش هم می‌گوید آن را با پیک فرستاده است. هر دو طرف از زاویهٔ خودشان حرف می‌زنند.\n\nمشکل اینجاست که روی پرونده فقط یک جمله مانده: فرستادیم.\n\nروش ارسال، کد رهگیری و نام تحویل‌گیرنده هیچ‌کدام جایی ثبت نشده بود. در چنین وضعیتی پیگیری به تماس و حدس می‌رسد و معلوم نیست بسته دقیقاً کجای مسیر مانده است.\n\nچرخهٔ ارسال از پیش‌نویس تا تحویل روی همان پرونده حرکت می‌کند و Morvariz برگشت یا تحویل ناموفق را هم روی همان ردیف‌ها می‌نشاند. اختلاف، اگر پیش بیاید، از روی همین ردیف‌ها پیدا می‌شود.\n\nپیش از آنکه پیک از لابراتوار بیرون برود، روش، کد و نام تحویل‌گیرنده را کامل کن. بعد از خروج بسته، ساختن این اطلاعات از روی حافظه خیلی دیر است.\n\nکد رهگیری در Morvariz مرجع دستیِ ثبت‌شده توسط اپراتور است، نه رهگیری زندهٔ شرکت پیک. این پرونده نمایشی است و داده‌هایش ساختگی‌اند.",
      en: "— 2026-12-28-case-room-006-delivery\n\nThe clinic says a parcel has not arrived. The laboratory says the parcel was sent out. Both accounts may be accurate, because the case record holds only the short note that the work was dispatched. Shipping method, tracking reference, recipient name, and arrival time were left unrecorded, so reception has little evidence to offer when the clinic queries the delivery.\n\nDispatch works better as a visible sequence. A shipment progresses from draft to ready, then to in transit and delivered, with returned or failed attempts entered on the same cycle. Each stage carries an owner and a time, making it easier to locate where a route broke down. Morvariz keeps dispatch and delivery on the same case record as the production work, so follow-up can start from recorded stages. Before a parcel is handed to a courier, the entries on the slide 9 bench card can be completed. Send this to reception or stores staff who answer clinic questions about missing parcels. This is a demonstration case, and the details shown are fictional.",
      ar: "— 2026-12-28-case-room-006-delivery\n\nتقول العيادة إن الطرد لم يصل، ويقول المختبر إنه سُلّم. لا أحد يكذب. كل ما بقي على ملف الحالة جملة واحدة: «أرسلناه». غابت طريقة الشحن، ورقم التتبع، واسم المستلم، ووقت الوصول.\n\nالتسليم دورة كاملة: مسودة، جاهز للإرسال، في الطريق، تم التسليم، مع تسجيل الإرجاع أو تعذّر التسليم عند حدوثهما. كل مرحلة تحتاج مسؤولًا ووقتًا، حتى إذا وقع خلاف أمكن معرفة النقطة التي تعطلت فيها الشحنة من ملف الحالة نفسه.\n\nفي Morvariz تبقى متابعة الشحن والتسليم على ملف الحالة ذاته الذي أُنتج فيه العمل، فلا تعتمد المتابعة على ذاكرة الاستقبال. قبل إرسال الطرد التالي، احفظ بطاقة الطاولة في الشريحة ٩ وشارك المنشور مع الاستقبال والمخزن. هذا ملف حالة تجريبي، وبياناته افتراضية ولا تتضمن أي بيانات حقيقية لمريض أو عيادة.",
      de: "(`2026-12-28-case-room-006-delivery`)\n\nDie Praxis sagt, eine Ankunft sei nicht bestätigt. Das Labor sagt, die Lieferung sei erfolgt. Auf der Fallakte steht dazu nur ein Satz: „Wir haben es geschickt.\" Versandart, Sendungsnummer, Empfängername und Ankunftszeit fehlen.\n\nEine Lieferung ist ein Ablauf mit Stufen: Entwurf, bereit, unterwegs, geliefert – dazu Rücksendung oder Fehlschlag. Stufe für Stufe braucht es eine verantwortliche Person und einen Zeitpunkt, damit sich ein Streit bis zum genauen Punkt der Strecke zurückverfolgen lässt.\n\nIn Morvariz bleiben Versand und Lieferung an derselben Fallakte, in der die Arbeit entstanden ist. Die Nachverfolgung hängt dann nicht am Gedächtnis der Annahme.\n\nGehen Sie zu Folie 9 und legen Sie sich die Werkbankkarte für die nächste strittige Lieferung bereit.\n\n*Demo-Fall: Personen und Angaben sind frei erfunden. Gezeigt werden keine echten Patienten- oder Klinikdaten.*",
    },
    hashtags: {
      fa: ['#Morvariz', '#اتاق_پرونده', '#ارسال_و_تحویل'],
      en: ['#Morvariz', '#CaseRoom', '#DeliveryTracking'],
      ar: ['#Morvariz', '#DentalLab', '#تتبع_الشحن'],
      de: ['#Morvariz', '#DentalLab', '#Versandverfolgung'],
    },
  },

  {
    id: '2026-12-28-case-room-007-invoice',
    slug: 'cr-007-invoice',
    caseNo: '۰۰۷',
    caseEn: 'CR-007',
    scheduledAt: '2026-12-28T12:00:00+03:30',
    motif: 'ledger',
    accent: '#FF5B2E',
    genre: { fa: 'مالی و صورت‌حساب', en: 'finance and invoices', ar: 'المالية والفواتير', de: 'Finanzen und Rechnungen' },
    coverTitle: 'فاکتور بی‌شاهد',
    coverHook: 'مانده روی یک جدول دستی بود؛ صورت‌حساب در سامانه تاریخ دیگری داشت.',
    coverStamp: 'پروندهٔ ۰۰۷ · اتاق پرونده',
    scene: {
      kicker: 'شروع پرونده · صبح',
      time: '۱۰:۰۵',
      place: 'اتاق مالی',
      lead: 'در نگاه اول همه‌چیز درست است. اما مبلغی که به‌عنوان مانده در جدول شخصی نوشته شده، با صورت‌حساب‌های صادرشده نمی‌خواند. پیش‌بینی دریافت هم برآورد است؛ وقتی این مرز پنهان بماند، تصمیم روی عدد لرزان گرفته می‌شود.',
      lines: [
        { who: 'مالی', text: 'در جدول من مانده بیشتر است.' },
        { who: 'مدیر', text: 'صورت‌حساب صادرشده چه می‌گوید؟' },
        { who: 'مالی', text: 'صورت‌حساب یک پرداخت نیمه را نشان می‌دهد.' },
      ],
    },
    evidence: {
      tag: 'سند ۱ / صورت‌حساب',
      stamp: 'نیازمند تطبیق',
      title: 'جدول دستی با صورت‌حساب نمی‌خواند',
      subtitle: 'صورت‌حساب نمایشی — مبالغ ساختگی',
      visual: 'invoice',
      rows: [
        { k: 'صورت‌حساب', v: 'صادرشده — نمونه' },
        { k: 'پرداخت', v: 'نیمه‌پرداخت' },
        { k: 'مانده در جدول دستی', v: 'با سامانه اختلاف دارد' },
        { k: 'پیش‌بینی دریافت', v: 'برآورد است، نه ماندهٔ قطعی' },
      ],
      notes: [
        { text: 'مرز برآورد و ماندهٔ قطعی باید معلوم باشد', cls: 'n1' },
        { text: 'هر عدد باید به یک صورت‌حساب وصل باشد', cls: 'n2' },
      ],
    },
    compare: {
      tag: 'سند ۲ / دو منبع برای یک عدد',
      leftTitle: 'جدول دستی',
      leftTag: 'حافظه',
      rightTitle: 'صورت‌حساب‌های سامانه',
      rightTag: 'سند',
      rows: [
        { label: 'منبع مانده', a: 'فایل شخصی', b: 'صورت‌حساب صادرشده', bad: true },
        { label: 'پرداخت نیمه', a: 'ثبت نشده', b: 'روی همان صورت‌حساب', bad: true },
        { label: 'پیش‌بینی دریافت', a: 'با مانده قاطی شده', b: 'جدا و با مرز مشخص', bad: true },
      ],
      verdict: 'عدد بی‌سند، تصمیم را لرزان می‌کند',
      note: 'پیش‌بینی دریافت از وقایع می‌آید، اما برآورد است؛ نه ماندهٔ قطعی.',
    },
    root: {
      kicker: 'زنجیرهٔ اتفاق',
      statement: 'وقایع مالی از پرونده و صورت‌حساب جدا شدند و در جدول شخصی زندگی کردند.',
      nodes: [
        { n: '۰۱', label: 'سفارش', sub: 'کار تحویل‌شده' },
        { n: '۰۲', label: 'صورت‌حساب', sub: 'صادرشده در سامانه' },
        { n: '۰۳', label: 'جدول شخصی', sub: 'پرداخت ناقص ثبت شد', broken: true },
        { n: '۰۴', label: 'تصمیم مالی', sub: 'روی عدد ناهمخوان' },
      ],
      breakNote: 'بین صورت‌حساب و تصمیم مالی، یک منبع موازی و بی‌سند ساخته شد.',
      verdict: 'تصمیم مالی خانهٔ دیگری پیدا کرد: جدول شخصی.',
    },
    cost: {
      kicker: 'هزینهٔ واقعی',
      word: 'عدد معلق',
      lead: 'وقتی مانده و برآورد قاطی شوند، نه وصول قابل پیگیری است و نه برنامه‌ریزی قابل دفاع.',
      impacts: ['پیگیری پرداخت روی عدد اشتباه رفت', 'پیش‌بینی با ماندهٔ قطعی قاطی شد', 'اعتماد به گزارش مالی کم شد'],
      note: 'برآورد ≠ مانده',
    },
    rule: {
      label: 'قاعدهٔ اتاق پرونده · ۰۰۷',
      statement: 'مالی را از صورت‌حساب بخوان، نه از حافظه.',
      points: [
        { title: 'سند', text: 'هر عدد به یک صورت‌حساب صادرشده وصل باشد.' },
        { title: 'پرداخت', text: 'پرداخت‌های نیمه و مانده روی همان صورت‌حساب ثبت شوند.' },
        { title: 'مرز', text: 'پیش‌بینی دریافت از ماندهٔ قطعی جدا و برچسب «برآورد» داشته باشد.' },
      ],
    },
    morvariz: {
      label: 'در Morvariz',
      statement: 'صورت‌حساب‌ها، پرداخت‌ها و مانده کنار همان پرونده می‌مانند و پیش‌بینی دریافت مرز خودش را می‌گوید.',
      rows: [
        { time: '۹:۲۰', who: 'سفارش', text: 'کار تحویل شد', tag: 'تحویل' },
        { time: '۹:۳۵', who: 'مالی', text: 'صورت‌حساب صادر شد', tag: 'صورت‌حساب' },
        { time: '۱۰:۰۰', who: 'مشتری', text: 'پرداخت نیمه ثبت شد', tag: 'پرداخت' },
        { time: '۱۰:۰۵', who: 'مدیریت', text: 'مانده و برآورد جدا گزارش شد', tag: 'گزارش' },
      ],
      footer: 'مرز «برآورد» و «ماندهٔ قطعی» روی گزارش معلوم است.',
    },
    bench: {
      label: 'کارت میز · ببر و بچسبان',
      title: 'قبل از گزارش مالی، این چهار خط را چک کن.',
      items: [
        'هر مبلغ به یک صورت‌حساب صادرشده وصل است',
        'پرداخت‌های نیمه روی همان صورت‌حساب ثبت شده‌اند',
        'پیش‌بینی دریافت جدا از ماندهٔ قطعی نوشته شده',
        'مرز «برآورد» روی گزارش معلوم است',
      ],
      footer: 'اتاق پرونده · پروندهٔ ۰۰۷',
    },
    closing: {
      quote: 'برآورد، برآورد است؛ مانده باید سند داشته باشد.',
      cta: 'این را برای تیم مالی یا مدیر لابراتوار بفرست.',
      next: 'پروندهٔ بعدی: قفسهٔ خالی',
      foot: 'CASE ROOM / اتاق پرونده · ۰۰۷',
    },
    caption: {
      fa: "— 2026-12-28-case-room-007-invoice\n\nجدول شخصی مالی مانده‌ای نشان می‌داد و صورت‌حساب سامانه عدد دیگری داشت. نگاه اول مشکلی نداشت؛ پرداخت نیمه‌ای در جدول جا افتاده بود و پیش‌بینی نقد هم با ماندهٔ قطعی قاطی شده بود.\n\nوقتی عدد تصمیم مالی از صورت‌حساب صادرشده جدا شود، پیگیری وصول روی یک ماندهٔ اشتباه می‌رود. پیش‌بینی نقد بد نیست، به شرطی که با برچسب برآورد از مبلغ قطعی جدا بماند.\n\nصورت‌حساب، پرداخت و مانده کنار پرونده می‌مانند و Morvariz مرز برآورد را روی گزارش آشکار نگه می‌دارد. آن‌وقت معلوم است کدام عدد سند دارد و کدام فقط انتظار است.\n\nاین پیش‌بینی فقط دریافت‌های پیش‌بینی‌شده را نشان می‌دهد؛ پرداخت‌های خروجی در آن نیست و ماندهٔ قطعی حساب نمی‌شود. این پرونده نمایشی است و داده‌هایش ساختگی‌اند.\n\nیک ماندهٔ باز را انتخاب کن و ردش را تا صورت‌حساب صادرشده برو. پرداخت نیمه‌ای را که فقط در جدول شخصی پیدا کردی، برگردان روی همان صورت‌حساب.",
      en: "— 2026-12-28-case-room-007-invoice\n\nA personal spreadsheet shows a balance, and issued invoices are held in the system, so the accounts look orderly. The figures do not agree, however. A partial payment appears in one place and not in the other, while a cash forecast has been placed alongside the confirmed balance. Collection activity may then follow the wrong figure, and decisions can rest on an estimate whose boundary is unclear.\n\nA forecast can still be useful when its status is clear. The report should label it as an estimate and keep it separate from the definite balance. Amounts should trace back to issued invoices, with partial payments entered against those invoices. Morvariz keeps invoices, payments, and balances with the case record, and its report shows where the estimate ends. Slide 9 provides a bench card for the checks to make before a financial report is shared. Forward this to whoever prepares accounts or follows up outstanding payments, particularly where forecasts and confirmed balances share a column. This is a demonstration case, and the details shown are fictional.",
      ar: "— 2026-12-28-case-room-007-invoice\n\nيبدو كل شيء سليمًا للوهلة الأولى: جدول خاص يعرض الرصيد، وفواتير مسجلة في النظام. لكن رقم الجدول لا يطابق الفاتورة الصادرة، لأن دفعة جزئية لم تُدوَّن فيه، ولأن التوقع النقدي اختلط بالرصيد النهائي المؤكد.\n\nحين تنفصل الوقائع المالية عن ملف الحالة، تتابع المتابعةُ الرقمَ الخاطئ، وتُبنى القرارات على تقدير لا يعلن حدوده. التوقع النقدي أداة مفيدة بشرط أن يُسمّى تقديرًا بوضوح وأن يبقى منفصلًا عن الرصيد المؤكد.\n\nفي Morvariz تبقى الفاتورة والدفعات والأرصدة مرتبطة بملف الحالة نفسه، ويوضح التقرير أين ينتهي التقدير وأين يبدأ الرصيد المؤكد. احفظ بطاقة الطاولة في الشريحة ٩، وشارك المنشور مع الإدارة المالية أو مدير المختبر قبل إغلاق الفواتير التالية. هذا ملف حالة تجريبي، وبياناته افتراضية ولا تتضمن أي بيانات حقيقية لمريض أو عيادة.",
      de: "(`2026-12-28-case-room-007-invoice`)\n\nAuf den ersten Blick passt alles: eine persönliche Tabelle mit einem Saldo und Rechnungen im System. Doch die Tabelle weicht von der ausgestellten Rechnung ab, weil eine Teilzahlung dort nicht erfasst war und die Liquiditätsplanung mit dem endgültigen Saldo vermischt wird.\n\nLeben Finanzvorgänge getrennt von der Fallakte, folgt der Zahlungseingang einer falschen Zahl, und Entscheidungen beruhen auf einer Schätzung ohne erkennbare Grenze. Eine Liquiditätsplanung darf unterstützen, solange sie klar als Schätzung gekennzeichnet bleibt und vom endgültigen Saldo getrennt ist.\n\nIn Morvariz bleiben Rechnungen, Zahlungen und Salden an derselben Fallakte. Der Bericht zeigt, wo die Schätzung endet und der endgültige Saldo beginnt.\n\nSehen Sie sich die Werkbankkarte auf Folie 9 an, bevor Sie das nächste Mal mit zwei Zahlen arbeiten.\n\n*Demo-Fall: Personen und Angaben sind frei erfunden. Gezeigt werden keine echten Patienten- oder Klinikdaten.*",
    },
    hashtags: {
      fa: ['#Morvariz', '#اتاق_پرونده', '#مدیریت_مالی'],
      en: ['#Morvariz', '#CaseRoom', '#FinanceManagement'],
      ar: ['#Morvariz', '#DentalLab', '#الإدارة_المالية'],
      de: ['#Morvariz', '#DentalLab', '#Finanzverwaltung'],
    },
  },

  {
    id: '2026-12-28-case-room-008-stock',
    slug: 'cr-008-stock',
    caseNo: '۰۰۸',
    caseEn: 'CR-008',
    scheduledAt: '2026-12-28T15:00:00+03:30',
    motif: 'shelf',
    accent: '#7FE0D4',
    genre: { fa: 'انبار و ردیابی مواد', en: 'inventory and material traceability', ar: 'المخزون وتتبع المواد', de: 'Lager und Materialrückverfolgung' },
    coverTitle: 'قفسهٔ خالی',
    coverHook: 'بلوک زیرکونیا روی قفسه بود، اما معلوم نبود از کدام لات است و برای کدام پرونده رزرو شده.',
    coverStamp: 'پروندهٔ ۰۰۸ · اتاق پرونده',
    scene: {
      kicker: 'شروع پرونده · عصر',
      time: '۱۵:۴۰',
      place: 'انبار ← میز ساخت',
      lead: 'تکنسین برای کار فوری دنبال بلوک مناسب است. قفسه یکی دارد، ولی همان بلوک برای پروندهٔ دیگری کنار گذاشته شده و این رزرو جایی ثبت نشده. نتیجه: یا سفارش فوری می‌خوابد یا بلوک دیگری بی‌دلیل باز می‌شود.',
      lines: [
        { who: 'تکنسین', text: 'روی قفسه یک بلوک هست.' },
        { who: 'انبار', text: 'آن را برای کار دیگری کنار گذاشته‌اند.' },
        { who: 'تکنسین', text: 'کجا نوشته شده؟ هیچ‌جا.' },
      ],
    },
    evidence: {
      tag: 'سند ۱ / کارت موجودی',
      stamp: 'رزرو نشده',
      title: 'قلم روی قفسه هست، خانه‌اش معلوم نیست',
      subtitle: 'کارت نمایشی — کدها ساختگی',
      visual: 'stock',
      rows: [
        { k: 'قلم', v: 'بلوک زیرکونیا (نمونه)' },
        { k: 'موجودی فیزیکی', v: 'روی قفسه' },
        { k: 'رزرو برای پرونده', v: 'ثبت نشده' },
        { k: 'شمارهٔ لات', v: 'روی برچسب، جدا از پرونده' },
      ],
      notes: [
        { text: 'موجودی روی قفسه ≠ موجودی قابل اتکا', cls: 'n1' },
        { text: 'بدون رزرو، دو سفارش سر یک قلم دعوا دارند', cls: 'n2' },
      ],
    },
    compare: {
      tag: 'سند ۲ / دو نوع موجودی',
      leftTitle: 'قفسهٔ بدون رزرو',
      leftTag: 'شمارش چشمی',
      rightTitle: 'موجودی قابل ردیابی',
      rightTag: 'روی پرونده',
      rows: [
        { label: 'لات و شماره', a: 'فقط روی برچسب', b: 'به قلم و پرونده وصل', bad: true },
        { label: 'رزرو', a: 'در ذهن انباردار', b: 'ثبت برای پرونده', bad: true },
        { label: 'خروج قلم', a: 'بدون ثبت', b: 'با مسئول و زمان', bad: true },
      ],
      verdict: 'موجودیِ بدون رزرو، قابل واگذاری نیست',
      note: 'هر قلم باید معلوم کند برای کدام پرونده کنار گذاشته شده است.',
    },
    root: {
      kicker: 'زنجیرهٔ اتفاق',
      statement: 'رزرو در ذهن انباردار ماند و قفسه فقط شکل فیزیکی موجودی را نشان داد.',
      nodes: [
        { n: '۰۱', label: 'دریافت مواد', sub: 'لات روی برچسب' },
        { n: '۰۲', label: 'چیدن روی قفسه', sub: 'بدون رزرو' },
        { n: '۰۳', label: 'سفارش فوری', sub: 'دو دست سر یک قلم', broken: true },
        { n: '۰۴', label: 'توقف یا دورریز', sub: 'بلوک دوم بی‌دلیل باز شد' },
      ],
      breakNote: 'بین قفسه و سفارش، رزرو و مصرف به پرونده وصل نشد.',
      verdict: '',
    },
    cost: {
      kicker: 'هزینهٔ واقعی',
      word: 'توقف خط',
      lead: 'موجودیِ دیده‌نشده، یا کار فوری را می‌خواباند یا مواد را بی‌دلیل هدر می‌دهد.',
      impacts: ['سفارش فوری پشت رزرو ثبت‌نشده ماند', 'بلوک دیگری بی‌دلیل باز شد', 'ردیابی لات و هزینه سخت شد'],
      note: 'قفسه + پرونده = موجودی واقعی',
    },
    rule: {
      label: 'قاعدهٔ اتاق پرونده · ۰۰۸',
      statement: 'هر قلم روی قفسه باید خانه‌ای روی پرونده داشته باشد.',
      points: [
        { title: 'لات', text: 'هویت قلم و شمارهٔ لات از لحظهٔ دریافت ثبت شود.' },
        { title: 'رزرو', text: 'کنارگذاشتن قلم برای یک پرونده روی همان پرونده ثبت شود.' },
        { title: 'خروج', text: 'مصرف با مسئول، زمان و پروندهٔ مربوط ثبت شود.' },
      ],
    },
    morvariz: {
      label: 'در Morvariz',
      statement: 'موجودی، رزرو و مصرف به پرونده و لات وصل می‌مانند تا قفسه با سیستم یکی بماند.',
      rows: [
        { time: '۰۸:۱۵', who: 'انبار', text: 'دریافت قلم و لات ثبت شد', tag: 'دریافت' },
        { time: '۱۵:۳۰', who: 'تکنسین', text: 'رزرو برای پروندهٔ نمایشی ثبت شد', tag: 'رزرو' },
        { time: '۱۵:۴۰', who: 'انبار', text: 'قفسه: رزرو فعال را نشان می‌دهد', tag: 'موجودی' },
        { time: '۱۶:۱۰', who: 'تولید', text: 'خروج قلم با مسئول و زمان ثبت شد', tag: 'مصرف' },
      ],
      footer: 'لات، رزرو و مصرف روی یک زنجیرهٔ قابل ردیابی می‌مانند.',
    },
    bench: {
      label: 'کارت میز · ببر و بچسبان',
      title: 'قبل از برداشتن قلم از قفسه، این چهار خط را چک کن.',
      items: [
        'قلم و شمارهٔ لات روی برچسب و سیستم یکی است',
        'معلوم است برای کدام پرونده رزرو شده',
        'خروج قلم با نام مسئول ثبت می‌شود',
        'موجودی فیزیکی با موجودی سیستم تطبیق دارد',
      ],
      footer: 'اتاق پرونده · پروندهٔ ۰۰۸',
    },
    closing: {
      quote: 'موجودی روی قفسه، موجودی قابل اتکا نیست؛ موجودیِ ردیابی‌شده است.',
      cta: 'این را برای انباردار و مدیر تولید لابراتوار بفرست.',
      next: 'سریال ادامه دارد؛ پروندهٔ ۰۰۹ در راه است.',
      foot: 'CASE ROOM / اتاق پرونده · ۰۰۸',
    },
    caption: {
      fa: "— 2026-12-28-case-room-008-stock\n\nتکنسین برای سفارش فوری دنبال بلوک زیرکونیا می‌گردد. روی قفسه یک بلوک هست، اما انبار می‌گوید آن را برای پروندهٔ دیگری کنار گذاشته‌اند؛ هیچ ردیفی هم نشان نمی‌دهد برای کدام کار بوده است.\n\nدیدن قلم روی قفسه کافی نیست. اگر رزرو در ذهن انباردار بماند، یا کار فوری پشت همان قلم می‌خوابد یا بلوک دیگری بی‌دلیل باز می‌شود و بعداً معلوم نیست مصرف به کدام پرونده تعلق داشته است.\n\nشمارهٔ لات، رزرو و خروج قلم که به پرونده وصل بمانند، موجودی قفسه با مقصدش معلوم می‌شود؛ Morvariz همین اتصال را نگه می‌دارد. کنار همان قلم، خانه‌اش روی پرونده هم دیده می‌شود.\n\nدفعهٔ بعد که قلمی را برای کاری کنار گذاشتی، نام پرونده را همان لحظه روی ردیفش ثبت کن. چسباندن برچسب روی بلوک، جای آن ثبت را نمی‌گیرد.\n\nاین پرونده نمایشی است و داده‌هایش ساختگی‌اند.",
      en: "— 2026-12-28-case-room-008-stock\n\nAn urgent case is on the bench, and the technician needs a zirconia block. One block is on the shelf, although stores explains that it was set aside for another job. The case record does not show which job holds that reservation, which lot the block belongs to, or how long the reservation will stand. Two jobs can end up competing for one item, or a second block may be opened without a good reason.\n\nShelf stock tells only part of the story. The lot should be recorded at receipt, the reservation should be attached to the case it serves, and the eventual issue should carry the responsible person and time. Those links distinguish material present on the shelf from material available for release. Morvariz keeps stock, reservation, consumption, and lot connected to the relevant case record. The bench card on slide 9 lists the checks to make before taking an item from the shelf. Give this case to stores and production colleagues handling requests. This is a demonstration case, and the details shown are fictional.",
      ar: "— 2026-12-28-case-room-008-stock\n\nطلب عاجل على الطاولة، وفنيه يبحث عن بلوك زيركونيا. على الرف بلوك واحد، لكن المخزن يقول إنه محجوز لعمل آخر. لا مكان مكتوب فيه: لملف حالة من؟ من أي **لوت**؟ وحتى متى يبقى **الحجز**؟\n\nحين يكون المخزون مرئيًا بالعين فقط، يتنافس طلبان على صنف واحد؛ إما أن يتوقف الطلب العاجل، وإما أن يُفتح بلوك ثانٍ بلا سبب واضح، فيصعب تتبع اللوت وحساب التكلفة الحقيقية.\n\nكل صنف يحتاج مكانًا على ملف الحالة: يُدوَّن رقم اللوت من لحظة الاستلام، ويُكتب الحجز لملف الحالة المحدد على الملف نفسه، ويُسجَّل الصرف باسم المسؤول ووقته. في Morvariz يبقى المخزون والحجز والاستهلاك مربوطين باللوت وملف الحالة معًا.\n\nاحفظ بطاقة الطاولة في الشريحة ٩، وشارك المنشور مع أمين المخزن ومسؤول الإنتاج. وبهذا الملف الثامن تنتهي ملفات اليوم الأول في غرفة ملفات الحالة. هذا ملف حالة تجريبي، وبياناته افتراضية ولا تتضمن أي بيانات حقيقية لمريض أو عيادة.",
      de: "(`2026-12-28-case-room-008-stock`)\n\nEin Eilauftrag liegt auf dem Tisch, und am Arbeitsplatz wird ein Zirkonblock gesucht. Im Regal liegt einer, aber das Lager meldet: Er ist für einen anderen Auftrag reserviert. Weder Fall noch Los noch Frist stehen dazu irgendwo.\n\nIst Bestand nur das, was das Auge im Regal sieht, streiten zwei Aufträge um einen Artikel. Entweder wartet der Eilauftrag, oder ein zweiter Block wird ohne Grund geöffnet – und Losverfolgung wie Kosten werden schwieriger.\n\nEin Artikel braucht einen Bezug zum Fall: Losnummer beim Eingang erfassen, Reservierung an der Fallakte vermerken und die Entnahme mit verantwortlicher Person und Uhrzeit buchen. In Morvariz bleiben Bestand, Reservierung und Verbrauch mit Fall und Los verbunden.\n\nDamit endet der erste Band des Case Room. Merken Sie sich die Werkbankkarte auf Folie 9 für den nächsten Engpass im Materialregal.\n\n*Demo-Fall: Personen und Angaben sind frei erfunden. Gezeigt werden keine echten Patienten- oder Klinikdaten.*",
    },
    hashtags: {
      fa: ['#Morvariz', '#اتاق_پرونده', '#انبار_و_مواد'],
      en: ['#Morvariz', '#CaseRoom', '#InventoryTracking'],
      ar: ['#Morvariz', '#DentalLab', '#إدارة_المخزون'],
      de: ['#Morvariz', '#DentalLab', '#Materialverfolgung'],
    },
  },
  ...require('./case-room-data-extra.cjs'),

  {
    "id": "2026-12-30-case-room-019-access",
    "slug": "cr-019-access",
    "caseNo": "۰۱۹",
    "caseEn": "CR-019",
    "scheduledAt": "2026-12-30T00:00:00+03:30",
    "motif": "access",
    "accent": "#2C4A8A",
    "genre": {
      "fa": "دسترسی‌ها و نقش‌ها",
      "en": "access and roles",
      "ar": "الأدوار والصلاحيات",
      "de": "Zugriff und Rollen"
    },
    "coverTitle": "رمز پذیرش دست کی بود؟",
    "coverHook": "ترخیص روی حساب پذیرش ثبت شد؛ پذیرش می‌گوید آن روز سر کار نبود.",
    "coverStamp": "پروندهٔ ۰۱۹ · دفتر چهارم",
    "factRows": [
      {
        "k": "ژانر",
        "v": "دسترسی‌ها و نقش‌ها"
      },
      {
        "k": "نقش‌ها",
        "v": "پذیرش · تکنسین · مدیر · کلینیک"
      },
      {
        "k": "سندها",
        "v": "۱۰ اسلاید · ۱۰ شاهد"
      },
      {
        "k": "وضعیت",
        "v": "سناریوی نمایشی"
      }
    ],
    "scene": {
      "kicker": "شروع پرونده · صبح",
      "time": "۰۸:۴۰",
      "place": "اتاق تولید",
      "lead": "فایل طراحی باید باز می‌شد؛ تکنسین تازه‌کار رمز حساب پذیرش را گرفت. فردا روی همان حساب، ترخیص ثبت شد.",
      "lines": [
        {
          "who": "تکنسین",
          "text": "گفتند با حساب پذیرش وارد شوم."
        },
        {
          "who": "مدیر",
          "text": "ترخیص را چه کسی ثبت کرد؟"
        },
        {
          "who": "پذیرش",
          "text": "آن روز من سر کار نبودم."
        }
      ]
    },
    "evidence": {
      "tag": "سند ۱ / حساب‌های مشترک",
      "stamp": "بدون امضا",
      "title": "هر کار با یک حساب، بدون امضا",
      "subtitle": "گزارش نمایشی — بدون داده واقعی",
      "visual": "none",
      "rows": [
        {
          "k": "حساب پذیرش",
          "v": "رمز بین سه نفر رد و بدل می‌شد"
        },
        {
          "k": "تکنسین جدید",
          "v": "با همان حساب وارد شد"
        },
        {
          "k": "ثبت ترخیص",
          "v": "روی حساب پذیرش ثبت شد، بدون نام آدم کار"
        },
        {
          "k": "لیست قیمت",
          "v": "برای هر کس که وارد می‌شد باز بود"
        }
      ],
      "notes": [
        {
          "text": "سابقهٔ کار نام صاحب تصمیم را گم می‌کند",
          "cls": "n1"
        },
        {
          "text": "هر نقش باید حساب خودش را داشته باشد",
          "cls": "n2"
        }
      ]
    },
    "compare": {
      "tag": "سند ۲ / دو نوع دسترسی",
      "leftTitle": "حساب مشترک",
      "leftTag": "مشترک",
      "rightTitle": "نقش و دسترسی",
      "rightTag": "شخصی",
      "rows": [
        {
          "label": "ورود",
          "a": "رمز همکار",
          "b": "حساب شخصی هر نفر",
          "bad": true
        },
        {
          "label": "دیدن قیمت",
          "a": "برای همه",
          "b": "فقط نقش‌های مجاز",
          "bad": true
        },
        {
          "label": "ثبت ترخیص",
          "a": "هر کس که وارد شود",
          "b": "مجوز کیفیت: درخواست quality.inspect، تأیید quality.override",
          "bad": true
        },
        {
          "label": "پرتال کلینیک",
          "a": "وارد بخش داخلی می‌شود",
          "b": "فقط امکانات پرتال",
          "bad": true
        }
      ],
      "verdict": "دسترسی مشترک یعنی امضای بی‌نام",
      "note": "وقتی دو نفر یک حساب دارند، سوابق نمی‌گوید تصمیم مال کدام‌شان بود."
    },
    "root": {
      "kicker": "زنجیرهٔ اتفاق",
      "statement": "رمز پذیرش بین سه نفر می‌چرخید؛ ترخیص روی همان حساب ثبت شد و معلوم نیست کدام نفر آن را زد.",
      "nodes": [
        {
          "n": "۰۱",
          "label": "رمز پذیرش",
          "sub": "بین سه نفر"
        },
        {
          "n": "۰۲",
          "label": "ورود تکنسین",
          "sub": "با حساب پذیرش، بی‌نقش شخصی",
          "broken": true
        },
        {
          "n": "۰۳",
          "label": "ثبت ترخیص",
          "sub": "روی حساب پذیرش"
        },
        {
          "n": "۰۴",
          "label": "پیگیری",
          "sub": "چه کسی چه مجوزی داشت؟"
        }
      ],
      "breakNote": "بین نقش تکنسین و حسابی که با آن وارد شد، مرزی نبود.",
      "verdict": "دسترسی بی‌نام، سابقهٔ کار را بی‌اعتبار می‌کند."
    },
    "cost": {
      "kicker": "هزینهٔ واقعی",
      "word": "بی‌نامی",
      "lead": "با یک حساب مشترک، ترخیص و قیمت برای هر کس که با آن حساب وارد شود باز است.",
      "impacts": [
        "تصمیم اشتباه به نام آدم اشتباه ثبت شد",
        "تیم وقت گذاشت تا بفهمد چه چیزی عوض شده",
        "ترخیص و قیمت دست هر کس با آن حساب"
      ],
      "note": "حساب مشترک، پاسخ‌گویی را بی‌نام می‌کند"
    },
    "rule": {
      "label": "قاعدهٔ اتاق پرونده · ۰۱۹",
      "statement": "هر نفر حساب خودش را دارد؛ ترخیص امضای خودش را می‌خواهد.",
      "points": [
        {
          "title": "حساب شخصی",
          "text": "تکنسین تازه‌کار با حساب خودش وارد شود، نه با رمز پذیرش."
        },
        {
          "title": "لیست قیمت",
          "text": "دیدن لیست قیمت برای نقشی که با قیمت کار ندارد، بسته بماند."
        },
        {
          "title": "تفکیک ترخیص",
          "text": "ترخیص و تصمیم مالی، هر کدام مجوز جداگانه دارند."
        },
        {
          "title": "پرتال کلینیک",
          "text": "حساب کلینیک فقط امکانات پرتال خودش را ببیند، نه یادداشت‌های داخلی و لیست قیمت."
        }
      ]
    },
    "morvariz": {
      "label": "در Morvariz",
      "statement": "در Morvariz هر نقش دسترسی‌های مشخص خودش را دارد؛ ترخیص، مالی و پرتال کلینیک از هم جدا هستند.",
      "rows": [
        {
          "time": "۰۹:۱۰",
          "who": "مدیر",
          "text": "برای تکنسین جدید نقش ساخت: دیدن پرونده (cases.read) و کارهای تولید (production.assign)",
          "tag": "نقش"
        },
        {
          "time": "۰۹:۱۸",
          "who": "تکنسین",
          "text": "با حساب خودش وارد شد و بخش‌های خارج از نقشش را ندید",
          "tag": "دسترسی"
        },
        {
          "time": "۰۹:۲۵",
          "who": "کیفیت",
          "text": "درخواست ترخیص با quality.inspect ثبت شد؛ تأیید با quality.override",
          "tag": "ترخیص"
        },
        {
          "time": "۰۹:۳۰",
          "who": "کلینیک",
          "text": "حساب کلینیک فقط به پرتال خودش دسترسی دارد، نه به بخش‌های داخلی لابراتوار",
          "tag": "پرتال"
        }
      ],
      "footer": "هر تصمیم به حساب ثبت‌کننده‌اش گره می‌خورد، نه به رمزی که دست‌به‌دست می‌چرخد."
    },
    "bench": {
      "label": "کارت میز · ببر و بچسبان",
      "title": "قبل از ساختن حساب جدید، این چهار خط را چک کن.",
      "items": [
        "برای این نفر حساب جدا ساختم، نه رمز همکار",
        "نقشش فقط بخش‌های لازم کارش را باز می‌کند؛ نه لیست قیمت، نه مالی",
        "ترخیص فقط با مجوز کیفیت؛ مالی از تولید جداست",
        "حساب کلینیک فقط به پرتال راه دارد، نه به بخش‌های داخلی"
      ],
      "footer": "اگر خطی تیک نخورد، دسترسی را نده؛ اول نقش را درست کن."
    },
    "closing": {
      "quote": "وقتی ترخیص را حساب پذیرش می‌زند، هیچ‌کس امضا نکرده است.",
      "cta": "اسلاید ۹ را به مدیر لابراتوار نشان بده.",
      "next": "پرونده‌های تازه از دفتر چهارم",
      "foot": "اتاق پرونده · پروندهٔ ۰۱۹"
    },
    "caption": {
      "fa": "ترخیص روی حساب پذیرش ثبت شد؛ پذیرش می‌گوید آن روز سر کار نبود.\n\nهر دسترسی که به آن حساب داده شده باشد، از دیدن لیست قیمت تا ثبت درخواست یا تأیید ترخیص و ویرایش عددهای مالی، برای هر کسی که با همان حساب وارد شود باز است. بعد هم تیم باید دنبال این بگردد که تغییر از کجا آمده.\n\nبرای شروع، یک کار تمام‌شده را باز کن و ببین ترخیص با کدام حساب ثبت شده. هر نفر باید حساب خودش را داشته باشد و نقشش فقط بخش‌هایی را باز کند که کارش لازم دارد. ترخیص و تصمیم‌های مالی مجوز جداگانه دارند و حساب کلینیک فقط به پرتال خودش دسترسی دارد، نه به بخش‌های داخلی لابراتوار.\n\nاین پرونده نمایشی است و داده‌هایش ساختگی‌اند.\n\nاسلاید ۹ را به مدیر لابراتوار نشان بده؛ چهار خطی که قبل از ساختن حساب تکنسین تازه‌کار یا کاربر کلینیک جدید باید تیک بخورد.",
      "en": "The release was recorded on the reception login. Reception says: “I wasn’t at work that day.”\n\nEvery permission attached to that account (viewing the price list, requesting or approving a release, editing financial figures) passes with the password to anyone who signs in with it. Later, the team has to trace where a change came from.\n\nFor a start, open a finished job and check which login recorded its release. Each person needs their own account, with a role that opens only the sections their work requires. Release decisions and financial decisions each carry their own permission, and a clinic account can reach only its own clinic’s portal, not the lab’s internal sections.\n\nThis is a demonstration case, and the details shown are fictional.\n\nShow slide 9 to the lab manager: four lines to tick before creating an account for a new technician or a clinic user.",
      "ar": "سُجّل قرار الإفراج على حساب الاستقبال؛ وتقول موظفة الاستقبال إنها لم تكن في العمل ذلك اليوم.\n\nكل صلاحية ممنوحة لذلك الحساب، من الاطلاع على قائمة الأسعار إلى طلب الإفراج أو اعتماده وتعديل الأرقام المالية، تنتقل مع كلمة المرور إلى كل من يدخل به. وبعد ذلك يضطر الفريق إلى تتبع مصدر التغيير.\n\nلتبدأ، افتح عملًا منتهيًا وانظر بأي حساب سُجّل إفراجه. يجب أن يكون لكل شخص حسابه الخاص، ودوره لا يفتح إلا الأقسام التي يحتاجها عمله. ولكل من قرار الإفراج والقرارات المالية صلاحياته المستقلة، وحساب العيادة لا يتجاوز بوابتها إلى الأقسام الداخلية للمختبر.\n\nهذا ملف حالة تجريبي، وبياناته افتراضية ولا تتضمن بيانات حقيقية لمريض أو عيادة.\n\nاعرض الشريحة ٩ على مدير المختبر؛ أربع نقاط تُراجع قبل إنشاء حساب لفني جديد أو مستخدم عيادة.",
      "de": "Die Freigabe wurde über das Annahmekonto erfasst. Die Annahme sagt: „An diesem Tag war ich nicht im Labor.“\n\nJede Berechtigung, die an diesem Konto hängt (Preisliste einsehen, eine Freigabe beantragen oder erteilen, Finanzzahlen ändern), wandert mit dem Passwort zu allen, die sich mit diesem Konto anmelden. Später muss das Team erst nachvollziehen, woher eine Änderung kam.\n\nÖffnen Sie zum Einstieg einen abgeschlossenen Auftrag und prüfen Sie, über welches Konto seine Freigabe erfasst wurde. Jede Person braucht ihr eigenes Konto und eine Rolle, die nur die Bereiche öffnet, die ihre Arbeit erfordert. Freigaben und Finanzentscheidungen haben jeweils eigene Berechtigungen; ein Klinikkonto erreicht nur das Portal seiner eigenen Klinik, nicht die internen Laborbereiche.\n\nDies ist ein Demo-Fall; Personen und Angaben sind frei erfunden.\n\nZeigen Sie Folie 9 der Laborleitung: vier Zeilen zum Abhaken, bevor ein Konto für eine neue Technikerin oder einen neuen Kliniknutzer entsteht."
    },
    "hashtags": {
      "fa": [
        "#Morvariz",
        "#اتاق_پرونده",
        "#مدیریت_لابراتوار"
      ],
      "en": [
        "#Morvariz",
        "#CaseRoom",
        "#DentalLab"
      ],
      "ar": [
        "#Morvariz",
        "#DentalLab",
        "#إدارة_المختبر"
      ],
      "de": [
        "#Morvariz",
        "#DentalLab",
        "#Laborleitung"
      ]
    }
  }
];
