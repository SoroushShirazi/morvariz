// MP05 product learning — localized teaching content + low-stakes progress.
// The authoritative workforce records (courses, enrollments, assessments,
// authorizations, revision-specific acknowledgments) live server-side
// (workforce API); this module covers the product-learning layer: journeys
// composed of lessons that teach REAL routes and workflows. Lesson bodies,
// steps, mistakes, warnings and exercises are authored per locale
// (fa primary) and selected by the active language at render time — the
// `LText`/`LList` types force every locale to be present, so no language
// ever falls back to another language's prose. Progress (lesson completions
// pinned to content version) is a user-scoped device pref — low-stakes by
// design; formal qualification stays in the workforce API.
import type { Lang } from '../i18n/strings';
import { readPref, writePref } from '../theme/prefs';
import { EXTRA_JOURNEYS, EXTRA_LESSONS } from './academyLearnExtra';

export const LEARN_CONTENT_VERSION = 2;

/** One localized string — every supported language, no fallback prose. */
export type LText = Record<Lang, string>;
/** One localized list — every supported language, same positions. */
export type LList = Record<Lang, string[]>;

const T = (fa: string, en: string, ar: string, de: string, ru: string): LText => ({ fa, en, ar, de, ru });
const LL = (fa: string[], en: string[], ar: string[], de: string[], ru: string[]): LList => ({ fa, en, ar, de, ru });

export type ExerciseDef =
  | { kind: 'visit'; route: string; verifyLabel: LText }
  | { kind: 'check'; question: LText; options: Record<Lang, string[]>; answer: number; explanation: LText };

export interface LessonDef {
  id: string;
  journeyId: string;
  titleKey: string;
  objectiveKey: string;
  body: LList;
  steps: LList;
  mistakes: LList;
  warning?: LText;
  exercise?: ExerciseDef;
}

export interface JourneyDef {
  id: string;
  titleKey: string;
  descKey: string;
  categoryKey: string;
  /** Permission required to see/use; absent = all members. */
  need?: string;
  lessonIds: string[];
}

const L = (id: string, journeyId: string, titleKey: string, objectiveKey: string, body: LList, steps: LList, mistakes: LList, extra?: { warning?: LText; exercise?: ExerciseDef }): LessonDef => ({
  id, journeyId, titleKey, objectiveKey, body, steps, mistakes, ...extra,
});

