// Localized copy for sentences the API used to send as finished English text.
// Each block is keyed by the stable server code (normalized: `a.b-c` → `srv_a_b_c`)
// and is spread into the main dictionary, so `serverText()` can resolve it and the
// server text stays only as a backwards-compatible fallback.
export const serverCopyStrings = {
  fa: {
    // Inventory center: data limitations and trace completeness.
    srv_inventory_note_derivedQuantities:
      'موجودی انبار و موجودی قابل استفاده از حرکات ثبت‌شده و رزروهای فعال محاسبه می‌شود؛ هیچ مانده ذخیره‌شده‌ای نمایش داده نمی‌شود.',
    srv_inventory_note_legacyLotProvenance:
      'حرکات قدیمی که فقط شماره لات متنی دارند و لات مرجع ندارند، به‌عنوان منشأ قدیمی یا نامشخص گزارش می‌شوند، نه لات تأییدشده.',
    srv_inventory_note_forwardTraceScope:
      'ردیابی رو به جلو فقط بر پایه رسیدها، صدورها، برگشت‌ها و ارجاع‌های صریح تولید انجام می‌شود.',
    srv_inventory_note_reservationNotIssue:
      'رزرو به‌معنای صدور فیزیکی یا مصرف واقعی مواد نیست.',
    srv_inventory_note_missingLinkUnknown:
      'نبود پیوند در ادامه زنجیره یعنی «نامشخص»، نه گواهی بر عدم مصرف مواد.',
    srv_inventory_note_onHandRemains:
      'موجودی فیزیکی همچنان در یک یا چند موقعیت باقی مانده است.',
    srv_inventory_note_activeQualityHold:
      'این لات در قرنطینه کیفیت است؛ رزروهای مرتبط باید دوباره اعتبارسنجی شوند.',
    srv_inventory_note_backwardTraceScope:
      'ردیابی رو به عقب، حرکت رسید ثبت‌شده و منشأ لات را نشان می‌دهد.',
    srv_inventory_note_lotFieldsSupplied:
      'فیلدهای لات تأمین‌کننده و سازنده فقط زمانی نمایش داده می‌شوند که وارد شده باشند؛ محصول آن‌ها را تولید نمی‌کند.',
    srv_inventory_note_supplierLotMissing: 'شماره لات تأمین‌کننده ثبت نشده است.',
    srv_inventory_note_manufacturerLotMissing: 'شماره لات سازنده ثبت نشده است.',
    srv_inventory_note_noReceiptMovement: 'هیچ حرکت رسیدی به این لات پیوند داده نشده است.',
    srv_inventory_note_impactScope:
      'این ارزیابی فقط بر پایه ارجاع‌های صریح لات و صدور است؛ پیوندهای مفقود نامشخص‌اند، نه بی‌اثر.',
    srv_inventory_note_dispositionOutsideInventory:
      'تعیین وضعیت کیفیت و تصمیم درباره محصول در اختیار انبار نیست.',

    // Equipment center: data limitations.
    srv_equipment_note_availabilityDerived:
      'دسترس‌پذیری از وضعیت ثبت‌شده، چرخه عمر، توقف، نگهداری، کالیبراسیون تأییدشده، محدودیت‌ها و وضعیت Workcell محاسبه می‌شود و گواهی رسمی نیست.',
    srv_equipment_note_usageNotRecorded:
      'استفاده واقعی از دستگاه ثبت نمی‌شود؛ سوابق تلاش عملیات (فاز ۳۱) در این نسخه وجود ندارد.',
    srv_equipment_note_workcellAllocation:
      'تخصیص‌های Workcell از فاز ۳۰ واقعیت‌های برنامه‌ریزی در سطح Workcell هستند، نه رزرو دستگاه یا استفاده واقعی.',
    srv_equipment_note_noCapacity:
      'ظرفیت و درصد بهره‌برداری محاسبه نمی‌شود، چون منبع ظرفیت تأییدشده یا دفتر استفاده واقعی وجود ندارد.',
    srv_equipment_note_noIntervals:
      'فواصل نگهداری فقط زمانی نمایش داده می‌شوند که منبع سیاست صریح ثبت شده باشد؛ محصول خودش فاصله‌ای تولید نمی‌کند.',

    // Operations center: live-state notes.
    srv_ops_note_databaseApplied: '{applied} مهاجرت اعمال شده و {pending} مهاجرت در انتظار است.',
    srv_ops_note_databaseUnreachable: 'پایگاه داده در دسترس نیست؛ وضعیت مهاجرت‌ها خوانده نشد.',
    srv_ops_note_queues:
      'عمق صف‌ها به‌صورت زنده و جداگانه برای هر سازمان خوانده می‌شود. صف خروجی و اجرای کارها در پس‌زمینه انجام می‌شود؛ پیام‌های مرده به بررسی اپراتور نیاز دارند.',
    srv_ops_note_storage:
      'حجم زنده از فراداده فایل‌های ذخیره‌شده در برابر سقف پیکربندی‌شده ({files} فایل).',
    srv_ops_note_backupVerification:
      'هنوز سازوکار پشتیبان‌گیری وجود ندارد (فاز ۵۰۹ آغاز نشده است). آن را با یک آزمون بازیابی جداگانه روی پایگاه داده آزمایشی بررسی کنید — هرگز روی محیط توسعه یا عملیاتی — سپس RPO/RTO و شواهد را ثبت کنید.',

    // Onboarding checklist.
    srv_onboarding_item_organization_profile: 'مشخصات مجموعه',
    srv_onboarding_item_organization_profile_description: 'تکمیل و فعال‌سازی مشخصات سازمانی.',
    srv_onboarding_item_users: 'کاربران',
    srv_onboarding_item_users_description: 'افزودن دست‌کم یک کاربر فعال به مجموعه.',
    srv_onboarding_item_roles: 'نقش‌ها و دسترسی‌ها',
    srv_onboarding_item_roles_description: 'تعریف دست‌کم یک نقش و تخصیص مجوزها به آن.',
    srv_onboarding_item_departments: 'واحدها و دپارتمان‌ها',
    srv_onboarding_item_departments_description: 'تعریف دست‌کم یک واحد سازمانی.',
    srv_onboarding_item_customers: 'مشتریان',
    srv_onboarding_item_customers_description: 'ثبت دست‌کم یک مشتری یا کلینیک فعال.',
    srv_onboarding_item_workflows: 'فرآیندهای کاری',
    srv_onboarding_item_workflows_description: 'انتشار دست‌کم یک نسخه از یک فرآیند کاری.',
    srv_onboarding_item_first_order: 'اولین پرونده',
    srv_onboarding_item_first_order_description: 'ثبت اولین پرونده در آزمایشگاه.',

    // Automation template catalogue.
    srv_automation_template_case_created_notify_name: 'اعلان پرونده جدید',
    srv_automation_template_case_created_notify_description:
      'با ایجاد هر پرونده، به ثبت‌کننده آن اعلان داده می‌شود تا پیگیری بی‌درنگ آغاز شود.',
    srv_automation_template_case_created_notify_safety:
      'فقط اعلان است؛ پرونده را نمی‌پذیرد، زمان‌بندی نمی‌کند و تغییر نمی‌دهد.',
    srv_automation_template_case_created_notify_category: 'مدیریت پرونده',
    srv_automation_template_case_accepted_task_name: 'پیگیری پرونده پذیرفته‌شده',
    srv_automation_template_case_accepted_task_description:
      'با پذیرش پرونده، یک وظیفه پیگیری تولید برای آن ساخته می‌شود.',
    srv_automation_template_case_accepted_task_safety:
      'فقط یک وظیفه می‌سازد؛ وضعیت تولید را تغییر نمی‌دهد و کاری را تأیید نمی‌کند.',
    srv_automation_template_case_accepted_task_category: 'تولید',
    srv_automation_template_ncr_review_notify_name: 'یادآور بازبینی کیفیت',
    srv_automation_template_ncr_review_notify_description:
      'با ثبت عدم انطباق، به مسئول کیفیت برای بازبینی آن اعلان داده می‌شود.',
    srv_automation_template_ncr_review_notify_safety:
      'فقط اعلان است؛ عدم انطباق را نمی‌بندد و قرنطینه را آزاد نمی‌کند.',
    srv_automation_template_ncr_review_notify_category: 'پشتیبانی کیفیت',
    srv_automation_template_daily_reminder_name: 'یادآور بازبینی روزانه',
    srv_automation_template_daily_reminder_description:
      'هر روز ساعت ۹:۰۰ به وقت جهانی (UTC) به دارنده اتوماسیون یادآوری می‌کند کارهای باز را بازبینی کند.',
    srv_automation_template_daily_reminder_safety:
      'فقط یادآور است؛ زمان‌بندی را تنها پس از تأیید منطقه زمانی سازمان تغییر دهید.',
    srv_automation_template_daily_reminder_category: 'اعلان‌ها',

    // Exceptions center: item details.
    srv_exceptions_detail_due: 'سررسید {date}',
    srv_exceptions_detail_waiting: '{days} روز در انتظار',
    srv_exceptions_detail_noOpenTasks: 'هیچ وظیفه بازی ندارد',
    srv_exceptions_detail_failedInspection: 'بازرسی ناموفق',
    srv_exceptions_detail_lowStock: 'قابل استفاده: {qty} {unit} در {location}',
    srv_exceptions_detail_invoiceDue: 'سررسید {date} · {amount} {currency}',
    srv_exceptions_detail_failedDelivery: 'تحویل ناموفق',
    srv_exceptions_detail_outForDelivery: '{method} · {days} روز در مسیر',
    srv_exceptions_detail_noComment: 'بدون نظر',
    srv_exceptions_detail_unusualConsumption:
      '۷ روز: {recent} {unit} در برابر میانگین {avg} در روز',
    srv_exceptions_detail_reworkSpike: '{count} مورد دوباره‌کاری در ۷ روز',
    srv_exceptions_detail_longTaskBlocked: 'شروع {days} روز پیش · همچنان مسدود',
    srv_exceptions_detail_longTaskInProgress: 'شروع {days} روز پیش · همچنان در جریان',

    // Enterprise overview notes and labels.
    srv_enterprise_note_workcellOperations:
      'عملیات ثبت‌شده در ۳۰ روز گذشته روی تجهیزات پیوندخورده (حداکثر ۲۰ پیوند بررسی می‌شود). این عدد دسترس‌پذیری یا تعهد نیست.',
    srv_enterprise_note_locationMovements:
      'همه حرکات ثبت‌شده‌ای که به این موقعیت مربوط‌اند (هر نوع).',
    srv_enterprise_note_financeGrouping:
      'گروه‌بندی بر پایه شعبه پردازش پرونده و ارز فاکتور است؛ مبالغ هرگز تبدیل یا بین ارزها ترکیب نمی‌شوند. فقط صفحه اول (۱۰۰ فاکتور).',
    srv_enterprise_note_caps:
      'شعبه‌ها حداکثر ۱۰ مورد و فهرست‌ها طبق برچسب حداکثر ۵۰/۲۰۰ مورد هستند. هدف یا رتبه‌بندی وجود ندارد.',
    srv_enterprise_note_branchFinance:
      'برگرفته از ردیف‌های فاکتور صادرشده؛ پرداخت‌ها به تفکیک فاکتور ثبت شده‌اند. هدفی در کار نیست.',
    srv_enterprise_note_branchCapacity:
      'کار تخصیص‌یافته از نسخه‌های منتشرشده زمان‌بندی؛ فقط Workcellهای فعال. هدف ظرفیتی وجود ندارد.',
    srv_enterprise_label_unassigned: 'بدون تخصیص (دامنه قدیمی)',

    // Equipment availability: reason messages, summary and unknowns.
    srv_equipment_avail_retired: 'این تجهیز بازنشسته شده و منبع تولید واجد شرایط نیست.',
    srv_equipment_avail_notCommissioned: 'هیچ تکمیل راه‌اندازی برای این تجهیز ثبت نشده است.',
    srv_equipment_avail_outOfService: 'این تجهیز خارج از سرویس علامت خورده است.',
    srv_equipment_avail_outOfServiceReason: 'این تجهیز خارج از سرویس است: {reason}',
    srv_equipment_avail_downtimeOpen:
      'یک بازه توقف باز ثبت شده است: {reason}. زمان بازگشت مورد انتظار ثبت نشده است.',
    srv_equipment_avail_downtimeOpenExpected:
      'یک بازه توقف باز ثبت شده است: {reason}. بازگشت مورد انتظار: {date}.',
    srv_equipment_avail_awaitingReturnToService:
      'تعمیر کامل شده اما تصمیم مجاز بازگشت به سرویس هنوز لازم است.',
    srv_equipment_avail_maintenanceActive: 'نگهداری در وضعیت {status} است: {title}.',
    srv_equipment_avail_maintenanceOverdue:
      'کار پیشگیرانه یا بازرسی از {date} عقب افتاده است: {title}.',
    srv_equipment_avail_incidentOpen: 'یک حادثه با شدت {severity} هنوز باز است: {description}',
    srv_equipment_avail_restrictionActive: 'محدودیت {kind}: {reason}',
    srv_equipment_avail_branchUnassigned: 'هیچ شعبه مسئولی ثبت نشده است.',
    srv_equipment_avail_workcellUnassigned: 'هیچ Workcellی تخصیص نیافته است.',
    srv_equipment_avail_workcellInactive:
      'همه Workcellهای تخصیص‌یافته غیرفعال یا در دسترس نیستند.',
    srv_equipment_avail_multipleWorkcells:
      'بیش از یک Workcell فعال تخصیص یافته است؛ منبع تولید فعلی مبهم است.',
    srv_equipment_avail_calibrationUnassessed:
      'قابلیت اعمال کالیبراسیون برای این تجهیز ارزیابی نشده است.',
    srv_equipment_avail_calibrationMissing:
      'این تجهیز به کالیبراسیون نیاز دارد اما هیچ رکورد کالیبراسیون تأییدشده‌ای وجود ندارد.',
    srv_equipment_avail_calibrationFailed:
      'نتیجه آخرین کالیبراسیون تأییدشده {result} است. تجهیز تا کالیبراسیون مجدد و بازبینی محدود شده است.',
    srv_equipment_avail_calibrationIncomplete:
      'آخرین رکورد کالیبراسیون تأییدشده نتیجه قبولی ندارد.',
    srv_equipment_avail_calibrationDueUnknown:
      'کالیبراسیون تأییدشده تاریخ سررسید ثبت‌شده ندارد؛ اعتبار قابل احراز نیست.',
    srv_equipment_avail_calibrationExpired: 'کالیبراسیون در {date} منقضی شده است.',
    srv_equipment_avail_calibrationDueSoon: 'کالیبراسیون در {date} سررسید می‌شود.',
    srv_equipment_avail_calibrationReviewPending:
      'رکورد کالیبراسیون جدیدتری در انتظار بازبینی است؛ رکورد تأییدشده بالا معتبر است.',
    srv_equipment_avail_summaryNone:
      'هیچ محدودیت مسدودکننده‌ای ثبت نشده است. این وضعیت دسترس‌پذیری از داده‌ها محاسبه می‌شود و گواهی رسمی نیست.',
    srv_equipment_avail_unknown_branch: 'شعبه مسئول تخصیص نیافته است.',
    srv_equipment_avail_unknown_calibrationApplicability:
      'قابلیت اعمال کالیبراسیون ارزیابی نشده است.',
    srv_equipment_avail_unknown_calibrationRecord:
      'هیچ رکورد کالیبراسیون تأییدشده‌ای وجود ندارد.',
    srv_equipment_avail_unknown_calibrationResult: 'نتیجه کالیبراسیون، قبولی نیست.',
    srv_equipment_avail_unknown_calibrationDue: 'تاریخ سررسید کالیبراسیون نامشخص است.',
    srv_equipment_avail_status_inprogress: 'در جریان',
    srv_equipment_avail_status_blocked: 'مسدود',
    srv_equipment_avail_status_awaitingparts: 'در انتظار قطعات',
    srv_equipment_avail_status_awaitingservice: 'در انتظار سرویس',
    srv_equipment_avail_status_awaitingreturntoservice: 'در انتظار بازگشت به سرویس',
    srv_equipment_avail_result_failed: 'ناموفق',
    srv_equipment_avail_result_outoftolerance: 'خارج از تلورانس',
    srv_equipment_avail_severity_low: 'کم',
    srv_equipment_avail_severity_medium: 'متوسط',
    srv_equipment_avail_severity_high: 'بالا',
    srv_equipment_avail_severity_critical: 'بحرانی',

    // Execution center: data notes.
    srv_execution_note_publishedScheduleOnly:
      'فقط تخصیص‌های منتشرشده و جاری زمان‌بندی استفاده می‌شوند.',
    srv_execution_note_materialTravelerNA:
      'ابعاد مواد و Traveler تا وجود آن منابع، در آماده‌سازی «قابل اعمال نیست» هستند.',
    srv_execution_note_workbenchBounded:
      'میز کار به ۱۰۰ وظیفه باز یا در جریان محدود است.',
    srv_execution_note_readinessPointInTime:
      'آمادگی، ارزیابی لحظه‌ای رکوردهای مرجع است.',
    srv_execution_note_materialPlanning:
      'نیازمندی‌های مواد، واقعیت تولید و برنامه‌ریزی‌اند؛ موجودی، لات‌ها، رزروها و صدورها واقعیت انبارند.',
    srv_execution_note_travelerUnavailable:
      'آمادگی اجرای Traveler تا وجود منبع انتشار یا تلاش Traveler در دسترس نیست.',
    srv_execution_note_plannedNotActual: 'مقادیر زمان‌بندی‌شده واقعیت اجرا نیستند.',
    srv_execution_note_actualUsageInventory:
      'استفاده واقعی فقط از طریق صدورها و حرکات معتبر انبار و رکوردهای عملیات نمایش داده می‌شود.',
    srv_execution_note_countsFirst50:
      'شمارش‌ها بر پایه ۵۰ وظیفه اول باز یا در جریان است.',
    srv_execution_note_blockersFacts:
      'موانع، واقعیت‌های فعلی دامنه منبع‌اند، نه یک فرافکنی ذخیره‌شده.',
    srv_execution_note_noOee:
      'هیچ شاخص OEE، توان عملیاتی یا بهره‌برداری محاسبه نمی‌شود.',

    // Analytics: material, finance, clinic and supply notes.
    srv_analytics_note_warehouses:
      'مقادیر موجودی به تفکیک قلم است و هرگز بین واحدها جمع نمی‌شود؛ فقط شمارش.',
    srv_analytics_note_consumption:
      'فقط ردیف‌های مصرف و ضایعات، گروه‌بندی‌شده بر پایه واحد — هرگز بین واحدها جمع نمی‌شود.',
    srv_analytics_note_financeSummary:
      'مبالغ فاکتورهای صادرشده مطالبات‌اند، نه درآمد یا سود؛ سبدها به تفکیک ارز و بدون تبدیل.',
    srv_analytics_note_clinics:
      'سفارش تکراری یعنی بیش از یک پرونده در بازه. حجم به‌معنای رضایت نیست؛ استنباط ریزش وجود ندارد؛ داده هر کلینیک از کلینیک دیگر جدا می‌ماند.',
    srv_analytics_note_suppliers:
      'فقط مقادیر؛ بدون امتیاز عملکرد؛ بدون ادعای تحویل به‌موقع (تاریخ تعهدی وجود ندارد).',
    srv_analytics_note_suppliersBranch:
      'فقط مقادیر؛ بدون امتیاز عملکرد؛ بدون ادعای تحویل به‌موقع (تاریخ تعهدی وجود ندارد). دامنه بر پایه پیوند درخواست محدود به شعبه است.',
  },
  en: {
    srv_inventory_note_derivedQuantities:
      'On-hand and available quantities are derived from posted movements and active reservations; no stored balance is exposed.',
    srv_inventory_note_legacyLotProvenance:
      'Historical movements with a free-text lot but no lot master are reported as legacy/unknown provenance, not as verified lot records.',
    srv_inventory_note_forwardTraceScope:
      'Forward trace uses only posted receipts, issues, returns and explicit production references.',
    srv_inventory_note_reservationNotIssue:
      'A reservation is not proof of physical issue or actual consumption.',
    srv_inventory_note_missingLinkUnknown:
      'A missing downstream link is unknown, not proof that material was unused.',
    srv_inventory_note_onHandRemains: 'Physical on-hand remains at one or more locations.',
    srv_inventory_note_activeQualityHold:
      'The lot has an active quality hold; affected reservations must be revalidated.',
    srv_inventory_note_backwardTraceScope:
      'Backward trace shows the recorded receipt movement and lot provenance.',
    srv_inventory_note_lotFieldsSupplied:
      'Supplier and manufacturer lot fields are shown only when supplied; the product never generates them.',
    srv_inventory_note_supplierLotMissing: 'Supplier lot is missing.',
    srv_inventory_note_manufacturerLotMissing: 'Manufacturer lot is missing.',
    srv_inventory_note_noReceiptMovement: 'No receipt movement is linked.',
    srv_inventory_note_impactScope:
      'Impact is based only on explicit lot and issue references; missing links are unknown, not unaffected.',
    srv_inventory_note_dispositionOutsideInventory:
      'Quality disposition and product decisions remain outside inventory authority.',

    srv_equipment_note_availabilityDerived:
      'Availability is derived from persisted status, lifecycle, downtime, maintenance, approved calibration, restrictions and Workcell state. It is not a certification.',
    srv_equipment_note_usageNotRecorded:
      'Actual equipment usage is not recorded; operation-attempt records (Phase 31) do not exist in this release.',
    srv_equipment_note_workcellAllocation:
      'Workcell allocations from Phase 30 are workcell-level planning facts, not equipment reservations or actual usage.',
    srv_equipment_note_noCapacity:
      'Capacity and utilization percentages are not calculated because no approved capacity source or actual usage ledger exists.',
    srv_equipment_note_noIntervals:
      'Maintenance intervals are shown only when an explicit policy source was supplied; no interval is generated by the product.',

    srv_ops_note_databaseApplied: '{applied} applied, {pending} pending.',
    srv_ops_note_databaseUnreachable:
      'Database is not reachable; migration state could not be read.',
    srv_ops_note_queues:
      'Live per-organization depths. Outbox and job runners dispatch in the background; dead-letters need operator review.',
    srv_ops_note_storage:
      'Live bytes from stored file metadata vs the configured cap ({files} files).',
    srv_ops_note_backupVerification:
      'No backup mechanism exists yet (phase 509 NOT_STARTED). Verify with an isolated restore test on a scratch database — never against Dev/prod — then record RPO/RTO and evidence.',

    srv_onboarding_item_organization_profile: 'Organization profile',
    srv_onboarding_item_organization_profile_description:
      'Complete and activate the organization profile.',
    srv_onboarding_item_users: 'Users',
    srv_onboarding_item_users_description:
      'Add at least one active user to the organization.',
    srv_onboarding_item_roles: 'Roles and permissions',
    srv_onboarding_item_roles_description:
      'Define at least one role and assign permissions to it.',
    srv_onboarding_item_departments: 'Units and departments',
    srv_onboarding_item_departments_description: 'Define at least one organizational unit.',
    srv_onboarding_item_customers: 'Customers',
    srv_onboarding_item_customers_description: 'Register at least one active customer or clinic.',
    srv_onboarding_item_workflows: 'Workflows',
    srv_onboarding_item_workflows_description: 'Publish at least one version of a workflow.',
    srv_onboarding_item_first_order: 'First case',
    srv_onboarding_item_first_order_description: 'Record the first laboratory case.',

    srv_automation_template_case_created_notify_name: 'Notify on new case',
    srv_automation_template_case_created_notify_description:
      'When a case is created, notify the person who registered it so follow-up starts immediately.',
    srv_automation_template_case_created_notify_safety:
      'Notification only. It does not accept, schedule or modify the case.',
    srv_automation_template_case_created_notify_category: 'Case administration',
    srv_automation_template_case_accepted_task_name: 'Follow up an accepted case',
    srv_automation_template_case_accepted_task_description:
      'When a case is accepted, create a production follow-up task for the case.',
    srv_automation_template_case_accepted_task_safety:
      'Creates a task only. It never changes production status or approves work.',
    srv_automation_template_case_accepted_task_category: 'Production',
    srv_automation_template_ncr_review_notify_name: 'Quality review reminder',
    srv_automation_template_ncr_review_notify_description:
      'When a nonconformance is created, notify the quality owner to review it.',
    srv_automation_template_ncr_review_notify_safety:
      'Notification only. It never closes an NCR or releases a hold.',
    srv_automation_template_ncr_review_notify_category: 'Quality support',
    srv_automation_template_daily_reminder_name: 'Daily review reminder',
    srv_automation_template_daily_reminder_description:
      'Every day at 09:00 UTC, notify the automation owner to review open work.',
    srv_automation_template_daily_reminder_safety:
      'Reminder only. Change the schedule only after confirming the organization timezone.',
    srv_automation_template_daily_reminder_category: 'Notifications',

    srv_exceptions_detail_due: 'Due {date}',
    srv_exceptions_detail_waiting: 'Waiting {days}d',
    srv_exceptions_detail_noOpenTasks: 'No open tasks',
    srv_exceptions_detail_failedInspection: 'Failed inspection',
    srv_exceptions_detail_lowStock: 'Available: {qty} {unit} at {location}',
    srv_exceptions_detail_invoiceDue: 'Due {date} · {amount} {currency}',
    srv_exceptions_detail_failedDelivery: 'Failed delivery',
    srv_exceptions_detail_outForDelivery: '{method} · out {days}d',
    srv_exceptions_detail_noComment: 'No comment',
    srv_exceptions_detail_unusualConsumption: '7d: {recent} {unit} vs avg {avg}/d',
    srv_exceptions_detail_reworkSpike: 'Rework {count} in 7d',
    srv_exceptions_detail_longTaskBlocked: 'Started {days}d ago · still blocked',
    srv_exceptions_detail_longTaskInProgress: 'Started {days}d ago · still in progress',

    srv_enterprise_note_workcellOperations:
      'Recorded operations in the last 30 days on linked equipment (max 20 links scanned). Not availability, not a promise.',
    srv_enterprise_note_locationMovements:
      'All-time movement rows touching this location (any type).',
    srv_enterprise_note_financeGrouping:
      "Grouped by the case's processing branch and invoice currency; amounts are never converted or mixed across currencies. First page only (100 invoices).",
    srv_enterprise_note_caps:
      'Branches capped at 10; lists capped at 50/200 as labeled. No targets, no rankings.',
    srv_enterprise_note_branchFinance:
      'Derived from issued invoice rows; payments recorded per invoice. No targets.',
    srv_enterprise_note_branchCapacity:
      'Allocated work from published schedule versions; workcells active only. No capacity targets.',
    srv_enterprise_label_unassigned: 'Unassigned (legacy scope)',

    srv_equipment_avail_retired:
      'This equipment is retired and is not an eligible production resource.',
    srv_equipment_avail_notCommissioned:
      'No commissioning completion is recorded for this equipment.',
    srv_equipment_avail_outOfService: 'The equipment is marked out of service.',
    srv_equipment_avail_outOfServiceReason: 'The equipment is out of service: {reason}',
    srv_equipment_avail_downtimeOpen:
      'An open downtime interval is recorded: {reason}. No expected return time is recorded.',
    srv_equipment_avail_downtimeOpenExpected:
      'An open downtime interval is recorded: {reason}. Expected back: {date}.',
    srv_equipment_avail_awaitingReturnToService:
      'Repair work is complete but an authorized return-to-service decision is still required.',
    srv_equipment_avail_maintenanceActive: 'Maintenance is {status}: {title}.',
    srv_equipment_avail_maintenanceOverdue:
      'Preventive/inspection work is overdue since {date}: {title}.',
    srv_equipment_avail_incidentOpen: 'A {severity} incident is still open: {description}',
    srv_equipment_avail_restrictionActive: '{kind} restriction: {reason}',
    srv_equipment_avail_branchUnassigned: 'No responsible branch is recorded.',
    srv_equipment_avail_workcellUnassigned: 'No Workcell is assigned.',
    srv_equipment_avail_workcellInactive: 'Every assigned Workcell is inactive or unavailable.',
    srv_equipment_avail_multipleWorkcells:
      'More than one active Workcell is assigned; the current production resource is ambiguous.',
    srv_equipment_avail_calibrationUnassessed:
      'Calibration applicability has not been assessed for this equipment.',
    srv_equipment_avail_calibrationMissing:
      'This equipment requires calibration but no approved calibration record exists.',
    srv_equipment_avail_calibrationFailed:
      'The latest approved calibration result is {result}. The equipment is restricted pending recalibration and review.',
    srv_equipment_avail_calibrationIncomplete:
      'The latest approved calibration record does not contain a passing result.',
    srv_equipment_avail_calibrationDueUnknown:
      'The approved calibration has no recorded due date; validity cannot be established.',
    srv_equipment_avail_calibrationExpired: 'Calibration expired on {date}.',
    srv_equipment_avail_calibrationDueSoon: 'Calibration is due on {date}.',
    srv_equipment_avail_calibrationReviewPending:
      'A newer calibration record is waiting for review; the approved record above remains authoritative.',
    srv_equipment_avail_summaryNone:
      'No blocking restriction is recorded. This is a data-derived availability state, not a certification.',
    srv_equipment_avail_unknown_branch: 'Responsible branch is not assigned.',
    srv_equipment_avail_unknown_calibrationApplicability:
      'Calibration applicability is not assessed.',
    srv_equipment_avail_unknown_calibrationRecord: 'No approved calibration record.',
    srv_equipment_avail_unknown_calibrationResult:
      'Calibration result is not a passing result.',
    srv_equipment_avail_unknown_calibrationDue: 'Calibration due date is unknown.',
    srv_equipment_avail_status_inprogress: 'In progress',
    srv_equipment_avail_status_blocked: 'Blocked',
    srv_equipment_avail_status_awaitingparts: 'Awaiting parts',
    srv_equipment_avail_status_awaitingservice: 'Awaiting service',
    srv_equipment_avail_status_awaitingreturntoservice: 'Awaiting return to service',
    srv_equipment_avail_result_failed: 'Failed',
    srv_equipment_avail_result_outoftolerance: 'Out of tolerance',
    srv_equipment_avail_severity_low: 'low',
    srv_equipment_avail_severity_medium: 'medium',
    srv_equipment_avail_severity_high: 'high',
    srv_equipment_avail_severity_critical: 'critical',

    srv_execution_note_publishedScheduleOnly:
      'Only current published schedule allocations are used.',
    srv_execution_note_materialTravelerNA:
      'Material and Traveler dimensions are preparation NotApplicable until those sources exist.',
    srv_execution_note_workbenchBounded:
      'Workbench is bounded to the first 100 open/in-progress tasks.',
    srv_execution_note_readinessPointInTime:
      'Readiness is a point-in-time evaluation of authoritative source records.',
    srv_execution_note_materialPlanning:
      'Material requirements are production/planning facts; stock, lots, reservations and issues are Inventory facts.',
    srv_execution_note_travelerUnavailable:
      'Traveler execution readiness is not available until a Traveler release/attempt source exists.',
    srv_execution_note_plannedNotActual:
      'Planned schedule values are not actual execution facts.',
    srv_execution_note_actualUsageInventory:
      'Actual usage is shown only through authoritative Inventory issues/movements and operation records.',
    srv_execution_note_countsFirst50:
      'Counts are based on the first 50 open/in-progress tasks.',
    srv_execution_note_blockersFacts:
      'Blockers are current source-domain facts, not a cached projection.',
    srv_execution_note_noOee:
      'No OEE, throughput or utilization metric is calculated.',

    srv_analytics_note_warehouses:
      'On-hand quantities are per item and never summed across units; counts only.',
    srv_analytics_note_consumption:
      'Consume+Waste rows only, grouped by unit — never summed across units.',
    srv_analytics_note_financeSummary:
      'Issued invoice amounts are receivables, never revenue or profit; per-currency buckets, never converted.',
    srv_analytics_note_clinics:
      'Repeat ordering = >1 case in window. Volume is not satisfaction; no churn inference; per-clinic data never crosses clinics.',
    srv_analytics_note_suppliers:
      'Quantities only; no performance ratings; no on-time claims (no promised dates).',
    srv_analytics_note_suppliersBranch:
      'Quantities only; no performance ratings; no on-time claims (no promised dates). Branch-scoped via request linkage.',
  },
  ar: {
    srv_inventory_note_derivedQuantities:
      'تُحتسب الكميات الموجودة والمتاحة من الحركات المسجّلة والحجوزات النشطة؛ ولا يُعرض أي رصيد مخزَّن.',
    srv_inventory_note_legacyLotProvenance:
      'الحركات القديمة التي تحمل رقم دفعة نصيًا دون سجلّ دفعة تُعرض كمصدر قديم أو غير معروف، لا كدفعة موثّقة.',
    srv_inventory_note_forwardTraceScope:
      'يعتمد التتبّع الأمامي على عمليات الاستلام والإصدار والإرجاع والمراجع الإنتاجية الصريحة فقط.',
    srv_inventory_note_reservationNotIssue:
      'الحجز ليس دليلًا على إصدار فعلي أو استهلاك حقيقي.',
    srv_inventory_note_missingLinkUnknown:
      'غياب الرابط اللاحق يعني «غير معروف»، وليس دليلًا على عدم استخدام المادة.',
    srv_inventory_note_onHandRemains:
      'لا يزال المخزون الفعلي موجودًا في موقع واحد أو أكثر.',
    srv_inventory_note_activeQualityHold:
      'على هذه الدفعة حجز جودة نشط؛ يجب إعادة التحقق من الحجوزات المتأثرة.',
    srv_inventory_note_backwardTraceScope:
      'يعرض التتبّع الخلفي حركة الاستلام المسجّلة ومصدر الدفعة.',
    srv_inventory_note_lotFieldsSupplied:
      'تظهر حقول دفعة المورّد والشركة المصنّعة فقط عند إدخالها؛ ولا يولّدها النظام تلقائيًا.',
    srv_inventory_note_supplierLotMissing: 'رقم دفعة المورّد غير مسجّل.',
    srv_inventory_note_manufacturerLotMissing: 'رقم دفعة الشركة المصنّعة غير مسجّل.',
    srv_inventory_note_noReceiptMovement: 'لا توجد حركة استلام مرتبطة بهذه الدفعة.',
    srv_inventory_note_impactScope:
      'يستند هذا التقييم إلى مراجع الدفعة والإصدار الصريحة فقط؛ الروابط المفقودة غير معروفة وليست بلا أثر.',
    srv_inventory_note_dispositionOutsideInventory:
      'تحديد حالة الجودة وقرارات المنتج خارج صلاحية المخزون.',

    srv_equipment_note_availabilityDerived:
      'تُستنتج الإتاحة من الحالة المسجّلة ودورة الحياة والتوقف والصيانة والمعايرة المعتمدة والقيود وحالة خلية العمل، وهي ليست شهادة اعتماد.',
    srv_equipment_note_usageNotRecorded:
      'لا يُسجَّل الاستخدام الفعلي للمعدات؛ فسجلات محاولات التشغيل (المرحلة 31) غير موجودة في هذا الإصدار.',
    srv_equipment_note_workcellAllocation:
      'تخصيصات خلية العمل (المرحلة 30) حقائق تخطيط على مستوى الخلية، وليست حجوزات معدات أو استخدامًا فعليًا.',
    srv_equipment_note_noCapacity:
      'لا تُحتسب نسب السعة والاستخدام لعدم وجود مصدر سعة معتمد أو سجل استخدام فعلي.',
    srv_equipment_note_noIntervals:
      'تظهر فواصل الصيانة فقط عند توفير مصدر سياسة صريح؛ ولا يولّد النظام أي فاصل تلقائيًا.',

    srv_ops_note_databaseApplied: '{applied} ترحيلًا مطبَّقًا و{pending} قيد الانتظار.',
    srv_ops_note_databaseUnreachable:
      'قاعدة البيانات غير متاحة؛ تعذّرت قراءة حالة الترحيلات.',
    srv_ops_note_queues:
      'أعماق الطوابير حيّة لكل مؤسسة على حدة. يُرسَل صندوق الصادر وتُنفَّذ المهام في الخلفية؛ والرسائل الميتة تحتاج إلى مراجعة المشغّل.',
    srv_ops_note_storage:
      'حجم حيّ من بيانات الملفات المخزّنة مقابل الحد الأقصى المضبوط ({files} ملفًا).',
    srv_ops_note_backupVerification:
      'لا توجد آلية نسخ احتياطي بعد (المرحلة 509 لم تبدأ). تحقّق منها باختبار استعادة معزول على قاعدة بيانات تجريبية — لا على بيئة التطوير أو الإنتاج — ثم سجّل RPO/RTO والأدلة.',

    srv_onboarding_item_organization_profile: 'ملف المؤسسة',
    srv_onboarding_item_organization_profile_description: 'استكمال ملف المؤسسة وتنشيطه.',
    srv_onboarding_item_users: 'المستخدمون',
    srv_onboarding_item_users_description: 'إضافة مستخدم نشط واحد على الأقل إلى المؤسسة.',
    srv_onboarding_item_roles: 'الأدوار والصلاحيات',
    srv_onboarding_item_roles_description: 'تعريف دور واحد على الأقل وإسناد الصلاحيات إليه.',
    srv_onboarding_item_departments: 'الوحدات والأقسام',
    srv_onboarding_item_departments_description: 'تعريف وحدة تنظيمية واحدة على الأقل.',
    srv_onboarding_item_customers: 'العملاء',
    srv_onboarding_item_customers_description: 'تسجيل عميل أو عيادة نشطة واحدة على الأقل.',
    srv_onboarding_item_workflows: 'مسارات العمل',
    srv_onboarding_item_workflows_description: 'نشر نسخة واحدة على الأقل من مسار عمل.',
    srv_onboarding_item_first_order: 'أول ملف',
    srv_onboarding_item_first_order_description: 'تسجيل أول ملف في المختبر.',

    srv_automation_template_case_created_notify_name: 'إشعار بشأن ملف جديد',
    srv_automation_template_case_created_notify_description:
      'عند إنشاء ملف، يُشعَر من سجّله لتبدأ المتابعة فورًا.',
    srv_automation_template_case_created_notify_safety:
      'إشعار فقط؛ لا يقبل الملف ولا يجدوله ولا يعدّله.',
    srv_automation_template_case_created_notify_category: 'إدارة الملفات',
    srv_automation_template_case_accepted_task_name: 'متابعة ملف مقبول',
    srv_automation_template_case_accepted_task_description:
      'عند قبول ملف، تُنشأ مهمة متابعة إنتاجية له.',
    srv_automation_template_case_accepted_task_safety:
      'ينشئ مهمة فقط؛ ولا يغيّر حالة الإنتاج ولا يعتمد العمل.',
    srv_automation_template_case_accepted_task_category: 'الإنتاج',
    srv_automation_template_ncr_review_notify_name: 'تذكير بمراجعة الجودة',
    srv_automation_template_ncr_review_notify_description:
      'عند تسجيل عدم مطابقة، يُشعَر مسؤول الجودة لمراجعتها.',
    srv_automation_template_ncr_review_notify_safety:
      'إشعار فقط؛ لا يغلق عدم المطابقة ولا يرفع الإيقاف.',
    srv_automation_template_ncr_review_notify_category: 'دعم الجودة',
    srv_automation_template_daily_reminder_name: 'تذكير المراجعة اليومية',
    srv_automation_template_daily_reminder_description:
      'كل يوم عند الساعة 09:00 بتوقيت UTC، يذكّر صاحب الأتمتة بمراجعة الأعمال المفتوحة.',
    srv_automation_template_daily_reminder_safety:
      'تذكير فقط؛ لا تغيّر الجدولة إلا بعد تأكيد المنطقة الزمنية للمؤسسة.',
    srv_automation_template_daily_reminder_category: 'الإشعارات',

    srv_exceptions_detail_due: 'الاستحقاق {date}',
    srv_exceptions_detail_waiting: 'بانتظار {days} يومًا',
    srv_exceptions_detail_noOpenTasks: 'لا توجد مهام مفتوحة',
    srv_exceptions_detail_failedInspection: 'فحص غير ناجح',
    srv_exceptions_detail_lowStock: 'المتاح: {qty} {unit} في {location}',
    srv_exceptions_detail_invoiceDue: 'الاستحقاق {date} · {amount} {currency}',
    srv_exceptions_detail_failedDelivery: 'تسليم غير ناجح',
    srv_exceptions_detail_outForDelivery: '{method} · {days} يومًا في الطريق',
    srv_exceptions_detail_noComment: 'لا يوجد تعليق',
    srv_exceptions_detail_unusualConsumption:
      '٧ أيام: {recent} {unit} مقابل متوسط {avg} يوميًا',
    srv_exceptions_detail_reworkSpike: '{count} إعادة عمل خلال ٧ أيام',
    srv_exceptions_detail_longTaskBlocked: 'بدأت قبل {days} يومًا · ما زالت متوقفة',
    srv_exceptions_detail_longTaskInProgress: 'بدأت قبل {days} يومًا · ما زالت قيد التنفيذ',

    srv_enterprise_note_workcellOperations:
      'العمليات المسجّلة خلال آخر ٣٠ يومًا على المعدات المرتبطة (يُفحص ٢٠ رابطًا كحد أقصى). ليست إتاحة ولا التزامًا.',
    srv_enterprise_note_locationMovements:
      'كل حركات المخزون المرتبطة بهذا الموقع (أي نوع).',
    srv_enterprise_note_financeGrouping:
      'التجميع حسب فرع معالجة الملف وعملة الفاتورة؛ ولا تُحوَّل المبالغ أو تُخلط بين العملات. الصفحة الأولى فقط (١٠٠ فاتورة).',
    srv_enterprise_note_caps:
      'الفروع بحد أقصى ١٠، والقوائم بحد أقصى ٥٠/٢٠٠ وفق التسمية. لا أهداف ولا ترتيب.',
    srv_enterprise_note_branchFinance:
      'مستخلص من صفوف الفواتير الصادرة؛ والمدفوعات مسجّلة لكل فاتورة. لا أهداف.',
    srv_enterprise_note_branchCapacity:
      'العمل المخصّص من نسخ الجدولة المنشورة؛ خلايا العمل النشطة فقط. لا أهداف سعة.',
    srv_enterprise_label_unassigned: 'غير مُسنَد (نطاق قديم)',

    srv_equipment_avail_retired:
      'هذه المعدة متقاعدة وليست مورد إنتاج مؤهلًا.',
    srv_equipment_avail_notCommissioned:
      'لا يوجد سجل لإكمال التشغيل الأولي لهذه المعدة.',
    srv_equipment_avail_outOfService: 'المعدة موسومة بأنها خارج الخدمة.',
    srv_equipment_avail_outOfServiceReason: 'المعدة خارج الخدمة: {reason}',
    srv_equipment_avail_downtimeOpen:
      'توجد فترة توقف مفتوحة: {reason}. ولا يوجد وقت عودة متوقع مسجّل.',
    srv_equipment_avail_downtimeOpenExpected:
      'توجد فترة توقف مفتوحة: {reason}. العودة المتوقعة: {date}.',
    srv_equipment_avail_awaitingReturnToService:
      'اكتمل الإصلاح لكن لا يزال يلزم قرار مخوَّل بالعودة إلى الخدمة.',
    srv_equipment_avail_maintenanceActive: 'الصيانة في حالة {status}: {title}.',
    srv_equipment_avail_maintenanceOverdue:
      'العمل الوقائي أو الفحص متأخر منذ {date}: {title}.',
    srv_equipment_avail_incidentOpen: 'لا يزال حادث بدرجة {severity} مفتوحًا: {description}',
    srv_equipment_avail_restrictionActive: 'قيد {kind}: {reason}',
    srv_equipment_avail_branchUnassigned: 'لا يوجد فرع مسؤول مسجّل.',
    srv_equipment_avail_workcellUnassigned: 'لا توجد خلية عمل مُسنَدة.',
    srv_equipment_avail_workcellInactive:
      'كل خلايا العمل المُسنَدة غير نشطة أو غير متاحة.',
    srv_equipment_avail_multipleWorkcells:
      'أُسنِدت أكثر من خلية عمل نشطة؛ مورد الإنتاج الحالي غير محدد.',
    srv_equipment_avail_calibrationUnassessed:
      'لم يُقيَّم مدى انطباق المعايرة على هذه المعدة.',
    srv_equipment_avail_calibrationMissing:
      'تتطلب هذه المعدة معايرة لكن لا يوجد سجل معايرة معتمد.',
    srv_equipment_avail_calibrationFailed:
      'أحدث نتيجة معايرة معتمدة هي {result}. المعدة مقيَّدة حتى إعادة المعايرة والمراجعة.',
    srv_equipment_avail_calibrationIncomplete:
      'أحدث سجل معايرة معتمد لا يحتوي على نتيجة ناجحة.',
    srv_equipment_avail_calibrationDueUnknown:
      'لا يوجد تاريخ استحقاق مسجّل للمعايرة المعتمدة؛ ولا يمكن إثبات الصلاحية.',
    srv_equipment_avail_calibrationExpired: 'انتهت المعايرة في {date}.',
    srv_equipment_avail_calibrationDueSoon: 'تستحق المعايرة في {date}.',
    srv_equipment_avail_calibrationReviewPending:
      'يوجد سجل معايرة أحدث بانتظار المراجعة؛ ويبقى السجل المعتمد أعلاه هو المرجع.',
    srv_equipment_avail_summaryNone:
      'لا يوجد قيد مانع مسجّل. هذه حالة إتاحة مستنتجة من البيانات وليست شهادة.',
    srv_equipment_avail_unknown_branch: 'الفرع المسؤول غير مُسنَد.',
    srv_equipment_avail_unknown_calibrationApplicability:
      'مدى انطباق المعايرة غير مُقيَّم.',
    srv_equipment_avail_unknown_calibrationRecord: 'لا يوجد سجل معايرة معتمد.',
    srv_equipment_avail_unknown_calibrationResult:
      'نتيجة المعايرة ليست نتيجة ناجحة.',
    srv_equipment_avail_unknown_calibrationDue: 'تاريخ استحقاق المعايرة غير معروف.',
    srv_equipment_avail_status_inprogress: 'قيد التنفيذ',
    srv_equipment_avail_status_blocked: 'متوقف',
    srv_equipment_avail_status_awaitingparts: 'بانتظار قطع الغيار',
    srv_equipment_avail_status_awaitingservice: 'بانتظار الخدمة',
    srv_equipment_avail_status_awaitingreturntoservice: 'بانتظار العودة إلى الخدمة',
    srv_equipment_avail_result_failed: 'غير ناجحة',
    srv_equipment_avail_result_outoftolerance: 'خارج التفاوت',
    srv_equipment_avail_severity_low: 'منخفضة',
    srv_equipment_avail_severity_medium: 'متوسطة',
    srv_equipment_avail_severity_high: 'عالية',
    srv_equipment_avail_severity_critical: 'حرجة',

    srv_execution_note_publishedScheduleOnly:
      'تُستخدم فقط تخصيصات الجدولة المنشورة الحالية.',
    srv_execution_note_materialTravelerNA:
      'بُعدا المواد وTraveler غير قابلين للتطبيق في مرحلة التحضير حتى تتوفر مصادرهما.',
    srv_execution_note_workbenchBounded:
      'تقتصر مساحة العمل على أول ١٠٠ مهمة مفتوحة أو قيد التنفيذ.',
    srv_execution_note_readinessPointInTime:
      'الجاهزية تقييم لحظي لسجلات المصدر المرجعية.',
    srv_execution_note_materialPlanning:
      'متطلبات المواد حقائق إنتاج وتخطيط؛ أما المخزون والدفعات والحجوزات والإصدارات فحقائق مخزون.',
    srv_execution_note_travelerUnavailable:
      'جاهزية تنفيذ Traveler غير متاحة حتى يوجد مصدر إصدار أو محاولة Traveler.',
    srv_execution_note_plannedNotActual:
      'قيم الجدولة المخططة ليست حقائق تنفيذ فعلية.',
    srv_execution_note_actualUsageInventory:
      'يُعرض الاستخدام الفعلي فقط عبر إصدارات وحركات المخزون المرجعية وسجلات العمليات.',
    srv_execution_note_countsFirst50:
      'تستند الأعداد إلى أول ٥٠ مهمة مفتوحة أو قيد التنفيذ.',
    srv_execution_note_blockersFacts:
      'الموانع حقائق حالية من نطاق المصدر، وليست إسقاطًا مخزّنًا.',
    srv_execution_note_noOee:
      'لا يُحتسب أي مؤشر OEE أو إنتاجية أو استغلال.',

    srv_analytics_note_warehouses:
      'كميات المخزون لكل صنف ولا تُجمَع أبدًا بين الوحدات؛ أعداد فقط.',
    srv_analytics_note_consumption:
      'صفوف الاستهلاك والهدر فقط، مجمّعة حسب الوحدة — ولا تُجمَع أبدًا بين الوحدات.',
    srv_analytics_note_financeSummary:
      'مبالغ الفواتير الصادرة ذمم مدينة وليست إيرادًا أو ربحًا؛ سلال لكل عملة دون تحويل.',
    srv_analytics_note_clinics:
      'الطلب المتكرر يعني أكثر من ملف واحد في النافذة. الحجم ليس رضا؛ ولا استنتاج لتسرّب العملاء؛ وبيانات كل عيادة لا تتجاوز غيرها.',
    srv_analytics_note_suppliers:
      'كميات فقط؛ بلا تقييم أداء؛ وبلا ادعاء تسليم في الموعد (لا تواريخ متعهد بها).',
    srv_analytics_note_suppliersBranch:
      'كميات فقط؛ بلا تقييم أداء؛ وبلا ادعاء تسليم في الموعد (لا تواريخ متعهد بها). النطاق مقيد بالفرع عبر ربط الطلب.',
  },
  de: {
    srv_inventory_note_derivedQuantities:
      'Bestand und verfügbare Menge werden aus gebuchten Bewegungen und aktiven Reservierungen abgeleitet; es wird kein gespeicherter Saldo angezeigt.',
    srv_inventory_note_legacyLotProvenance:
      'Ältere Bewegungen mit freiem Chargentext, aber ohne Chargenstamm, werden als Alt- oder unbekannte Herkunft ausgewiesen, nicht als bestätigte Charge.',
    srv_inventory_note_forwardTraceScope:
      'Die Vorwärtsverfolgung nutzt ausschließlich gebuchte Zugänge, Ausgaben, Rückgaben und ausdrückliche Produktionsreferenzen.',
    srv_inventory_note_reservationNotIssue:
      'Eine Reservierung belegt weder eine physische Ausgabe noch einen tatsächlichen Verbrauch.',
    srv_inventory_note_missingLinkUnknown:
      'Eine fehlende Verknüpfung wird als unbekannt gemeldet, nicht als Nachweis, dass Material ungenutzt blieb.',
    srv_inventory_note_onHandRemains:
      'Der physische Bestand verbleibt an einem oder mehreren Lagerorten.',
    srv_inventory_note_activeQualityHold:
      'Für die Charge besteht eine aktive Qualitätssperre; betroffene Reservierungen müssen erneut geprüft werden.',
    srv_inventory_note_backwardTraceScope:
      'Die Rückwärtsverfolgung zeigt die gebuchte Zugangsbewegung und die Chargenherkunft.',
    srv_inventory_note_lotFieldsSupplied:
      'Felder für Lieferanten- und Herstellercharge erscheinen nur, wenn sie erfasst wurden; das Produkt erzeugt sie nie selbst.',
    srv_inventory_note_supplierLotMissing: 'Lieferantencharge fehlt.',
    srv_inventory_note_manufacturerLotMissing: 'Herstellercharge fehlt.',
    srv_inventory_note_noReceiptMovement: 'Es ist keine Zugangsbewegung verknüpft.',
    srv_inventory_note_impactScope:
      'Die Bewertung stützt sich nur auf ausdrückliche Chargen- und Ausgabereferenzen; fehlende Verknüpfungen sind unbekannt, nicht unbetroffen.',
    srv_inventory_note_dispositionOutsideInventory:
      'Die Qualitätsentscheidung und Produktentscheidungen liegen außerhalb der Zuständigkeit des Lagers.',

    srv_equipment_note_availabilityDerived:
      'Die Verfügbarkeit wird aus erfasstem Status, Lebenszyklus, Stillstand, Wartung, freigegebener Kalibrierung, Einschränkungen und Workcell-Status abgeleitet. Sie ist keine Zertifizierung.',
    srv_equipment_note_usageNotRecorded:
      'Die tatsächliche Nutzung der Geräte wird nicht erfasst; Betriebsversuche (Phase 31) sind in diesem Stand nicht vorhanden.',
    srv_equipment_note_workcellAllocation:
      'Workcell-Zuordnungen aus Phase 30 sind Planungsfakten auf Workcell-Ebene, keine Gerätereservierungen oder tatsächliche Nutzung.',
    srv_equipment_note_noCapacity:
      'Kapazität und Auslastung werden nicht berechnet, weil weder eine freigegebene Kapazitätsquelle noch ein Nutzungsjournal existiert.',
    srv_equipment_note_noIntervals:
      'Wartungsintervalle erscheinen nur, wenn eine ausdrückliche Richtlinienquelle erfasst wurde; das Produkt erzeugt kein Intervall.',

    srv_ops_note_databaseApplied: '{applied} angewendet, {pending} ausstehend.',
    srv_ops_note_databaseUnreachable:
      'Die Datenbank ist nicht erreichbar; der Migrationsstand konnte nicht gelesen werden.',
    srv_ops_note_queues:
      'Live-Tiefen je Organisation. Outbox und Job-Runner arbeiten im Hintergrund; Dead-Letters erfordern eine Prüfung durch den Betrieb.',
    srv_ops_note_storage:
      'Live-Volumen aus den Metadaten gespeicherter Dateien gegenüber der konfigurierten Obergrenze ({files} Dateien).',
    srv_ops_note_backupVerification:
      'Es existiert noch kein Sicherungsmechanismus (Phase 509 NOT_STARTED). Prüfen Sie ihn mit einem isolierten Wiederherstellungstest auf einer Scratch-Datenbank — niemals gegen Dev/Prod — und dokumentieren Sie danach RPO/RTO samt Nachweis.',

    srv_onboarding_item_organization_profile: 'Organisationsprofil',
    srv_onboarding_item_organization_profile_description:
      'Organisationsprofil vervollständigen und aktivieren.',
    srv_onboarding_item_users: 'Benutzer',
    srv_onboarding_item_users_description:
      'Mindestens einen aktiven Benutzer zur Organisation hinzufügen.',
    srv_onboarding_item_roles: 'Rollen und Berechtigungen',
    srv_onboarding_item_roles_description:
      'Mindestens eine Rolle anlegen und ihr Berechtigungen zuweisen.',
    srv_onboarding_item_departments: 'Einheiten und Abteilungen',
    srv_onboarding_item_departments_description:
      'Mindestens eine organisatorische Einheit anlegen.',
    srv_onboarding_item_customers: 'Kunden',
    srv_onboarding_item_customers_description:
      'Mindestens einen aktiven Kunden oder eine Klinik erfassen.',
    srv_onboarding_item_workflows: 'Workflows',
    srv_onboarding_item_workflows_description:
      'Mindestens eine Version eines Workflows veröffentlichen.',
    srv_onboarding_item_first_order: 'Erster Fall',
    srv_onboarding_item_first_order_description: 'Den ersten Laborfall erfassen.',

    srv_automation_template_case_created_notify_name: 'Bei neuem Fall benachrichtigen',
    srv_automation_template_case_created_notify_description:
      'Wird ein Fall angelegt, wird die erfassende Person benachrichtigt, damit die Nachverfolgung sofort beginnt.',
    srv_automation_template_case_created_notify_safety:
      'Nur Benachrichtigung. Der Fall wird weder angenommen noch geplant oder geändert.',
    srv_automation_template_case_created_notify_category: 'Fallverwaltung',
    srv_automation_template_case_accepted_task_name: 'Angenommenen Fall nachverfolgen',
    srv_automation_template_case_accepted_task_description:
      'Wird ein Fall angenommen, entsteht eine Produktionsaufgabe zur Nachverfolgung.',
    srv_automation_template_case_accepted_task_safety:
      'Legt nur eine Aufgabe an. Der Produktionsstatus wird nicht geändert und keine Arbeit freigegeben.',
    srv_automation_template_case_accepted_task_category: 'Produktion',
    srv_automation_template_ncr_review_notify_name: 'Erinnerung an Qualitätsprüfung',
    srv_automation_template_ncr_review_notify_description:
      'Wird eine Nichtkonformität erfasst, wird die Qualitätsverantwortung zur Prüfung benachrichtigt.',
    srv_automation_template_ncr_review_notify_safety:
      'Nur Benachrichtigung. Die Nichtkonformität wird nicht geschlossen und keine Sperre aufgehoben.',
    srv_automation_template_ncr_review_notify_category: 'Qualitätsunterstützung',
    srv_automation_template_daily_reminder_name: 'Tägliche Erinnerung',
    srv_automation_template_daily_reminder_description:
      'Täglich um 09:00 UTC wird die verantwortliche Person erinnert, offene Arbeit zu prüfen.',
    srv_automation_template_daily_reminder_safety:
      'Nur Erinnerung. Ändern Sie den Zeitplan erst nach Bestätigung der Zeitzone der Organisation.',
    srv_automation_template_daily_reminder_category: 'Benachrichtigungen',

    srv_exceptions_detail_due: 'Fällig {date}',
    srv_exceptions_detail_waiting: 'Wartet seit {days} T.',
    srv_exceptions_detail_noOpenTasks: 'Keine offenen Aufgaben',
    srv_exceptions_detail_failedInspection: 'Prüfung fehlgeschlagen',
    srv_exceptions_detail_lowStock: 'Verfügbar: {qty} {unit} in {location}',
    srv_exceptions_detail_invoiceDue: 'Fällig {date} · {amount} {currency}',
    srv_exceptions_detail_failedDelivery: 'Zustellung fehlgeschlagen',
    srv_exceptions_detail_outForDelivery: '{method} · seit {days} T. unterwegs',
    srv_exceptions_detail_noComment: 'Kein Kommentar',
    srv_exceptions_detail_unusualConsumption: '7 T.: {recent} {unit} gegenüber Ø {avg}/Tag',
    srv_exceptions_detail_reworkSpike: '{count} Nacharbeit in 7 T.',
    srv_exceptions_detail_longTaskBlocked: 'Vor {days} T. gestartet · weiterhin blockiert',
    srv_exceptions_detail_longTaskInProgress: 'Vor {days} T. gestartet · weiterhin in Arbeit',

    srv_enterprise_note_workcellOperations:
      'Erfasste Vorgänge der letzten 30 Tage an verknüpften Geräten (max. 20 Verknüpfungen geprüft). Keine Verfügbarkeit, kein Versprechen.',
    srv_enterprise_note_locationMovements:
      'Alle Lagerbewegungen zu diesem Lagerort (jeder Typ).',
    srv_enterprise_note_financeGrouping:
      'Gruppiert nach bearbeitender Fallniederlassung und Rechnungswährung; Beträge werden nie umgerechnet oder zwischen Währungen vermischt. Nur erste Seite (100 Rechnungen).',
    srv_enterprise_note_caps:
      'Niederlassungen auf 10 begrenzt; Listen wie beschriftet auf 50/200 begrenzt. Keine Ziele, kein Ranking.',
    srv_enterprise_note_branchFinance:
      'Abgeleitet aus gestellten Rechnungszeilen; Zahlungen je Rechnung erfasst. Keine Ziele.',
    srv_enterprise_note_branchCapacity:
      'Zugeordnete Arbeit aus veröffentlichten Planversionen; nur aktive Workcells. Keine Kapazitätsziele.',
    srv_enterprise_label_unassigned: 'Nicht zugeordnet (Altbestand)',

    srv_equipment_avail_retired:
      'Dieses Gerät ist stillgelegt und keine zulässige Produktionsressource.',
    srv_equipment_avail_notCommissioned:
      'Für dieses Gerät ist keine abgeschlossene Inbetriebnahme erfasst.',
    srv_equipment_avail_outOfService: 'Das Gerät ist als außer Betrieb markiert.',
    srv_equipment_avail_outOfServiceReason: 'Das Gerät ist außer Betrieb: {reason}',
    srv_equipment_avail_downtimeOpen:
      'Ein offenes Stillstandsintervall ist erfasst: {reason}. Es ist keine erwartete Rückkehr erfasst.',
    srv_equipment_avail_downtimeOpenExpected:
      'Ein offenes Stillstandsintervall ist erfasst: {reason}. Erwartete Rückkehr: {date}.',
    srv_equipment_avail_awaitingReturnToService:
      'Die Reparatur ist abgeschlossen, aber eine befugte Freigabe zur Wiederinbetriebnahme fehlt noch.',
    srv_equipment_avail_maintenanceActive: 'Die Wartung ist {status}: {title}.',
    srv_equipment_avail_maintenanceOverdue:
      'Vorbeugende Arbeit bzw. Prüfung ist seit {date} überfällig: {title}.',
    srv_equipment_avail_incidentOpen:
      'Ein Vorfall der Schwere {severity} ist noch offen: {description}',
    srv_equipment_avail_restrictionActive: 'Einschränkung {kind}: {reason}',
    srv_equipment_avail_branchUnassigned: 'Es ist keine verantwortliche Niederlassung erfasst.',
    srv_equipment_avail_workcellUnassigned: 'Es ist keine Workcell zugeordnet.',
    srv_equipment_avail_workcellInactive:
      'Jede zugeordnete Workcell ist inaktiv oder nicht verfügbar.',
    srv_equipment_avail_multipleWorkcells:
      'Es sind mehrere aktive Workcells zugeordnet; die aktuelle Produktionsressource ist unklar.',
    srv_equipment_avail_calibrationUnassessed:
      'Die Kalibrierungspflicht wurde für dieses Gerät nicht bewertet.',
    srv_equipment_avail_calibrationMissing:
      'Dieses Gerät erfordert eine Kalibrierung, es existiert jedoch kein freigegebener Kalibrierdatensatz.',
    srv_equipment_avail_calibrationFailed:
      'Das letzte freigegebene Kalibrierergebnis ist {result}. Das Gerät ist bis zur Nachkalibrierung und Prüfung gesperrt.',
    srv_equipment_avail_calibrationIncomplete:
      'Der letzte freigegebene Kalibrierdatensatz enthält kein bestandenes Ergebnis.',
    srv_equipment_avail_calibrationDueUnknown:
      'Die freigegebene Kalibrierung hat kein erfasstes Fälligkeitsdatum; die Gültigkeit ist nicht belegbar.',
    srv_equipment_avail_calibrationExpired: 'Die Kalibrierung ist am {date} abgelaufen.',
    srv_equipment_avail_calibrationDueSoon: 'Die Kalibrierung ist am {date} fällig.',
    srv_equipment_avail_calibrationReviewPending:
      'Ein neuerer Kalibrierdatensatz wartet auf Prüfung; der freigegebene Datensatz oben bleibt maßgeblich.',
    srv_equipment_avail_summaryNone:
      'Es ist keine blockierende Einschränkung erfasst. Dies ist ein aus Daten abgeleiteter Verfügbarkeitsstatus, keine Zertifizierung.',
    srv_equipment_avail_unknown_branch: 'Die verantwortliche Niederlassung ist nicht zugeordnet.',
    srv_equipment_avail_unknown_calibrationApplicability:
      'Die Kalibrierungspflicht ist nicht bewertet.',
    srv_equipment_avail_unknown_calibrationRecord:
      'Kein freigegebener Kalibrierdatensatz.',
    srv_equipment_avail_unknown_calibrationResult:
      'Das Kalibrierergebnis ist kein bestandenes Ergebnis.',
    srv_equipment_avail_unknown_calibrationDue:
      'Das Fälligkeitsdatum der Kalibrierung ist unbekannt.',
    srv_equipment_avail_status_inprogress: 'in Arbeit',
    srv_equipment_avail_status_blocked: 'blockiert',
    srv_equipment_avail_status_awaitingparts: 'wartet auf Teile',
    srv_equipment_avail_status_awaitingservice: 'wartet auf Service',
    srv_equipment_avail_status_awaitingreturntoservice: 'wartet auf Wiederinbetriebnahme',
    srv_equipment_avail_result_failed: 'nicht bestanden',
    srv_equipment_avail_result_outoftolerance: 'außerhalb der Toleranz',
    srv_equipment_avail_severity_low: 'niedrig',
    srv_equipment_avail_severity_medium: 'mittel',
    srv_equipment_avail_severity_high: 'hoch',
    srv_equipment_avail_severity_critical: 'kritisch',

    srv_execution_note_publishedScheduleOnly:
      'Es werden nur aktuelle veröffentlichte Planzuordnungen verwendet.',
    srv_execution_note_materialTravelerNA:
      'Material- und Traveler-Dimensionen sind in der Vorbereitung nicht anwendbar, bis diese Quellen existieren.',
    srv_execution_note_workbenchBounded:
      'Die Werkbank ist auf die ersten 100 offenen bzw. laufenden Aufgaben begrenzt.',
    srv_execution_note_readinessPointInTime:
      'Die Bereitschaft ist eine Momentaufnahme der maßgeblichen Quelldatensätze.',
    srv_execution_note_materialPlanning:
      'Materialanforderungen sind Produktions- und Planungsfakten; Bestand, Chargen, Reservierungen und Ausgaben sind Lagerfakten.',
    srv_execution_note_travelerUnavailable:
      'Die Traveler-Ausführungsbereitschaft ist nicht verfügbar, bis eine Traveler-Freigabe- oder Versuchsquelle existiert.',
    srv_execution_note_plannedNotActual:
      'Geplante Zeitplanwerte sind keine tatsächlichen Ausführungsfakten.',
    srv_execution_note_actualUsageInventory:
      'Die tatsächliche Nutzung erscheint nur über maßgebliche Lagerausgaben und -bewegungen sowie Vorgangsdatensätze.',
    srv_execution_note_countsFirst50:
      'Die Zahlen beziehen sich auf die ersten 50 offenen bzw. laufenden Aufgaben.',
    srv_execution_note_blockersFacts:
      'Blocker sind aktuelle Fakten der Quelldomäne, keine zwischengespeicherte Projektion.',
    srv_execution_note_noOee:
      'Es wird keine OEE-, Durchsatz- oder Auslastungskennzahl berechnet.',

    srv_analytics_note_warehouses:
      'Bestandsmengen gelten je Artikel und werden nie über Einheiten summiert; nur Anzahlen.',
    srv_analytics_note_consumption:
      'Nur Verbrauchs- und Ausschusszeilen, nach Einheit gruppiert — nie über Einheiten summiert.',
    srv_analytics_note_financeSummary:
      'Beträge gestellter Rechnungen sind Forderungen, nie Umsatz oder Gewinn; Eimer je Währung, nie umgerechnet.',
    srv_analytics_note_clinics:
      'Wiederbestellung = mehr als ein Fall im Zeitfenster. Volumen ist keine Zufriedenheit; keine Abwanderungsprognose; Daten je Klinik bleiben getrennt.',
    srv_analytics_note_suppliers:
      'Nur Mengen; keine Leistungsbewertung; keine Pünktlichkeitsaussage (keine zugesagten Termine).',
    srv_analytics_note_suppliersBranch:
      'Nur Mengen; keine Leistungsbewertung; keine Pünktlichkeitsaussage (keine zugesagten Termine). Niederlassungsbezug über die Anforderungsverknüpfung.',
  },

  ru: {

    srv_inventory_note_derivedQuantities: 'Имеющиеся в наличии количества определяются на основе опубликованных перемещений и активных резервирований; сохраненный баланс не отображается.',

    srv_inventory_note_legacyLotProvenance: 'Исторические движения с лотом с произвольным текстом, но без мастера лота регистрируются как наследие/неизвестное происхождение, а не как проверенные записи лота.',

    srv_inventory_note_forwardTraceScope: 'Прямая трассировка использует только учтенные поступления, выпуски, возвраты и явные ссылки на производство.',

    srv_inventory_note_reservationNotIssue: 'Бронирование не является доказательством фактического выпуска или фактического потребления.',

    srv_inventory_note_missingLinkUnknown: 'Отсутствующее нисходящее звено неизвестно, но это не является доказательством того, что материал не использовался.',

    srv_inventory_note_onHandRemains: 'Физический запас остается в одном или нескольких местах.',

    srv_inventory_note_activeQualityHold: 'Лот находится на активной качественной фиксации; затронутые оговорки должны быть подтверждены повторно.',

    srv_inventory_note_backwardTraceScope: 'Обратная трассировка показывает записанное движение поступления и происхождение партии.',

    srv_inventory_note_lotFieldsSupplied: 'Поля партии поставщика и производителя отображаются только при поставке; продукт никогда их не генерирует.',

    srv_inventory_note_supplierLotMissing: 'Партия поставщика отсутствует.',

    srv_inventory_note_manufacturerLotMissing: 'Партия производителя отсутствует.',

    srv_inventory_note_noReceiptMovement: 'Никакое движение поступления не связано.',

    srv_inventory_note_impactScope: 'Влияние основано только на явных ссылках на лоты и выпуски; недостающие звенья неизвестны и не затронуты.',

    srv_inventory_note_dispositionOutsideInventory: 'Решение о качестве и выборе продукта остается за пределами полномочий, связанных с инвентаризацией.',

    srv_equipment_note_availabilityDerived: 'Доступность зависит от постоянного статуса, жизненного цикла, времени простоя, технического обслуживания, утвержденной калибровки, ограничений и состояния Workcell. Это не сертификация.',

    srv_equipment_note_usageNotRecorded: 'Фактическое использование оборудования не фиксируется; записи о попытках операции (этап 31) не существуют в этом выпуске.',

    srv_equipment_note_workcellAllocation: 'Распределение рабочих ячеек на этапе 30 — это факты планирования на уровне рабочих ячеек, а не резервирование оборудования или фактическое использование.',

    srv_equipment_note_noCapacity: 'Проценты мощности и использования не рассчитываются, поскольку не существует утвержденного источника мощности или журнала фактического использования.',

    srv_equipment_note_noIntervals: 'Интервалы обслуживания отображаются только в том случае, если был указан явный источник политики; продукт не генерирует интервал.',

    srv_ops_note_databaseApplied: '{applied} применено, {pending} находится на рассмотрении.',

    srv_ops_note_databaseUnreachable: 'База данных недоступна; Состояние миграции не удалось прочитать.',

    srv_ops_note_queues: 'Живая глубина каждой организации. Исходящие сообщения и исполнители заданий отправляются в фоновом режиме; недоставленные письма требуют проверки оператором.',

    srv_ops_note_storage: 'Живые байты из сохраненных метаданных файлов по сравнению с настроенным ограничением (файлы {files}).',

    srv_ops_note_backupVerification: 'Механизм резервного копирования пока не существует (фаза 509 NOT_STARTED). Проверьте с помощью изолированного теста восстановления на пустой базе данных (никогда не сравнивайте Dev/prod), а затем запишите RPO/RTO и доказательства.',

    srv_onboarding_item_organization_profile: 'Профиль организации',

    srv_onboarding_item_organization_profile_description: 'Заполните и активируйте профиль организации.',

    srv_onboarding_item_users: 'Пользователи',

    srv_onboarding_item_users_description: 'Добавьте в организацию хотя бы одного активного пользователя.',

    srv_onboarding_item_roles: 'Роли и разрешения',

    srv_onboarding_item_roles_description: 'Определите хотя бы одну роль и назначьте ей разрешения.',

    srv_onboarding_item_departments: 'Подразделения и отделы',

    srv_onboarding_item_departments_description: 'Определите хотя бы одно организационное подразделение.',

    srv_onboarding_item_customers: 'Клиенты',

    srv_onboarding_item_customers_description: 'Зарегистрируйте хотя бы одного активного клиента или клинику.',

    srv_onboarding_item_workflows: 'Рабочие процессы',

    srv_onboarding_item_workflows_description: 'Опубликуйте хотя бы одну версию рабочего процесса.',

    srv_onboarding_item_first_order: 'Первый случай',

    srv_onboarding_item_first_order_description: 'Запишите первый лабораторный случай.',

    srv_automation_template_case_created_notify_name: 'Уведомить о новом случае',

    srv_automation_template_case_created_notify_description: 'При создании обращения уведомите об этом лицо, зарегистрировавшее его, чтобы немедленно началось дальнейшее рассмотрение.',

    srv_automation_template_case_created_notify_safety: 'Только уведомление. Он не принимает, не планирует и не изменяет дело.',

    srv_automation_template_case_created_notify_category: 'Ведение дел',

    srv_automation_template_case_accepted_task_name: 'Продолжение принятого дела',

    srv_automation_template_case_accepted_task_description: 'Когда обращение принято, создайте для него производственную задачу по контролю.',

    srv_automation_template_case_accepted_task_safety: 'Создает только задачу. Он никогда не меняет статус производства и не утверждает работы.',

    srv_automation_template_case_accepted_task_category: 'Производство',

    srv_automation_template_ncr_review_notify_name: 'Напоминание о проверке качества',

    srv_automation_template_ncr_review_notify_description: 'При возникновении несоответствия уведомите ответственного за качество о необходимости его рассмотрения.',

    srv_automation_template_ncr_review_notify_safety: 'Только уведомление. Он никогда не закрывает НКР и не снимает удержание.',

    srv_automation_template_ncr_review_notify_category: 'Качественная поддержка',

    srv_automation_template_daily_reminder_name: 'Напоминание о ежедневном обзоре',

    srv_automation_template_daily_reminder_description: 'Каждый день в 09:00 UTC уведомляйте владельца автоматизации о необходимости проверки открытых работ.',

    srv_automation_template_daily_reminder_safety: 'Только напоминание. Меняйте расписание только после подтверждения часового пояса организации.',

    srv_automation_template_daily_reminder_category: 'Уведомления',

    srv_exceptions_detail_due: 'Due {date}',

    srv_exceptions_detail_waiting: 'Waiting {days}d',

    srv_exceptions_detail_noOpenTasks: 'Нет открытых задач',

    srv_exceptions_detail_failedInspection: 'Неудачная проверка',

    srv_exceptions_detail_lowStock: 'В наличии: {qty} {unit} в {location}',

    srv_exceptions_detail_invoiceDue: 'Due {date} · {amount} {currency}',

    srv_exceptions_detail_failedDelivery: 'Неудачная доставка',

    srv_exceptions_detail_outForDelivery: '{method} · out {days}d',

    srv_exceptions_detail_noComment: 'Без комментариев',

    srv_exceptions_detail_unusualConsumption: '7 дней: {recent} {unit} vs avg {avg}/d',

    srv_exceptions_detail_reworkSpike: 'Переработка {count} в 7d',

    srv_exceptions_detail_longTaskBlocked: 'Началось {days}d назад · все еще заблокировано',

    srv_exceptions_detail_longTaskInProgress: 'Начато {days}d назад · еще в процессе',

    srv_enterprise_note_workcellOperations: 'Записанные операции на связанном оборудовании за последние 30 дней (сканировано не более 20 ссылок). Ни наличие, ни обещание.',

    srv_enterprise_note_locationMovements: 'Ряды движения за все время, касающиеся этого места (любого типа).',

    srv_enterprise_note_financeGrouping: 'Сгруппировано по филиалу обработки обращения и валюте счета; суммы никогда не конвертируются и не смешиваются в разных валютах. Только первая страница (100 счетов).',

    srv_enterprise_note_caps: 'Количество ветвей ограничено 10; списки ограничены 50/200, как указано. Никаких целей, никаких рейтингов.',

    srv_enterprise_note_branchFinance: 'Получено из строк выставленных счетов-фактур; платежи фиксируются по счету-фактуре. Никаких целей.',

    srv_enterprise_note_branchCapacity: 'Выделенная работа из опубликованных версий расписания; активны только рабочие ячейки. Нет целевых показателей мощности.',

    srv_enterprise_label_unassigned: 'Не назначено (устаревшая область действия)',

    srv_equipment_avail_retired: 'Это оборудование выведено из эксплуатации и не является подходящим производственным ресурсом.',

    srv_equipment_avail_notCommissioned: 'Завершения ввода в эксплуатацию данного оборудования не зарегистрировано.',

    srv_equipment_avail_outOfService: 'Оборудование имеет маркировку «Выведено из эксплуатации».',

    srv_equipment_avail_outOfServiceReason: 'The equipment is out of service: {reason}',

    srv_equipment_avail_downtimeOpen: 'An open downtime interval is recorded: {reason}. No expected return time is recorded.',

    srv_equipment_avail_downtimeOpenExpected: 'An open downtime interval is recorded: {reason}. Expected back: {date}.',

    srv_equipment_avail_awaitingReturnToService: 'Ремонтные работы завершены, но по-прежнему требуется авторизованное решение о возврате в эксплуатацию.',

    srv_equipment_avail_maintenanceActive: 'Техническое обслуживание: {status}: {title}.',

    srv_equipment_avail_maintenanceOverdue: 'Preventive/inspection work is overdue since {date}: {title}.',

    srv_equipment_avail_incidentOpen: 'Инцидент {severity} все еще открыт: {description}',

    srv_equipment_avail_restrictionActive: 'Ограничение {kind}: {reason}',

    srv_equipment_avail_branchUnassigned: 'Ответственное подразделение не зарегистрировано.',

    srv_equipment_avail_workcellUnassigned: 'Никакая рабочая ячейка не назначена.',

    srv_equipment_avail_workcellInactive: 'Каждая назначенная рабочая ячейка неактивна или недоступна.',

    srv_equipment_avail_multipleWorkcells: 'Назначено более одной активной рабочей ячейки; текущий производственный ресурс неоднозначен.',

    srv_equipment_avail_calibrationUnassessed: 'Применимость калибровки для этого оборудования не оценивалась.',

    srv_equipment_avail_calibrationMissing: 'Это оборудование требует калибровки, но утвержденной записи о калибровке не существует.',

    srv_equipment_avail_calibrationFailed: 'Последний утвержденный результат калибровки: {result}. Использование оборудования ограничено до повторной калибровки и проверки.',

    srv_equipment_avail_calibrationIncomplete: 'Последняя утвержденная запись о калибровке не содержит удовлетворительного результата.',

    srv_equipment_avail_calibrationDueUnknown: 'Утвержденная калибровка не имеет установленного срока выполнения; достоверность не может быть установлена.',

    srv_equipment_avail_calibrationExpired: 'Срок действия калибровки истек {date}.',

    srv_equipment_avail_calibrationDueSoon: 'Калибровка должна состояться {date}.',

    srv_equipment_avail_calibrationReviewPending: 'Новая запись о калибровке ожидает рассмотрения; утвержденная запись, приведенная выше, остается авторитетной.',

    srv_equipment_avail_summaryNone: 'Ограничения по блокировке не зафиксировано. Это состояние доступности на основе данных, а не сертификация.',

    srv_equipment_avail_unknown_branch: 'Ответственное подразделение не назначено.',

    srv_equipment_avail_unknown_calibrationApplicability: 'Применимость калибровки не оценивается.',

    srv_equipment_avail_unknown_calibrationRecord: 'Нет утвержденной записи о калибровке.',

    srv_equipment_avail_unknown_calibrationResult: 'Результат калибровки не является проходным.',

    srv_equipment_avail_unknown_calibrationDue: 'Срок калибровки неизвестен.',

    srv_equipment_avail_status_inprogress: 'В процессе',

    srv_equipment_avail_status_blocked: 'Заблокировано',

    srv_equipment_avail_status_awaitingparts: 'Ожидание запчастей',

    srv_equipment_avail_status_awaitingservice: 'Ожидание обслуживания',

    srv_equipment_avail_status_awaitingreturntoservice: 'Ожидаем возвращения в строй',

    srv_equipment_avail_result_failed: 'Не удалось',

    srv_equipment_avail_result_outoftolerance: 'Вне толерантности',

    srv_equipment_avail_severity_low: 'низкий',

    srv_equipment_avail_severity_medium: 'средний',

    srv_equipment_avail_severity_high: 'высокий',

    srv_equipment_avail_severity_critical: 'критический',

    srv_execution_note_publishedScheduleOnly: 'Используются только текущие опубликованные распределения расписаний.',

    srv_execution_note_materialTravelerNA: 'Измерения «Материал» и «Путешествие» не подлежат подготовке, пока не появятся эти источники.',

    srv_execution_note_workbenchBounded: 'Workbench ограничен первыми 100 открытыми/выполняемыми задачами.',

    srv_execution_note_readinessPointInTime: 'Готовность — это оценка авторитетных исходных записей на определенный момент времени.',

    srv_execution_note_materialPlanning: 'Потребности в материалах — это факты производства/планирования; запасы, лоты, резервации и выпуски являются фактами инвентаризации.',

    srv_execution_note_travelerUnavailable: 'Готовность к выполнению Traveler недоступна до тех пор, пока не существует источник релиза/попытки Traveler.',

    srv_execution_note_plannedNotActual: 'Запланированные значения расписания не являются фактическими фактами выполнения.',

    srv_execution_note_actualUsageInventory: 'Фактическое использование показано только посредством достоверных инвентарных записей/перемещений и записей об операциях.',

    srv_execution_note_countsFirst50: 'Подсчеты основаны на первых 50 открытых/выполняющихся задачах.',

    srv_execution_note_blockersFacts: 'Блокировщики — это текущие факты исходного домена, а не кэшированные проекции.',

    srv_execution_note_noOee: 'Никакие показатели OEE, пропускной способности или использования не рассчитываются.',

    srv_analytics_note_warehouses: 'Количество в наличии указано для каждой позиции и никогда не суммируется по единицам; учитывается только.',

    srv_analytics_note_consumption: 'Только строки «Потребление+Отходы», сгруппированные по единицам измерения — никогда не суммируются по единицам.',

    srv_analytics_note_financeSummary: 'Суммы выставленных счетов являются дебиторской задолженностью, а не выручкой или прибылью; корзины по валюте, никогда не конвертировались.',

    srv_analytics_note_clinics: 'Повторить заказ = >1 случай в окне. Объем — это не удовлетворение; нет вывода об оттоке; данные по клиникам никогда не пересекают клиники.',

    srv_analytics_note_suppliers: 'Только количества; нет рейтингов производительности; никаких претензий по срокам (без обещанных дат).',

    srv_analytics_note_suppliersBranch: 'Только количества; нет рейтингов производительности; никаких претензий по срокам (без обещанных дат). Область действия ветки через привязку запроса.',

  },
} as const;
