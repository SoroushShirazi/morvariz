# Dental Terminology Glossary (MP06 §7)

Single-concept → single-translation registry. Stored enum codes stay Latin; only display labels localize via `tm_*` + `tmLabel()` (raw-code fallback, never blank). Review status: in-file translator reviewed during MP06; uncertain clinical/manufacturing terms intentionally absent (no invented guidance — lessons teach software fields only).

| Concept | en | fa | ar | de | Notes |
|---|---|---|---|---|---|
| Document types | Datasheet / Instructions for use / Safety data sheet / Equipment manual / Maintenance instruction / Calibration certificate / Handling instruction / Integration guide / Procedure / Inspection procedure / Training / Quality template / Catalog / Other | برگه اطلاعات / راهنمای مصرف / برگه داده ایمنی / دفترچه دستگاه / دستور نگهداشت / گواهی کالیبراسیون / دستور جابه‌جایی / راهنمای یکپارچه‌سازی / رویه / رویه بازرسی / آموزش / قالب کیفیت / کاتالوگ / سایر | (ar equivalents in strings.ts) | (de equivalents) | Values stored; labels display-only |
| Link targets | Inventory item / Equipment / Catalog item / Procedure document | قلم موجودی / تجهیزات / قلم کاتالوگ / سند رویه | … | Bestandsartikel / Gerät / Katalogartikel / Verfahrensdokument |  |
| Contact/note categories | Clinical / Order / Admin / Finance / Procurement / General / Relationship / Commercial / Service | بالینی / سفارش / اداری / مالی / تدارکات / عمومی / ارتباط با مشتری / بازرگانی / خدمات | … | Klinisch / Bestellung / … | Display-only; stored values unchanged |
| Integration kinds | CAD software / CAM software / Scanner / Mill / 3D printer / Wash & cure / Sintering furnace / File exchange / File-based / Test adapter | … | … | … | `ix_simulated` suffix preserved |
| Scope entities | Case / Task / Asset / Shipment | پرونده / وظیفه / دارایی / محموله | ملف / مهمة / أصل / شحنة | Fall / Aufgabe / Anlagegut / Sendung | Generic nouns; module context disambiguates |
| NCR | NCR | NCR | NCR | NCR | Industry abbreviation kept Latin in all locales by design |
| Navigation | Primary navigation | ناوبری اصلی | التنقل الرئيسي | Hauptnavigation | Aria label only |

Rules: one concept → one translation everywhere (nav, forms, tables, reports, lessons); status codes (`st*`) keep existing centralized mapping; manufacturer source documents keep original wording + revision (never overwritten); no clinical/manufacturing parameter guidance invented.