export const LESSONS: LessonDef[] = [
  L('welcome-tour', 'start', 'lnWelcome', 'loWelcome',
    LL(
      ['آکادمی خودِ نرم‌افزار را آموزش می‌دهد: کارها کجا زندگی می‌کنند، نقش شما دقیقاً به چه چیز دسترسی دارد، و هر رکورد را باید از چه مسیری باز کرد.',
       'این درس اول با یک تور کوتاه تمام می‌شود. تور فقط بین صفحه‌هایی می‌چرخد که همین حالا هم اجازه باز کردنشان را دارید؛ هر قدم، آدرس واقعی صفحه را بررسی می‌کند.'],
      ['The academy teaches the application itself: where work lives, exactly what your role may access, and which route opens each record.',
       'This first lesson ends with a short guided tour. The tour only moves between pages you may already open; every step checks the real page address.'],
      ['تُعلّم الأكاديمية التطبيق نفسه: أين يوجد العمل، وما الذي يتيحه دورك بالضبط، وأي مسار يفتح كل سجل.',
       'ينتهي هذا الدرس الأول بجولة قصيرة. تتنقل الجولة فقط بين صفحات يمكنك فتحها أصلاً؛ كل خطوة تتحقق من عنوان الصفحة الحقيقي.'],
      ['Die Akademie erklärt die Anwendung selbst: wo Arbeit liegt, worauf Ihre Rolle genau zugreifen darf und welche Route jeden Datensatz öffnet.',
       'Diese erste Lektion endet mit einer kurzen Tour. Die Tour bewegt sich nur zwischen Seiten, die Sie bereits öffnen dürfen; jeder Schritt prüft die echte Seitenadresse.'],
      ['Академия учит само приложение: где находится работа, к чему именно ваша роль может получить доступ и какой маршрут открывает каждую запись.',
       'Этот первый урок заканчивается короткой экскурсией. Тур перемещается только между страницами, которые вы, возможно, уже открыли; на каждом шагу проверяется реальный адрес страницы.']
    ),
    LL(
      ['همین‌جا در زبانه آموزش هستید — همین نقطه شروع است.', 'دکمه شروع تور را بزنید و قدم‌ها را دنبال کنید.', 'در هر توقف، آدرس صفحه را ببینید؛ تور فقط وقتی جلو می‌رود که مسیر درست باشد.'],
      ['You are already in the Learn tab — that is the starting point.', 'Press Start tour and follow the steps.', 'At each stop, look at the page address; the tour only advances on the correct route.'],
      ['أنت في تب التعلم أصلاً — وهذه هي نقطة البداية.', 'اضغط بدء الجولة واتبع الخطوات.', 'في كل محطة انظر إلى عنوان الصفحة؛ لا تتقدم الجولة إلا على المسار الصحيح.'],
      ['Sie sind bereits im Lern-Tab — das ist der Startpunkt.', 'Drücken Sie Tour starten und folgen Sie den Schritten.', 'Achten Sie an jeder Station auf die Seitenadresse; die Tour geht nur auf der richtigen Route weiter.'],
      ['Вы уже находитесь на вкладке «Обучение» — это отправная точка.',
       'Нажмите «Начать тур» и следуйте инструкциям.',
       'На каждой остановке смотрите адрес страницы; тур продвигается только по правильному маршруту.']
    ),
    LL(
      ['رد کردن تور به معنی گذراندن آن نیست — فقط بازدیدهای واقعی ثبت می‌شوند.'],
      ['Skipping the tour does not complete it — only real visits count.'],
      ['تخطي الجولة لا يعني إتمامها — تُحتسب الزيارات الحقيقية فقط.'],
      ['Das Überspringen schließt die Tour nicht ab — nur echte Besuche zählen.'],
      ['Пропуск тура не завершает его — учитываются только реальные посещения.']
    ),
    { exercise: { kind: 'visit', route: '/academy', verifyLabel: T('رفتن به خانه آکادمی', 'Go to the academy home', 'الذهاب إلى صفحة الأكاديمية', 'Zur Akademie-Startseite', 'Идите в академию домой') } }),
  L('your-queue', 'start', 'lnQueue', 'loQueue',
    LL(
      ['صف کار مرکز عملیات است: پرونده‌ها بر اساس موعد، و وظایف بر اساس مسئول. فیلترها جزئی از آدرس صفحه‌اند؛ پس یک نمای فیلترشده را می‌شود ذخیره و به اشتراک گذاشت.',
       'عددهای قرمز، جمع واقعی سرور برای همان فیلترند — نه قضاوت درباره شما.'],
      ['The work queue is the operations center: cases by due date, tasks by assignee. Filters are part of the page address, so a filtered view can be saved and shared.',
       'Red numbers are real server totals for that filter — not a judgment about you.'],
      ['قائمة العمل هي مركز العمليات: الحالات حسب الاستحقاق، والمهام حسب المسؤول. المرشحات جزء من عنوان الصفحة، لذا يمكن حفظ العرض المصفى ومشاركته.',
       'الأرقام الحمراء هي إجماليات حقيقية من الخادم لذلك المرشح — وليست حكماً عليك.'],
      ['Die Arbeitsliste ist die Betriebszentrale: Fälle nach Fälligkeit, Aufgaben nach Verantwortlichem. Filter sind Teil der Seitenadresse, daher lässt sich eine gefilterte Ansicht speichern und teilen.',
       'Rote Zahlen sind echte Server-Summen für diesen Filter — kein Urteil über Sie.'],
      ['Очередь работ — это операционный центр: дела по срокам, задачи по исполнителям. Фильтры являются частью адреса страницы, поэтому отфильтрованное представление можно сохранить и поделиться им.',
       'Красные цифры — это реальные общие показатели сервера для этого фильтра, а не суждение о вас.']
    ),
    LL(
      ['از نوبار، صف کار را باز کنید.', 'فیلتر موعد را امتحان کنید: معوق، بعد این هفته.', 'به نمای وظایف بروید و بر اساس مسئول فیلتر کنید.'],
      ['Open the work queue from the sidebar.', 'Try the due filter: overdue, then this week.', 'Switch to the tasks view and filter by assignee.'],
      ['افتح قائمة العمل من الشريط الجانبي.', 'جرّب مرشح الاستحقاق: المتأخر، ثم هذا الأسبوع.', 'انتقل إلى عرض المهام ورشّح حسب المسؤول.'],
      ['Öffnen Sie die Arbeitsliste über die Seitenleiste.', 'Probieren Sie den Fälligkeitsfilter: überfällig, dann diese Woche.', 'Wechseln Sie zur Aufgabenansicht und filtern Sie nach Verantwortlichem.'],
      ['Откройте очередь работ на боковой панели.',
       'Попробуйте фильтр «Должность»: просрочено, затем на этой неделе.',
       'Переключитесь на просмотр задач и отфильтруйте их по исполнителю.']
    ),
    LL(
      ['عدد قرمز، جمع سرور برای فیلتر فعلی است؛ نمره شخصی نیست.'],
      ['A red count is a server total for the current filter, not a personal score.'],
      ['الرقم الأحمر إجمالي من الخادم للمرشح الحالي، وليس درجة شخصية.'],
      ['Eine rote Zahl ist eine Server-Summe für den aktuellen Filter, keine persönliche Note.'],
      ['Красный счетчик — это общее количество серверов для текущего фильтра, а не личный счет.']
    )),
  L('command-center', 'start', 'lnPalette', 'loPalette',
    LL(
      ['مرکز فرمان (Ctrl+K) در ماژول‌ها و رکوردهای مجاز جستجو می‌کند. شناسه دقیق همیشه بر نتیجه جزئی مقدم است؛ منابعی که خطا بدهند پنهان نمی‌شوند، بلکه ناقص اعلام می‌شوند.',
       'پالت هیچ عملیات تجاری انجام نمی‌دهد؛ فرمان‌ها فقط صفحه واقعی را باز می‌کنند و همان صفحه قوانین خودش را اجرا می‌کند.'],
      ['The command center (Ctrl+K) searches permitted modules and records. Exact identifiers always outrank partial matches; sources that fail are disclosed as partial, never hidden.',
       'The palette performs no business operation; commands only open the real page, which enforces its own rules.'],
      ['يبحث مركز الأوامر (Ctrl+K) في الوحدات والسجلات المسموحة. المعرفات الدقيقة تتفوق دائماً على النتائج الجزئية؛ والمصادر الفاشلة تُعلن ناقصة ولا تُخفى.',
       'لا تنفذ اللوحة أي عملية تجارية؛ الأوامر تفتح الصفحة الحقيقية فقط، وهي تطبق قواعدها الخاصة.'],
      ['Das Befehlszentrum (Strg+K) durchsucht erlaubte Module und Datensätze. Exakte Kennungen schlagen immer Teiltreffer; fehlschlagende Quellen werden als unvollständig offengelegt, nie versteckt.',
       'Die Palette führt keine Geschäftsoperation aus; Befehle öffnen nur die echte Seite, die ihre eigenen Regeln durchsetzt.'],
      ['Командный центр (Ctrl+K) ищет разрешенные модули и записи. Точные идентификаторы всегда превосходят частичные совпадения; неудачные источники раскрываются как частичные и никогда не скрываются.',
       'Палитра не выполняет никаких деловых операций; команды открывают только реальную страницу, которая применяет свои собственные правила.']
    ),
    LL(
      ['از هر جای فضای کاری Ctrl+K را بزنید.', 'نام یک ماژول را بنویسید و نتیجه دقیق را ببینید.', 'با Escape ببندید — تمرکز به همان‌جایی برمی‌گردد که بودید.'],
      ['Press Ctrl+K from anywhere in the workspace.', 'Type a module name and confirm the exact match.', 'Close with Escape — focus returns to where you were.'],
      ['اضغط Ctrl+K من أي مكان في مساحة العمل.', 'اكتب اسم وحدة وتأكد من النتيجة الدقيقة.', 'أغلق بـ Escape — يعود التركيز إلى حيث كنت.'],
      ['Drücken Sie Strg+K überall im Arbeitsbereich.', 'Geben Sie einen Modulnamen ein und prüfen Sie den exakten Treffer.', 'Schließen Sie mit Escape — der Fokus kehrt zurück, wo Sie waren.'],
      ['Нажмите Ctrl+K в любом месте рабочей области.',
       'Введите имя модуля и подтвердите точное совпадение.',
       'Закройте с помощью Escape — фокус возвращается туда, где вы были.']
    ),
    LL(
      ['پالت رکوردی را اجرا یا تغییر نمی‌دهد؛ فقط صفحه واقعی را باز می‌کند.'],
      ['The palette never executes or mutates a record; it only opens the real page.'],
      ['لا تنفذ اللوحة أي سجل ولا تغيّره؛ بل تفتح الصفحة الحقيقية فقط.'],
      ['Die Palette führt keinen Datensatz aus und ändert ihn nicht; sie öffnet nur die echte Seite.'],
      ['Палитра никогда не выполняет и не изменяет запись; он открывает только реальную страницу.']
    ),
    { exercise: { kind: 'check', question: T('کلید میانبر مرکز فرمان کدام است؟', 'Which shortcut opens the command center?', 'ما اختصار مركز الأوامر؟', 'Welche Tastenkombination öffnet das Befehlszentrum?', 'Какой ярлык открывает командный центр?'), options: { fa: ['Ctrl+K', 'Ctrl+S', 'Alt+F4'], en: ['Ctrl+K', 'Ctrl+S', 'Alt+F4'], ar: ['Ctrl+K', 'Ctrl+S', 'Alt+F4'], de: ['Strg+K', 'Strg+S', 'Alt+F4'], ru: ['Ctrl+К', 'Ctrl+S', 'Альт+Ф4'] }, answer: 0, explanation: T('Ctrl+K پالت را همه‌جا باز می‌کند؛ Escape می‌بندد.', 'Ctrl+K opens the palette everywhere; Escape closes it.', 'يفتح Ctrl+K اللوحة في كل مكان؛ ويغلقها Escape.', 'Strg+K öffnet die Palette überall; Escape schließt sie.', 'Ctrl+K открывает палитру везде; Escape закрывает его.') } }),
  L('case-lifecycle', 'cases', 'lnLifecycle', 'loLifecycle',
    LL(
      ['هر پرونده از ثبت تا تولید و تحویل یک چرخه دارد. وضعیت، تنها مرجع حقیقت است؛ صفحه جزئیات پرونده تاریخچه، فایل‌ها، وظایف و رکوردهای کیفیت همان پرونده را نشان می‌دهد.',
       'برای گشتن بین بخش‌های پرونده از دکمه عقب مرورگر استفاده نکنید؛ زبانه‌های همان صفحه مسیر درست‌اند.'],
      ['Every case runs a lifecycle from intake through production to delivery. Status is the single source of truth; the case detail page shows history, files, tasks and quality records for that case only.',
       'Do not use the browser back button to move between case sections; that page’s own tabs are the correct path.'],
      ['تمر كل حالة بدورة حياة من الاستلام حتى الإنتاج والتسليم. الحالة هي المرجع الوحيد للحقيقة؛ صفحة تفاصيل الحالة تعرض السجل والملفات والمهام وسجلات الجودة لتلك الحالة فقط.',
       'لا تستخدم زر الرجوع في المتصفح للتنقل بين أقسام الحالة؛ تبويبات الصفحة نفسها هي الطريق الصحيح.'],
      ['Jeder Fall durchläuft einen Lebenszyklus von der Annahme über die Produktion bis zur Lieferung. Der Status ist die einzige Quelle der Wahrheit; die Falldetailseite zeigt Verlauf, Dateien, Aufgaben und Qualitätsdaten nur dieses Falls.',
       'Nutzen Sie nicht die Zurück-Schaltfläche des Browsers zwischen Fallbereichen; die Register derselben Seite sind der richtige Weg.'],
      ['Каждый случай проходит жизненный цикл от поступления до производства и доставки. Статус — единственный источник истины; на странице сведений о деле отображаются история, файлы, задачи и записи качества только для этого дела.',
       'Не используйте кнопку браузера «Назад» для перемещения между разделами дела; собственные вкладки этой страницы — правильный путь.']
    ),
    LL(
      ['یک پرونده را از فهرست پرونده‌ها باز کنید.', 'اول وضعیت و موعد آن را بخوانید.', 'با زبانه‌ها به فایل‌ها، وظایف و کیفیت بروید — نه با دکمه عقب مرورگر.'],
      ['Open a case from the cases list.', 'Read its status and due date first.', 'Use the tabs to reach files, tasks and quality — not the browser back button.'],
      ['افتح حالة من قائمة الحالات.', 'اقرأ حالتها وتاريخ استحقاقها أولاً.', 'استخدم التبويبات للوصول إلى الملفات والمهام والجودة — لا زر الرجوع.'],
      ['Öffnen Sie einen Fall aus der Fallliste.', 'Lesen Sie zuerst Status und Fälligkeitsdatum.', 'Nutzen Sie die Register für Dateien, Aufgaben und Qualität — nicht die Zurück-Schaltfläche.'],
      ['Откройте дело из списка дел.',
       'Сначала прочтите его статус и срок выполнения.',
       'Используйте вкладки для доступа к файлам, задачам и качеству, а не кнопку «Назад» в браузере.']
    ),
    LL(
      ['صرف وجود داشتن پرونده به معنی تأییدشدن آن نیست؛ همیشه وضعیت را ببینید.'],
      ['A case existing does not mean it is approved; always check the status.'],
      ['وجود الحالة لا يعني اعتمادها؛ تحقق دائماً من الحالة.'],
      ['Dass ein Fall existiert, heißt nicht, dass er genehmigt ist; prüfen Sie immer den Status.'],
      ['Наличие дела не означает, что оно одобрено; всегда проверяйте статус.']
    )),
  L('open-case', 'cases', 'lnOpenCase', 'loOpenCase',
    LL(
      ['تمرین فقط-خواندنی: فهرست واقعی پرونده‌ها را باز کنید. هیچ چیز ساخته یا تغییر داده نمی‌شود — همان فهرست سرور نشان می‌دهد که شما مجاز به دیدن چه هستید.',
       'فهرست خالی یعنی رکورد مجازی برای شما وجود ندارد، نه اینکه صفحه خراب است.'],
      ['Read-only practice: open the real case list. Nothing is created or changed — the server list shows exactly what you may see.',
       'An empty list means no authorized records for you, not a broken page.'],
      ['تدريب للقراءة فقط: افتح قائمة الحالات الحقيقية. لا يُنشأ شيء ولا يُغيَّر — تُظهر قائمة الخادم بالضبط ما يجوز لك رؤيته.',
       'القائمة الفارغة تعني عدم وجود سجلات مخولة لك، لا صفحة معطلة.'],
      ['Nur-Lesen-Übung: Öffnen Sie die echte Fallliste. Nichts wird erstellt oder geändert — die Serverliste zeigt genau, was Sie sehen dürfen.',
       'Eine leere Liste bedeutet keine berechtigten Datensätze für Sie, keine defekte Seite.'],
      ['Практика только для чтения: откройте реальный список дел. Ничего не создается и не изменяется — в списке серверов показано именно то, что вы видите.',
       'Пустой список означает отсутствие авторизованных записей, а не неработающую страницу.']
    ),
    LL(
      ['از نوبار «پرونده‌ها» را باز کنید.', 'ببینید فهرست بار می‌شود یا حالت خالی صادقانه را نشان می‌دهد.', 'به اینجا برگردید؛ تمرین با بازدید تأیید می‌شود.'],
      ['Open Cases from the sidebar.', 'Confirm the list loads or shows its honest empty state.', 'Return here; the exercise verifies the visit.'],
      ['افتح الحالات من الشريط الجانبي.', 'تأكد من تحميل القائمة أو ظهور حالتها الفارغة الصادقة.', 'ارجع إلى هنا؛ يتحقق التمرين من الزيارة.'],
      ['Öffnen Sie Fälle über die Seitenleiste.', 'Prüfen Sie, ob die Liste lädt oder ihren ehrlichen Leerzustand zeigt.', 'Kehren Sie hierher zurück; die Übung verifiziert den Besuch.'],
      ['Открывайте дела с боковой панели.',
       'Убедитесь, что список загружается или показывает свое пустое состояние.',
       'Вернитесь сюда; упражнение подтверждает посещение.']
    ),
    LL(
      ['فهرست خالی یعنی دسترسی یا رکوردی نیست، نه خطا.'],
      ['An empty list means no access or records, not an error.'],
      ['القائمة الفارغة تعني عدم وجود وصول أو سجلات، لا خطأ.'],
      ['Eine leere Liste bedeutet kein Zugriff oder keine Datensätze, keinen Fehler.'],
      ['Пустой список означает отсутствие доступа или записей, а не ошибку.']
    ),
    { exercise: { kind: 'visit', route: '/cases', verifyLabel: T('رفتن به فهرست پرونده‌ها', 'Go to the cases list', 'الذهاب إلى قائمة الحالات', 'Zur Fallliste', 'Перейти к списку дел') } }),
  L('status-check', 'cases', 'lnStatusCheck', 'loStatusCheck',
    LL(
      ['وضعیت، موتور همه‌چیز پایین‌دستی است: برنامه تولید، نگه‌داشت کیفیت و تحویل همگی همان یک فیلد را می‌خوانند.',
       'وضعیت هر پرونده فقط در یک‌جا معتبر است: سربرگ صفحه جزئیات همان پرونده.'],
      ['Status drives everything downstream: production planning, quality holds and delivery all read that same field.',
       'Each case’s status is authoritative in exactly one place: that case’s detail page header.'],
      ['الحالة تحرك كل ما بعدها: تخطيط الإنتاج وحجوزات الجودة والتسليم كلها تقرأ الحقل نفسه.',
       'حالة كل حالة معتمدة في مكان واحد فقط: ترويسة صفحة تفاصيل تلك الحالة.'],
      ['Der Status steuert alles Nachgelagerte: Produktionsplanung, Qualitätssperren und Lieferung lesen alle dasselbe Feld.',
       'Der Status jedes Falls ist genau an einer Stelle maßgeblich: in der Kopfzeile seiner Detailseite.'],
      ['Статус определяет все в дальнейшем: планирование производства, обеспечение качества и доставка — все это находится в одном и том же поле.',
       'Статус каждого обращения является авторитетным только в одном месте: в заголовке страницы сведений об этом обращении.']
    ),
    LL(
      ['به خاطر بسپارید وضعیت پرونده کجاست.', 'به سؤال زیر پاسخ دهید.'],
      ['Recall where a case’s status lives.', 'Answer the check below.'],
      ['تذكر أين توجد حالة الحالة.', 'أجب عن الاختبار أدناه.'],
      ['Merken Sie sich, wo der Fallstatus steht.', 'Beantworten Sie die folgende Frage.'],
      ['Вспомните, где находится статус дела.', 'Ответьте на чек ниже.']
    ),
    LL(
      ['پرونده ارسال‌شده را با پرونده تکمیل‌شده اشتباه نگیرید.'],
      ['Do not confuse a submitted case with a completed one.'],
      ['لا تخلط بين الحالة المرسلة والحالة المكتملة.'],
      ['Verwechseln Sie einen eingereichten Fall nicht mit einem abgeschlossenen.'],
      ['Не путайте поданное дело с завершенным.']
    ),
    { exercise: { kind: 'check', question: T('وضعیت معتبر پرونده کجا نمایش داده می‌شود؟', 'Where is a case’s authoritative status shown?', 'أين تُعرض الحالة المعتمدة للحالة؟', 'Wo wird der maßgebliche Fallstatus angezeigt?', 'Где отображается авторитетность дела?'), options: { fa: ['سربرگ صفحه جزئیات پرونده', 'عنوان زبانه مرورگر', 'یک اعلان گذرا'], en: ['The case detail page header', 'The browser tab title', 'A transient toast'], ar: ['ترويسة صفحة تفاصيل الحالة', 'عنوان تب المتصفح', 'إشعار عابر'], de: ['Die Kopfzeile der Falldetailseite', 'Der Browser-Tab-Titel', 'Eine flüchtige Meldung'], ru: ['Заголовок страницы сведений о деле', 'Заголовок вкладки браузера', 'Временный тост'] }, answer: 0, explanation: T('جزئیات، وضعیت سرور را نشان می‌دهد؛ اعلان‌ها گذرا هستند.', 'The detail page shows the server status; toasts are transient.', 'صفحة التفاصيل تعرض حالة الخادم؛ والإشعارات عابرة.', 'Die Detailseite zeigt den Serverstatus; Meldungen sind flüchtig.', 'На странице сведений показано состояние сервера; тосты преходящи.') } }),
  L('queue-work', 'production', 'lnQueueWork', 'loQueueWork',
    LL(
      ['کار تولید با وضعیت‌های باز، در حال انجام و مسدود پیگیری می‌شود. شروع کردن یک وظیفه، یک گذار واقعی از همان API است — آکادمی آن را انجام نمی‌دهد، صف انجام می‌دهد.',
       '«مسدود» یک وضعیت ثبت‌شده با دلیل است، نه قضاوت درباره کارگر.'],
      ['Production work is tracked as Open, In Progress and Blocked. Starting a task is a real transition through the same API — the academy does not perform it, the queue does.',
       '"Blocked" is a recorded state with a reason, not a judgment about the worker.'],
      ['يُتتبع عمل الإنتاج كحالات مفتوحة وقيد التنفيذ ومحظورة. بدء مهمة هو انتقال حقيقي عبر API نفسه — الأكاديمية لا تنفذه، بل القائمة.',
       '"محظور" حالة مسجلة بسبب، وليست حكماً على العامل.'],
      ['Produktionsarbeit wird als Offen, In Arbeit und Blockiert verfolgt. Das Starten einer Aufgabe ist ein echter Übergang über dieselbe API — die Akademie führt ihn nicht aus, sondern die Liste.',
       '„Blockiert“ ist ein erfasster Zustand mit Grund, kein Urteil über den Mitarbeiter.'],
      ['Производственная работа отслеживается как открытая, выполняющаяся и заблокированная. Запуск задачи — это реальный переход через тот же API — его выполняет не академия, это делает очередь.',
       '«Заблокировано» — это зафиксированное состояние с указанием причины, а не суждения о работнике.']
    ),
    LL(
      ['صف کار را در نمای وظایف باز کنید.', 'بر اساس وضعیت وظیفه فیلتر کنید.', 'یک ردیف را باز کنید تا زمینه پرونده‌اش را ببینید.'],
      ['Open the work queue in tasks view.', 'Filter by task status.', 'Open one row to see its case context.'],
      ['افتح قائمة العمل في عرض المهام.', 'رشّح حسب حالة المهمة.', 'افتح صفاً لرؤية سياق حالته.'],
      ['Öffnen Sie die Arbeitsliste in der Aufgabenansicht.', 'Filtern Sie nach Aufgabenstatus.', 'Öffnen Sie eine Zeile, um ihren Fallkontext zu sehen.'],
      ['Откройте очередь работ в представлении задач.',
       'Фильтровать по статусу задачи.',
       'Откройте одну строку, чтобы увидеть ее контекст.']
    ),
    LL(
      ['مسدود یعنی دلیل ثبت‌شده دارد؛ برچسب شخصی نیست.'],
      ['Blocked means a recorded reason exists; it is not a personal label.'],
      ['محظور يعني وجود سبب مسجل؛ وليس وسماً شخصياً.'],
      ['Blockiert bedeutet, es gibt einen erfassten Grund; kein persönliches Etikett.'],
      ['Заблокировано означает, что существует записанная причина; это не личный ярлык.']
    )),
  L('blocked-visit', 'production', 'lnBlockedVisit', 'loBlockedVisit',
    LL(
      ['تمرین: نمای وظایف مسدود را باز کنید. فقط خواندنی است — چیزی تغییر نمی‌دهید.',
       'اگر فهرست خالی است، یعنی همین حالا کار مسدودی وجود ندارد.'],
      ['Practice: open the blocked-tasks view. Read-only — you change nothing.',
       'If the list is empty, there is simply no blocked work right now.'],
      ['تدريب: افتح عرض المهام المحظورة. للقراءة فقط — لا تغيّر شيئاً.',
       'إذا كانت القائمة فارغة، فلا يوجد عمل محظور الآن ببساطة.'],
      ['Übung: Öffnen Sie die Ansicht blockierter Aufgaben. Nur Lesen — Sie ändern nichts.',
       'Wenn die Liste leer ist, gibt es gerade einfach keine blockierte Arbeit.'],
      ['Попрактикуйтесь: откройте представление заблокированных задач. Только чтение — вы ничего не меняете.',
       'Если список пуст, значит заблокированных работ сейчас просто нет.']
    ),
    LL(
      ['صف را با فیلتر وظایف مسدود باز کنید.', 'یک یادداشت وضعیت را بخوانید.', 'برای تکمیل تمرین به اینجا برگردید.'],
      ['Open the queue filtered to Blocked tasks.', 'Read one status note.', 'Return here to complete the exercise.'],
      ['افتح القائمة مصفاة بالمهام المحظورة.', 'اقرأ ملاحظة حالة واحدة.', 'ارجع إلى هنا لإتمام التمرين.'],
      ['Öffnen Sie die Liste gefiltert nach blockierten Aufgaben.', 'Lesen Sie eine Statusnotiz.', 'Kehren Sie hierher zurück, um die Übung abzuschließen.'],
      ['Откройте очередь, отфильтрованную по Заблокированным задачам.',
       'Прочтите одну заметку о состоянии.',
       'Вернитесь сюда, чтобы завершить упражнение.']
    ),
    LL(
      ['خالی بودن یعنی کاری نیست، نه خرابی.'],
      ['Empty means there is no such work, not a malfunction.'],
      ['الفراغ يعني عدم وجود مثل هذا العمل، لا عطلاً.'],
      ['Leer bedeutet, es gibt keine solche Arbeit, keine Störung.'],
      ['Пустой означает, что такой работы нет, а не неисправность.']
    ),
    { exercise: { kind: 'visit', route: '/queue', verifyLabel: T('رفتن به صف کار', 'Go to the work queue', 'الذهاب إلى قائمة العمل', 'Zur Arbeitsliste', 'Перейти в рабочую очередь') } }),
  L('flow-check', 'production', 'lnFlowCheck', 'loFlowCheck',
    LL(
      ['شروع کار، مسدود کردن با دلیل، و تکمیل، گذارهایی‌اند که بک‌اند اعتبارسنجی می‌کند؛ رابط کاربری نمی‌تواند دورشان بزند.',
       'گذار ناموفق خطا می‌دهد — فقط بعد از خواندن دوباره وضعیت جاری، دوباره تلاش کنید.'],
      ['Starting work, blocking with a reason, and completing are transitions the backend validates; the UI cannot bypass them.',
       'A failed transition shows an error — retry only after re-reading the current state.'],
      ['بدء العمل والحظر بسبب والإتمام انتقالات يتحقق منها الخادم؛ لا يمكن للواجهة تجاوزها.',
       'الانتقال الفاشل يعرض خطأ — أعد المحاولة فقط بعد إعادة قراءة الحالة الحالية.'],
      ['Arbeitsbeginn, Blockieren mit Grund und Abschließen sind Übergänge, die das Backend validiert; die UI kann sie nicht umgehen.',
       'Ein fehlgeschlagener Übergang zeigt einen Fehler — versuchen Sie es erst erneut, nachdem Sie den aktuellen Stand erneut gelesen haben.'],
      ['Начало работы, блокировка с указанием причины и завершение — это переходы, которые проверяет серверная часть; пользовательский интерфейс не может их обойти.',
       'Неудачный переход показывает ошибку — повторяйте попытку только после повторного считывания текущего состояния.']
    ),
    LL(
      ['به سؤال زیر پاسخ دهید.'],
      ['Answer the check below.'],
      ['أجب عن الاختبار أدناه.'],
      ['Beantworten Sie die folgende Frage.'],
      ['Ответьте на чек ниже.']
    ),
    LL(
      ['بدون خواندن وضعیت جاری، گذار ناموفق را تکرار نکنید.'],
      ['Do not retry a failed transition without reading the current state.'],
      ['لا تكرر انتقالاً فاشلاً دون قراءة الحالة الحالية.'],
      ['Wiederholen Sie keinen fehlgeschlagenen Übergang, ohne den aktuellen Stand zu lesen.'],
      ['Не повторяйте неудачный переход, не прочитав текущее состояние.']
    ),
    { exercise: { kind: 'check', question: T('گذار وضعیت وظیفه را چه کسی اعتبارسنجی می‌کند؟', 'Who validates a task state transition?', 'من يتحقق من انتقال حالة المهمة؟', 'Wer validiert einen Aufgabenstatus-Übergang?', 'Кто проверяет переход состояния задачи?'), options: { fa: ['گردش‌کار بک‌اند', 'رنگ دکمه', 'داشبورد'], en: ['The backend workflow', 'The button color', 'The dashboard'], ar: ['سير عمل الخادم', 'لون الزر', 'لوحة التحكم'], de: ['Der Backend-Workflow', 'Die Schaltflächenfarbe', 'Das Dashboard'], ru: ['Серверный рабочий процесс', 'Цвет кнопки', 'Панель управления'] }, answer: 0, explanation: T('هر گذار از API و قوانین دامنه می‌گذرد.', 'Every transition passes through the API and domain rules.', 'كل انتقال يمر عبر API وقواعد المجال.', 'Jeder Übergang läuft über API und Domänenregeln.', 'Каждый переход проходит через API и правила домена.') } }),
  L('inspections', 'quality', 'lnInspections', 'loInspections',
    LL(
      ['بازرسی‌های کیفیت برای رکورد واقعی، قبول یا رد ثبت می‌کنند. نرخ مردودی فقط جایی نشان داده می‌شود که بازرسی وجود دارد — با مخرج مشخص، هرگز به‌صورت نمره کلی.',
       'بازرسی ناموفق اطلاعات است، نه سرزنش؛ گردش‌کار ثبت‌شده را دنبال کنید.'],
      ['Quality inspections record pass or fail against the real record. Reject rates appear only where inspections exist — with denominators, never as an overall score.',
       'A failed inspection is information, not blame; follow the recorded workflow.'],
      ['تسجل فحوصات الجودة القبول أو الرفض مقابل السجل الحقيقي. تظهر معدلات الرفض فقط حيث توجد فحوصات — بمقامات محددة، وليس كدرجة إجمالية أبداً.',
       'الفحص الفاشل معلومة لا لوم؛ اتبع سير العمل المسجل.'],
      ['Qualitätsprüfungen erfassen Bestanden oder Nicht bestanden am echten Datensatz. Ablehnungsquoten erscheinen nur dort, wo Prüfungen existieren — mit Nennern, nie als Gesamtnote.',
       'Eine fehlgeschlagene Prüfung ist Information, kein Vorwurf; folgen Sie dem erfassten Workflow.'],
      ['Проверки качества фиксируют успех или неудачу в сравнении с реальными показателями. Показатели брака появляются только там, где существуют проверки — в знаменателях, а не в виде общего балла.',
       'Неудачная проверка – это информация, а не обвинение; следуйте записанному рабочему процессу.']
    ),
    LL(
      ['بخش کیفیت را باز کنید.', 'بازرسی‌های در انتظار بررسی را پیدا کنید.', 'یک رکورد را باز کنید و نتیجه‌اش را بخوانید، نه فقط عنوانش را.'],
      ['Open the quality section.', 'Find inspections awaiting review.', 'Open one record and read its outcome, not just its title.'],
      ['افتح قسم الجودة.', 'جد الفحوصات بانتظار المراجعة.', 'افتح سجلاً واقرأ نتيجته، لا عنوانه فقط.'],
      ['Öffnen Sie den Qualitätsbereich.', 'Finden Sie anstehende Prüfungen.', 'Öffnen Sie einen Datensatz und lesen Sie sein Ergebnis, nicht nur seinen Titel.'],
      ['Откройте раздел качества.',
       'Найдите проверки, ожидающие проверки.',
       'Откройте одну запись и прочитайте ее результат, а не только название.']
    ),
    LL(
      ['بازرسی ناموفق را شخصی نکنید؛ مسیر ثبت‌شده را دنبال کنید.'],
      ['Do not take a failed inspection personally; follow the recorded path.'],
      ['لا تأخذ الفحص الفاشل بشكل شخصي؛ اتبع المسار المسجل.'],
      ['Nehmen Sie eine fehlgeschlagene Prüfung nicht persönlich; folgen Sie dem erfassten Pfad.'],
      ['Не принимайте неудавшуюся проверку на свой счет; следуйте записанному пути.']
    )),
  L('ncr-visit', 'quality', 'lnNcrVisit', 'loNcrVisit',
    LL(
      ['تمرین: فضای کاری کیفیت را باز کنید. فقط خواندنی.',
       'داده کیفیتی که به آن دسترسی ندارید پنهان است، نه صفر.'],
      ['Practice: open the quality workspace. Read-only.',
       'Quality data you cannot access is hidden, not zero.'],
      ['تدريب: افتح مساحة عمل الجودة. للقراءة فقط.',
       'بيانات الجودة التي لا يمكنك الوصول إليها مخفية، وليست صفراً.'],
      ['Übung: Öffnen Sie den Qualitätsarbeitsbereich. Nur Lesen.',
       'Qualitätsdaten, auf die Sie nicht zugreifen können, sind verborgen, nicht null.'],
      ['Практика: откройте качественное рабочее пространство. Только для чтения.',
       'Данные о качестве, к которым вы не можете получить доступ, скрыты, а не равны нулю.']
    ),
    LL(
      ['به بخش کیفیت بروید.', 'ببینید بار می‌شود یا حالت خالی صادقانه را نشان می‌دهد.', 'به اینجا برگردید.'],
      ['Navigate to the quality area.', 'Confirm it loads or shows its honest empty state.', 'Return here.'],
      ['انتقل إلى منطقة الجودة.', 'تأكد من تحميلها أو ظهور حالتها الفارغة الصادقة.', 'ارجع إلى هنا.'],
      ['Navigieren Sie zum Qualitätsbereich.', 'Prüfen Sie, ob er lädt oder seinen ehrlichen Leerzustand zeigt.', 'Kehren Sie hierher zurück.'],
      ['Перейдите в область качества.',
       'Убедитесь, что он загружается или показывает свое честное пустое состояние.',
       'Вернитесь сюда.']
    ),
    LL(
      ['پنهان یعنی ندیدن، نه صفر بودن.'],
      ['Hidden means unseen, not zero.'],
      ['مخفي يعني غير مرئي، لا صفراً.'],
      ['Verborgen heißt ungesehen, nicht null.'],
      ['Скрытый означает невидимый, а не нулевой.']
    ),
    { exercise: { kind: 'visit', route: '/quality', verifyLabel: T('رفتن به بخش کیفیت', 'Go to the quality section', 'الذهاب إلى قسم الجودة', 'Zum Qualitätsbereich', 'Перейти в раздел качество') } }),
  L('hold-check', 'quality', 'lnHoldCheck', 'loHoldCheck',
    LL(
      ['نگه‌داشت و شرایط رفع آن، گام‌های بعدی را قفل می‌کنند؛ آکادمی هیچ‌چیز را تأیید یا آزاد نمی‌کند.',
       'این درس را مجوز آزادسازی کارِ نگه‌داشته‌شده ندانید.'],
      ['Holds and their release conditions lock downstream steps; the academy approves and releases nothing.',
       'Do not treat this lesson as permission to release held work.'],
      ['الحجوزات وشروط رفعها تقفل الخطوات اللاحقة؛ الأكاديمية لا تعتمد ولا تفرج عن شيء.',
       'لا تعتبر هذا الدرس إذناً بالإفراج عن عمل محجوز.'],
      ['Sperren und ihre Freigabebedingungen sperren nachgelagerte Schritte; die Akademie genehmigt und gibt nichts frei.',
       'Verstehen Sie diese Lektion nicht als Erlaubnis, gesperrte Arbeit freizugeben.'],
      ['Удержания и условия их освобождения блокируют последующие шаги; академия ничего не одобряет и не выпускает.',
       'Не воспринимайте этот урок как разрешение освободить отложенную работу.']
    ),
    LL(
      ['به سؤال زیر پاسخ دهید.'],
      ['Answer the check below.'],
      ['أجب عن الاختبار أدناه.'],
      ['Beantworten Sie die folgende Frage.'],
      ['Ответьте на чек ниже.']
    ),
    LL(
      ['گذراندن درس، مجوز آزادسازی نیست.'],
      ['Completing a lesson is not a release permission.'],
      ['إتمام الدرس ليس إذن إفراج.'],
      ['Das Abschließen einer Lektion ist keine Freigabeberechtigung.'],
      ['Завершение урока не является разрешением на выпуск.']
    ),
    {
      warning: T('آزادسازی فقط در گردش‌کار کیفیت و با دسترسی لازم انجام می‌شود.', 'Release happens only in the quality workflow and with the required permission.', 'لا يتم الإفراج إلا في سير عمل الجودة وبالصلاحية اللازمة.', 'Die Freigabe erfolgt nur im Qualitätsworkflow und mit der erforderlichen Berechtigung.', 'Релиз происходит только в рабочем порядке и при наличии необходимого разрешения.'),
      exercise: { kind: 'check', question: T('آیا گذراندن این درس می‌تواند نگه‌داشت کیفیت را آزاد کند؟', 'Can completing this lesson release a quality hold?', 'هل يمكن لإتمام هذا الدرس أن يحرر حجز الجودة؟', 'Kann das Abschließen dieser Lektion eine Qualitätssperre aufheben?', 'Может ли завершение этого урока освободить качественную задержку?'), options: { fa: ['نه — فقط گردش‌کار کیفیت می‌تواند', 'بله، خودکار آزاد می‌شود'], en: ['No — only the quality workflow can', 'Yes, automatically'], ar: ['لا — فقط سير عمل الجودة يمكنه ذلك', 'نعم، تلقائياً'], de: ['Nein — nur der Qualitätsworkflow kann das', 'Ja, automatisch'], ru: ['Нет — только качественный рабочий процесс может', 'Да, автоматически'] }, answer: 0, explanation: T('یادگیری هیچ وضعیتی را تغییر نمی‌دهد.', 'Learning changes no state.', 'التعلم لا يغيّر أي حالة.', 'Lernen ändert keinen Zustand.', 'Обучение не меняет состояния.') },
    }),
  L('traceability', 'inventory', 'lnTraceability', 'loTraceability',
    LL(
      ['مواد در بچ‌ها (لات‌ها) حرکت می‌کنند؛ رکورد ماده با لات فرق دارد. ردیابی، لات‌ها را به رسیدها و مصرف‌ها وصل می‌کند — انبار زنجیره را نشان می‌دهد، این درس فقط می‌گوید کجا را نگاه کنید.',
       'عددهای به‌ظاهر پایین، بدون سیاست حداقل موجودی، کمبود نیستند.'],
      ['Materials move in lots; a material record is not a lot. Traceability links lots to receipts and consumption — inventory shows the chain; this lesson only explains where to look.',
       'Low-looking numbers are not shortages without a defined minimum-stock policy.'],
      ['تتحرك المواد في دفعات؛ سجل المادة ليس دفعة. التتبع يربط الدفعات بالإيصالات والاستهلاك — يُظهر المخزون السلسلة، وهذا الدرس يشرح فقط أين تنظر.',
       'الأرقام التي تبدو منخفضة ليست نقصاً دون سياسة حد أدنى معرفة.'],
      ['Materialien bewegen sich in Chargen; ein Materialdatensatz ist keine Charge. Rückverfolgbarkeit verknüpft Chargen mit Wareneingängen und Verbrauch — das Lager zeigt die Kette; diese Lektion erklärt nur, wo Sie hinschauen.',
       'Niedrig wirkende Zahlen sind ohne definierte Mindestbestandsregel keine Engpässe.'],
      ['Материалы перемещаются партиями; запись материала не так уж и много. Прослеживаемость связывает партии с поступлениями и потреблением — инвентаризация показывает цепочку; этот урок только объясняет, где искать.',
       'Низкие цифры не являются дефицитом без определенной политики минимальных запасов.']
    ),
    LL(
      ['فضای انبار را باز کنید.', 'فهرست مواد را از جزئیات لات جدا کنید.', 'جایی که هست، یک ارجاع لات را دنبال کنید.'],
      ['Open the inventory workspace.', 'Distinguish the material list from lot detail.', 'Follow one lot reference where available.'],
      ['افتح مساحة المخزون.', 'ميّز قائمة المواد عن تفاصيل الدفعة.', 'تتبع مرجع دفعة واحدة حيثما وجد.'],
      ['Öffnen Sie den Lagerarbeitsbereich.', 'Unterscheiden Sie Materialliste und Chargendetail.', 'Folgen Sie wo möglich einer Chargenreferenz.'],
      ['Откройте рабочую область инвентаризации.',
       'Отличайте список материалов от деталей партии.',
       'Следуйте ссылке на одну партию, если таковая имеется.']
    ),
    LL(
      ['نام ماده شناسه نیست؛ ارجاع لات را جعل نکنید.'],
      ['A material name is not an identity; never invent lot references.'],
      ['اسم المادة ليس هوية؛ لا تخترع مراجع الدفعات أبداً.'],
      ['Ein Materialname ist keine Identität; erfinden Sie niemals Chargenreferenzen.'],
      ['Материальное имя не является личностью; никогда не придумывайте номера лотов.']
    )),
  L('stock-visit', 'inventory', 'lnStockVisit', 'loStockVisit',
    LL(
      ['تمرین: انبار را باز کنید. فقط خواندنی.',
       'مقادیر نمایش داده‌شده، موجودی ثبت‌شده‌اند، نه قول.'],
      ['Practice: open inventory. Read-only.',
       'Shown quantities are on-hand records, not promises.'],
      ['تدريب: افتح المخزون. للقراءة فقط.',
       'الكميات المعروضة سجلات موجودة، لا وعود.'],
      ['Übung: Öffnen Sie das Lager. Nur Lesen.',
       'Angezeigte Mengen sind Bestandssätze, keine Zusagen.'],
      ['Практика: открытый инвентарь. Только для чтения.',
       'Указанные количества являются имеющимися данными, а не обещаниями.']
    ),
    LL(
      ['به انبار بروید.', 'حالت صادقانه پر یا خالی را ببینید.', 'به اینجا برگردید تا تمرین کامل شود.'],
      ['Navigate to inventory.', 'Confirm the honest empty or populated state.', 'Return here to complete the exercise.'],
      ['انتقل إلى المخزون.', 'تأكد من الحالة الصادقة الفارغة أو المملوءة.', 'ارجع إلى هنا لإتمام التمرين.'],
      ['Navigieren Sie zum Lager.', 'Prüfen Sie den ehrlichen leeren oder befüllten Zustand.', 'Kehren Sie hierher zurück, um die Übung abzuschließen.'],
      ['Перейдите к инвентарю.',
       'Подтвердите честное пустое или заселенное состояние.',
       'Вернитесь сюда, чтобы завершить упражнение.']
    ),
    LL(
      ['موجودی ثبت‌شده با موجودی تضمین‌شده فرق دارد.'],
      ['Recorded stock differs from guaranteed stock.'],
      ['المخزون المسجل يختلف عن المخزون المضمون.'],
      ['Erfasster Bestand unterscheidet sich von garantiertem Bestand.'],
      ['Зарегистрированный запас отличается от гарантированного запаса.']
    ),
    { exercise: { kind: 'visit', route: '/inventory', verifyLabel: T('رفتن به انبار', 'Go to inventory', 'الذهاب إلى المخزون', 'Zum Lager', 'Перейти в инвентарь') } }),
  L('lot-check', 'inventory', 'lnLotCheck', 'loLotCheck',
    LL(
      ['لات‌ها هویت دارند: قاطی کردن ماده با لات، ردیابی را می‌شکند.',
       'همیشه از ارجاع ثبت‌شده استفاده کنید؛ هرگز شماره لات نسازید.'],
      ['Lots carry identity: confusing a material with a lot breaks traceability.',
       'Always use the recorded reference; never invent lot numbers.'],
      ['الدفعات تحمل هوية: الخلط بين المادة والدفعة يكسر التتبع.',
       'استخدم دائماً المرجع المسجل؛ ولا تخترع أرقام الدفعات أبداً.'],
      ['Chargen tragen Identität: Material mit Charge zu verwechseln bricht die Rückverfolgbarkeit.',
       'Verwenden Sie immer die erfasste Referenz; erfinden Sie niemals Chargennummern.'],
      ['Партии имеют идентичность: путаница материала с партией нарушает отслеживаемость.',
       'Всегда используйте записанную ссылку; никогда не придумывайте номера лотов.']
    ),
    LL(
      ['به سؤال زیر پاسخ دهید.'],
      ['Answer the check below.'],
      ['أجب عن الاختبار أدناه.'],
      ['Beantworten Sie die folgende Frage.'],
      ['Ответьте на чек ниже.']
    ),
    LL(
      ['شماره لات را حدس نزنید؛ از ارجاع ثبت‌شده استفاده کنید.'],
      ['Do not guess lot numbers; use the recorded reference.'],
      ['لا تخمن أرقام الدفعات؛ استخدم المرجع المسجل.'],
      ['Raten Sie keine Chargennummern; nutzen Sie die erfasste Referenz.'],
      ['Не угадывайте номера лотов; используйте записанную ссылку.']
    ),
    { exercise: { kind: 'check', question: T('چه چیزی یک بچ دریافتی مشخص را شناسایی می‌کند؟', 'What identifies a specific received batch?', 'ما الذي يحدد دفعة مستلمة معينة؟', 'Was identifiziert eine bestimmte empfangene Charge?', 'Что идентифицирует конкретную полученную партию?'), options: { fa: ['ارجاع لات', 'نام ماده', 'رنگ صفحه'], en: ['The lot reference', 'The material name', 'The page color'], ar: ['مرجع الدفعة', 'اسم المادة', 'لون الصفحة'], de: ['Die Chargenreferenz', 'Der Materialname', 'Die Seitenfarbe'], ru: ['Ссылка на лот', 'Название материала', 'Цвет страницы'] }, answer: 0, explanation: T('لات‌ها رکوردهای هویتی‌اند؛ نام‌ها یکتا نیستند.', 'Lots are identity-bearing records; names are not unique.', 'الدفعات سجلات تحمل الهوية؛ والأسماء ليست فريدة.', 'Chargen sind identitätstragende Sätze; Namen sind nicht eindeutig.', 'Лоты представляют собой записи, удостоверяющие личность; имена не уникальны.') } }),
  L('equipment-records', 'equipment', 'lnEquipment', 'loEquipment',
    LL(
      ['رکوردهای تجهیزات، دستگاه‌ها را توصیف می‌کنند؛ بودن در دیتابیس به معنی عملیاتی بودن نیست. وضعیت کالیبراسیون و نگهداری از رکوردهای خودشان می‌آید.',
       'درباره دستگاهی که رکوردش چیزی از دسترس‌پذیری نمی‌گوید، برنامه تولید نچینید.'],
      ['Equipment records describe devices; existing in the database never means operational. Calibration and maintenance states come from their own records.',
       'Do not plan production around a device whose record states nothing about availability.'],
      ['تصف سجلات المعدات الأجهزة؛ والوجود في قاعدة البيانات لا يعني أبداً أنها تشغيلية. تأتي حالات المعايرة والصيانة من سجلاتها الخاصة.',
       'لا تخطط للإنتاج حول جهاز لا يقول سجله شيئاً عن التوافر.'],
      ['Gerätedatensätze beschreiben Geräte; in der Datenbank zu existieren heißt niemals betriebsbereit. Kalibrier- und Wartungszustände stammen aus eigenen Sätzen.',
       'Planen Sie keine Produktion um ein Gerät, dessen Satz nichts über Verfügbarkeit aussagt.'],
      ['Записи об оборудовании описывают устройства; существование в базе данных никогда не означает работоспособность. Состояния калибровки и обслуживания берутся из собственных записей.',
       'Не планируйте производство вокруг устройства, в записи которого ничего не говорится о доступности.']
    ),
    LL(
      ['فضای تجهیزات را باز کنید.', 'یک رکورد را باز و فیلدهای وضعیتش را بخوانید.', 'جایی که هست، سوابق کالیبراسیون و نگهداری را ببینید.'],
      ['Open the equipment workspace.', 'Open one record and read its state fields.', 'Look for calibration and maintenance history where present.'],
      ['افتح مساحة المعدات.', 'افتح سجلاً واقرأ حقول حالته.', 'ابحث عن سجل المعايرة والصيانة حيثما وجد.'],
      ['Öffnen Sie den Gerätearbeitsbereich.', 'Öffnen Sie einen Satz und lesen Sie seine Zustandsfelder.', 'Suchen Sie wo vorhanden nach Kalibrier- und Wartungsverlauf.'],
      ['Откройте рабочую область оборудования.',
       'Откройте одну запись и прочитайте ее поля состояния.',
       'Найдите историю калибровки и технического обслуживания, если таковая имеется.']
    ),
    LL(
      ['نبود داده کالیبراسیون یعنی نامشخص، نه سالم.'],
      ['Missing calibration data means unknown, not compliant.'],
      ['غياب بيانات المعايرة يعني مجهولاً، لا مطابقاً.'],
      ['Fehlende Kalibrierdaten bedeuten unbekannt, nicht konform.'],
      ['Отсутствие данных калибровки означает, что они неизвестны и не соответствуют требованиям.']
    )),
  L('calibration-visit', 'equipment', 'lnCalibrationVisit', 'loCalibrationVisit',
    LL(
      ['تمرین: تجهیزات را باز کنید. فقط خواندنی.',
       'داده کالیبراسیونِ گمشده یعنی نامشخص، نه منطبق.'],
      ['Practice: open equipment. Read-only.',
       'Missing calibration data means unknown, not compliant.'],
      ['تدريب: افتح المعدات. للقراءة فقط.',
       'بيانات المعايرة المفقودة تعني مجهولاً، لا مطابقاً.'],
      ['Übung: Öffnen Sie die Geräte. Nur Lesen.',
       'Fehlende Kalibrierdaten bedeuten unbekannt, nicht konform.'],
      ['Практика: открытая техника. Только для чтения.',
       'Отсутствие данных калибровки означает, что они неизвестны и не соответствуют требованиям.']
    ),
    LL(
      ['به تجهیزات بروید.', 'نمایش صادقانه وضعیت را ببینید.', 'به اینجا برگردید.'],
      ['Navigate to equipment.', 'Confirm the honest state display.', 'Return here.'],
      ['انتقل إلى المعدات.', 'تأكد من العرض الصادق للحالة.', 'ارجع إلى هنا.'],
      ['Navigieren Sie zu den Geräten.', 'Prüfen Sie die ehrliche Zustandsanzeige.', 'Kehren Sie hierher zurück.'],
      ['Перейдите к оборудованию.', 'Подтвердите честное состояние дисплея.', 'Вернитесь сюда.']
    ),
    LL(
      ['غیبت داده را انطباق ندانید.'],
      ['Do not mistake absent data for compliance.'],
      ['لا تعتبر غياب البيانات امتثالاً.'],
      ['Halten Sie fehlende Daten nicht für Konformität.'],
      ['Не принимайте отсутствие данных за соответствие.']
    ),
    { exercise: { kind: 'visit', route: '/equipment', verifyLabel: T('رفتن به تجهیزات', 'Go to equipment', 'الذهاب إلى المعدات', 'Zu den Geräten', 'Перейти к оборудованию') } }),
  L('state-check', 'equipment', 'lnStateCheck', 'loStateCheck',
    LL(
      ['ادعای عملیاتی بودن به وضعیت معتبر نیاز دارد، نه به صرف بودن یک ردیف.',
       'هرگز از این درس، عملیاتی بودن تجهیز را نتیجه نگیرید.'],
      ['Operational claims require an authoritative state, not the mere presence of a row.',
       'Never infer equipment operability from this lesson.'],
      ['تتطلب ادعاءات التشغيل حالة معتمدة، لا مجرد وجود صف.',
       'لا تستنتج أبداً قابلية تشغيل المعدات من هذا الدرس.'],
      ['Betriebsbehauptungen erfordern einen maßgeblichen Zustand, nicht die bloße Existenz einer Zeile.',
       'Schließen Sie niemals aus dieser Lektion auf die Betriebsbereitschaft von Geräten.'],
      ['Оперативные претензии требуют авторитетного государства, а не просто наличия скандала.',
       'Никогда не делайте вывод о работоспособности оборудования из этого урока.']
    ),
    LL(
      ['به سؤال زیر پاسخ دهید.'],
      ['Answer the check below.'],
      ['أجب عن الاختبار أدناه.'],
      ['Beantworten Sie die folgende Frage.'],
      ['Ответьте на чек ниже.']
    ),
    LL(
      ['وجود ردیف، دلیلی بر سلامت نیست.'],
      ['A row existing proves nothing about health.'],
      ['وجود الصف لا يثبت شيئاً عن السلامة.'],
      ['Eine existierende Zeile beweist nichts über den Zustand.'],
      ['Существующая ссора ничего не доказывает о здоровье.']
    ),
    { exercise: { kind: 'check', question: T('آیا بودن ردیف در دیتابیس یعنی تجهیز عملیاتی است؟', 'Does a database row prove equipment is operational?', 'هل يعني وجود صف في قاعدة البيانات أن المعدات تشغيلية؟', 'Beweist eine Datenbankzeile, dass das Gerät betriebsbereit ist?', 'Доказывает ли строка базы данных, что оборудование находится в рабочем состоянии?'), options: { fa: ['نه — فقط رکوردهای وضعیت می‌گویند', 'بله، همیشه'], en: ['No — only state records do', 'Yes, always'], ar: ['لا — فقط سجلات الحالة تقول ذلك', 'نعم، دائماً'], de: ['Nein — nur Zustandssätze belegen das', 'Ja, immer'], ru: ['Нет, это делают только государственные записи.', 'Да, всегда'] }, answer: 0, explanation: T('بودن با در دسترس بودن فرق دارد.', 'Existence differs from availability.', 'الوجود يختلف عن التوافر.', 'Existenz unterscheidet sich von Verfügbarkeit.', 'Существование отличается от доступности.') } }),
  ...EXTRA_LESSONS,
];

