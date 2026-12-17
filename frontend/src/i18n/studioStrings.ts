// Digital Studio copy that the API cannot localize for us.
//
// Design-handoff preflight checks arrive as stable machine codes
// (`case-accepted`, `asset-available`, …) with an English detail sentence.
// The UI maps the code through this dictionary (and falls back to the shared
// audit label map for unknown codes) so a Persian surface never shows
// `case-accepted:` again. Comparison copy covers the "not comparable" state
// used when a sampled distance is physically impossible for the loaded mesh.
export const studioStrings = {
  fa: {
    studioHcCaseAccepted: 'پذیرش پرونده',
    studioHcAssetAvailable: 'موجود بودن فایل',
    studioHcAssetLinked: 'اتصال فایل به پرونده',
    studioHcVersionExact: 'نسخهٔ دقیق ذخیره‌شده',
    studioHcOrgWritable: 'قابلیت نوشتن سازمان',
    studioHcNoDuplicate: 'بدون تحویل تکراری',
    studioHcTaskReady: 'آماده بودن وظیفهٔ دریافت',
    studioHcFailed: 'این بررسی باید پیش از ایجاد تحویل موفق شود.',
    studioScaleUnavailable: 'ابعاد پس از بارگذاری مش نمایش داده می‌شود.',
    studioViewportHint: 'نمای سه‌بعدی. بزرگ‌نمایی با چرخ ماوس فقط هنگام فعال بودن نما کار می‌کند؛ برای رهاسازی کلید Escape را بزنید.',
    mcNotComparable: 'قابل مقایسه نیست',
    mcNotComparableHint:
      'فاصلهٔ گزارش‌شده بسیار بیرون از محدودهٔ مش بارگذاری‌شده است و نمایش داده نمی‌شود؛ واحدها را بررسی و مقایسه را دوباره اجرا کنید.',
  },
  en: {
    studioHcCaseAccepted: 'Case accepted',
    studioHcAssetAvailable: 'Asset available',
    studioHcAssetLinked: 'Asset linked to case',
    studioHcVersionExact: 'Exact stored version',
    studioHcOrgWritable: 'Organization writable',
    studioHcNoDuplicate: 'No duplicate handoff',
    studioHcTaskReady: 'Receiving task ready',
    studioHcFailed: 'This check must pass before the handoff can be created.',
    studioScaleUnavailable: 'Dimensions appear once the mesh is loaded.',
    studioViewportHint: '3D viewport. Wheel zoom works while it is focused; press Escape to release it.',
    mcNotComparable: 'Not comparable',
    mcNotComparableHint:
      'The reported distance is far outside the loaded mesh bounds, so it is not shown. Re-check the unit context and run the comparison again.',
  },
  ar: {
    studioHcCaseAccepted: 'قبول الحالة',
    studioHcAssetAvailable: 'توفر الملف',
    studioHcAssetLinked: 'ربط الملف بالحالة',
    studioHcVersionExact: 'النسخة المخزنة الدقيقة',
    studioHcOrgWritable: 'إمكانية الكتابة في المؤسسة',
    studioHcNoDuplicate: 'لا تسليم مكرر',
    studioHcTaskReady: 'مهمة الاستلام جاهزة',
    studioHcFailed: 'يجب أن تنجح هذه المراجعة قبل إنشاء التسليم.',
    studioScaleUnavailable: 'تتوفر الأبعاد بعد تحميل الشبكة.',
    studioViewportHint: 'منظر ثلاثي الأبعاد. يعمل تكبير عجلة الفأرة أثناء تركيزه؛ اضغط Escape لتحريره.',
    mcNotComparable: 'غير قابل للمقارنة',
    mcNotComparableHint:
      'المسافة المبلّغ عنها تتجاوز حدود الشبكة المحمّلة بكثير، لذا لا تُعرض. راجع وحدة القياس ثم أعد المقارنة.',
  },
  de: {
    studioHcCaseAccepted: 'Fall angenommen',
    studioHcAssetAvailable: 'Datei verfügbar',
    studioHcAssetLinked: 'Datei mit Fall verknüpft',
    studioHcVersionExact: 'Exakte gespeicherte Version',
    studioHcOrgWritable: 'Organisation schreibbar',
    studioHcNoDuplicate: 'Keine doppelte Übergabe',
    studioHcTaskReady: 'Empfangende Aufgabe bereit',
    studioHcFailed: 'Diese Prüfung muss bestanden sein, bevor die Übergabe erstellt werden kann.',
    studioScaleUnavailable: 'Abmessungen erscheinen, sobald das Mesh geladen ist.',
    studioViewportHint: '3D-Ansicht. Mausrad-Zoom wirkt nur bei Fokus; Escape gibt die Steuerung frei.',
    mcNotComparable: 'Nicht vergleichbar',
    mcNotComparableHint:
      'Der gemeldete Abstand liegt weit außerhalb der geladenen Mesh-Grenzen und wird deshalb nicht angezeigt. Einheitenkontext prüfen und Vergleich erneut ausführen.',
  },
  ru: {
    studioHcCaseAccepted: 'Дело принято',
    studioHcAssetAvailable: 'Доступный актив',
    studioHcAssetLinked: 'Актив связан с делом',
    studioHcVersionExact: 'Точная сохраненная версия',
    studioHcOrgWritable: 'Организация с возможностью записи',
    studioHcNoDuplicate: 'Никакой дублирующей передачи',
    studioHcTaskReady: 'Получение готовой задачи',
    studioHcFailed: 'Эта проверка должна пройти перед тем, как можно будет создать передачу обслуживания.',
    studioScaleUnavailable: 'Размеры появляются после загрузки сетки.',
    studioViewportHint: '3D-окно просмотра. Колесный зум работает, пока он сфокусирован; нажмите Escape, чтобы освободить его.',
    mcNotComparable: 'Несопоставимо',
    mcNotComparableHint: 'Заявленное расстояние находится далеко за пределами границ загруженной сетки, поэтому оно не отображается. Перепроверьте контекст устройства и снова запустите сравнение.',
  },
} as const;