export const JOURNEYS: JourneyDef[] = [
  { id: 'start', titleKey: 'joStart', descKey: 'jdStart', categoryKey: 'catGettingStarted', lessonIds: ['welcome-tour', 'your-queue', 'command-center'] },
  { id: 'cases', titleKey: 'joCases', descKey: 'jdCases', categoryKey: 'catCases', need: 'cases.read', lessonIds: ['case-lifecycle', 'open-case', 'status-check'] },
  { id: 'production', titleKey: 'joProduction', descKey: 'jdProduction', categoryKey: 'catOperations', need: 'tasks.read', lessonIds: ['queue-work', 'blocked-visit', 'flow-check'] },
  { id: 'quality', titleKey: 'joQuality', descKey: 'jdQuality', categoryKey: 'catOperations', need: 'quality.read', lessonIds: ['inspections', 'ncr-visit', 'hold-check'] },
  { id: 'inventory', titleKey: 'joInventory', descKey: 'jdInventory', categoryKey: 'catOperations', need: 'inventory.read', lessonIds: ['traceability', 'stock-visit', 'lot-check'] },
  { id: 'equipment', titleKey: 'joEquipment', descKey: 'jdEquipment', categoryKey: 'catOperations', need: 'equipment.read', lessonIds: ['equipment-records', 'calibration-visit', 'state-check'] },
  ...EXTRA_JOURNEYS,
];

export interface TourStepDef {
  route: string;
  titleKey: string;
  body: LText;
}

export const FIRST_STEPS_TOUR: TourStepDef[] = [
  { route: '/academy', titleKey: 'lnWelcome', body: T('شما در زبانه آموزش آکادمی هستید. مسیرها بر اساس دسترسی‌های شما فیلتر می‌شوند؛ مسیرهای قفل، نام قابلیت لازم را می‌گویند.', 'You are in the Academy Learn tab. Journeys are filtered to your permissions; locked ones name the missing capability.', 'أنت في تب التعلم في الأكاديمية. تُرشح المسارات حسب صلاحياتك؛ والمقفل منها يسمي القدرة المفقودة.', 'Sie sind im Lern-Tab der Akademie. Wege werden nach Ihren Berechtigungen gefiltert; gesperrte nennen die fehlende Fähigkeit.', 'Вы находитесь на вкладке «Обучение в Академии». Путешествия фильтруются в соответствии с вашими разрешениями; заблокированные называют недостающую возможность.') },
  { route: '/cases', titleKey: 'lnOpenCase', body: T('این فهرست واقعی پرونده‌هاست — همان اندپوینتی که درس توصیف کرد. اجازه دسترسی اینجاست که اعمال می‌شود، نه در آکادمی.', 'This is the real case list — the same endpoint the lesson described. Authorization happens here, not in the academy.', 'هذه قائمة الحالات الحقيقية — نفس نقطة النهاية التي وصفها الدرس. يتم تطبيق التفويض هنا، لا في الأكاديمية.', 'Dies ist die echte Fallliste — derselbe Endpunkt, den die Lektion beschrieb. Autorisierung geschieht hier, nicht in der Akademie.', 'Это реальный список случаев — та же самая конечная точка, о которой говорилось в уроке. Авторизация происходит здесь, а не в академии.') },
  { route: '/queue', titleKey: 'lnQueue', body: T('صف کار با جمع‌های واقعی سرور. تور کامل شد: سه توقف اصلی را با مسیرهای واقعی رفتید.', 'The work queue with real server totals. Tour complete: you visited the three core stops using real routes.', 'قائمة العمل بإجماليات حقيقية من الخادم. اكتملت الجولة: زرت المحطات الثلاث الأساسية بمسارات حقيقية.', 'Die Arbeitsliste mit echten Server-Summen. Tour abgeschlossen: Sie haben die drei Kernstationen über echte Routen besucht.', 'Рабочая очередь с реальными итогами сервера. Экскурсия завершена: вы посетили три основные остановки по реальным маршрутам.') },
];

/* ---------- progress (user-scoped device pref; low-stakes layer) ---------- */

export interface ActiveTour {
  tourId: string;
  ix: number;
}

export interface LearnProgress {
  v: number;
  completed: Record<string, { v: number; at: number }>;
  activeJourney: string | null;
  lastLesson: Record<string, string>;
  dismissed: string[];
  activeTour: ActiveTour | null;
  visitedRoutes: string[];
}

function freshProgress(): LearnProgress {
  return { v: LEARN_CONTENT_VERSION, completed: {}, activeJourney: null, lastLesson: {}, dismissed: [], activeTour: null, visitedRoutes: [] };
}

function readRaw(): LearnProgress {
  try {
    const raw = readPref('academy');
    if (!raw) return freshProgress();
    const p = JSON.parse(raw) as Partial<LearnProgress>;
    return {
      v: typeof p.v === 'number' ? p.v : 0,
      completed: typeof p.completed === 'object' && p.completed !== null ? p.completed as LearnProgress['completed'] : {},
      activeJourney: typeof p.activeJourney === 'string' ? p.activeJourney : null,
      lastLesson: typeof p.lastLesson === 'object' && p.lastLesson !== null ? p.lastLesson as Record<string, string> : {},
      dismissed: Array.isArray(p.dismissed) ? (p.dismissed as unknown[]).filter((x): x is string => typeof x === 'string') : [],
      activeTour: p.activeTour && typeof p.activeTour.tourId === 'string' && typeof p.activeTour.ix === 'number' ? { tourId: p.activeTour.tourId, ix: p.activeTour.ix } : null,
      visitedRoutes: Array.isArray(p.visitedRoutes) ? (p.visitedRoutes as unknown[]).filter((x): x is string => typeof x === 'string') : [],
    };
  } catch {
    return freshProgress();
  }
}

function writeRaw(p: LearnProgress): void {
  try {
    writePref('academy', JSON.stringify(p));
  } catch {
    /* private mode: progress simply doesn't persist */
  }
}

export function readLearnProgress(): LearnProgress {
  return readRaw();
}

export function completeLesson(lessonId: string): LearnProgress {
  const p = readRaw();
  const lesson = LESSONS.find((l) => l.id === lessonId);
  if (lesson) {
    p.completed[lessonId] = { v: LEARN_CONTENT_VERSION, at: Date.now() };
    p.activeJourney = lesson.journeyId;
    p.lastLesson[lesson.journeyId] = lessonId;
  }
  writeRaw(p);
  return p;
}

export function isLessonComplete(p: LearnProgress, lessonId: string): boolean {
  const c = p.completed[lessonId];
  return !!c && c.v === LEARN_CONTENT_VERSION;
}

/** Completed under an older content version — flagged, never silently reset. */
export function isLessonStale(p: LearnProgress, lessonId: string): boolean {
  const c = p.completed[lessonId];
  return !!c && c.v !== LEARN_CONTENT_VERSION;
}

export function journeyProgress(p: LearnProgress, journeyId: string): { done: number; total: number } {
  const j = JOURNEYS.find((x) => x.id === journeyId);
  if (!j) return { done: 0, total: 0 };
  const done = j.lessonIds.filter((id) => isLessonComplete(p, id)).length;
  return { done, total: j.lessonIds.length };
}

export function setActiveJourney(journeyId: string | null): LearnProgress {
  const p = readRaw();
  p.activeJourney = journeyId;
  writeRaw(p);
  return p;
}

export function dismissJourney(journeyId: string): LearnProgress {
  const p = readRaw();
  if (!p.dismissed.includes(journeyId)) p.dismissed.push(journeyId);
  if (p.activeJourney === journeyId) p.activeJourney = null;
  writeRaw(p);
  return p;
}

export function resetLearnProgress(): void {
  writeRaw(freshProgress());
}

/** Shell-persisted active tour (survives navigation and refresh). */
export function readTour(): ActiveTour | null {
  return readRaw().activeTour;
}

export function startTour(tourId: string): void {
  const p = readRaw();
  p.activeTour = { tourId, ix: 0 };
  writeRaw(p);
}

export function tourGoto(ix: number): void {
  const p = readRaw();
  if (!p.activeTour) return;
  p.activeTour = { ...p.activeTour, ix: Math.max(0, ix) };
  writeRaw(p);
}

export function endTour(): void {
  const p = readRaw();
  p.activeTour = null;
  writeRaw(p);
}

/** Record a module-level route visit (shell journal; module segment only, never
 * record ids). Powers exercise visit verification with real navigation
 * evidence from the app's own shell. Entries are `orgId:module`. */
export function recordLearnRouteVisit(orgId: string, pathname: string): void {
  const m = pathname.match(/^\/org\/[^/]+\/([a-z-]+)/);
  if (!m) return;
  const mod = m[1];
  if (!['home', 'work', 'cases', 'queue', 'production', 'studio', 'quality', 'inventory', 'equipment', 'academy'].includes(mod)) return;
  const p = readRaw();
  const key = `${orgId}:${mod}`;
  if (!p.visitedRoutes.includes(key)) {
    p.visitedRoutes.push(key);
    p.visitedRoutes = p.visitedRoutes.slice(-60);
    writeRaw(p);
  }
}

/** Exercise route ('/cases') counts as visited when the shell journaled the
 * matching module for this org (real navigation evidence). */
export function hasVisitedModule(orgId: string, route: string): boolean {
  const mod = route.replace(/^\//, '').split(/[?#]/)[0];
  if (!mod) return false;
  return readRaw().visitedRoutes.includes(`${orgId}:${mod}`);
}
