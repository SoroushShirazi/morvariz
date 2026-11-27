// MP21: localized deterministic copy for the laboratory copilot.
// The engine is local and template-based, so every sentence is an explicit,
// reviewable template. User-entered text is never echoed and retrieved content
// is only ever interpolated as data (already redacted/truncated by the caller).

namespace DentalLab.Application.AI;

public static class CopilotText
{
    public const string DefaultLang = "en";

    private static readonly Dictionary<string, (string En, string Fa, string Ar, string De)> Phrases = new(StringComparer.Ordinal)
    {
        // Titles
        ["title.caseSummary"] = ("Case summary", "خلاصه پرونده", "ملخص الحالة", "Fallzusammenfassung"),
        ["title.caseSearch"] = ("Case search", "جستجوی پرونده", "بحث الحالات", "Fallsuche"),
        ["title.production"] = ("Production status", "وضعیت تولید", "حالة الإنتاج", "Produktionsstatus"),
        ["title.quality"] = ("Quality records", "سوابق کیفیت", "سجلات الجودة", "Qualitätsdatensätze"),
        ["title.qualityPatterns"] = ("Quality pattern analysis", "تحلیل الگوی کیفیت", "تحليل أنماط الجودة", "Qualitätsmusteranalyse"),
        ["title.assets"] = ("Digital assets", "دارایی‌های دیجیتال", "الأصول الرقمية", "Digitale Dateien"),
        ["title.documents"] = ("Document intelligence", "هوش اسناد", "ذكاء المستندات", "Dokumenten-Intelligenz"),
        ["title.knowledgeAssistant"] = ("Knowledge assistant", "دستیار دانش", "مساعد المعرفة", "Wissensassistent"),
        ["title.forecast"] = ("Production forecast", "پیش‌بینی تولید", "توقع الإنتاج", "Produktionsprognose"),
        ["title.design"] = ("Design and revisions", "طراحی و نسخه‌ها", "التصميم والنسخ", "Design und Revisionen"),
        ["title.materials"] = ("Materials and lots", "مواد و بچ‌ها", "المواد والدفعات", "Materialien und Chargen"),
        ["title.equipment"] = ("Equipment", "تجهیزات", "المعدات", "Anlagen"),
        ["title.attention"] = ("Needs attention", "نیازمند توجه", "بحاجة إلى انتباه", "Benötigt Aufmerksamkeit"),
        ["title.navigation"] = ("Where to find it", "مسیر دسترسی", "مكان الوصول", "Wo zu finden"),
        ["title.capabilities"] = ("What I can answer", "قابلیت‌های من", "ما يمكنني الإجابة عنه", "Was ich beantworten kann"),
        ["title.workflow"] = ("Workflow intelligence", "هوش جریان کار", "ذكاء سير العمل", "Workflow-Intelligenz"),
        ["insight.queue-age-open"] = ("Open queue older than the measured completed-lifetime baseline", "صف باز قدیمی‌تر از مبنای اندازه‌گیری‌شدهٔ عمر تکمیل", "طابور مفتوح أقدم من خط الأساس المقاس لعمر الإكمال", "Offene Warteschlange älter als die gemessene Basis der Abschlussdauer"),
        ["insight.queue-age-inprogress"] = ("In-progress work older than the measured active-span baseline", "کار در حال انجام قدیمی‌تر از مبنای اندازه‌گیری‌شدهٔ بازهٔ فعال", "عمل قيد التنفيذ أقدم من خط الأساس المقاس للمدة النشطة", "Laufende Arbeit älter als die gemessene Basis der aktiven Dauer"),
        ["insight.blocked-work"] = ("Blocked tasks recorded", "کارهای مسدود ثبت‌شده", "مهام متوقفة مسجلة", "Blockierte Aufgaben erfasst"),
        ["insight.dependency-blocker"] = ("Incomplete dependencies are blocking downstream work", "وابستگی‌های ناتمام کار پایین‌دست را مسدود می‌کنند", "التبعيات غير المكتملة تعيق العمل اللاحق", "Unvollständige Abhängigkeiten blockieren nachgelagerte Arbeit"),
        ["insight.rework-recorded"] = ("Rework tasks recorded in the window", "کارهای دوباره‌کاری ثبت‌شده در بازه", "مهام إعادة العمل المسجلة في النافذة", "Nacharbeiten im Zeitraum erfasst"),
        ["insight.handoff-unclaimed"] = ("Design handoffs awaiting a receiving task", "تحویل‌های طراحی بدون کار دریافت‌کننده", "تسليمات التصميم بانتظار مهمة مستلمة", "Design-Übergaben ohne empfangende Aufgabe"),
        ["insight.quality-failures"] = ("Failed inspections recorded in the window", "بازرسی‌های ناموفق ثبت‌شده در بازه", "عمليات فحص فاشلة مسجلة في النافذة", "Fehlgeschlagene Prüfungen im Zeitraum"),
        ["insight.submitted-aging"] = ("Submitted cases older than the measured completion baseline", "پرونده‌های ارسال‌شده قدیمی‌تر از مبنای اندازه‌گیری‌شدهٔ تکمیل", "حالات مرسلة أقدم من خط الأساس المقاس للإكمال", "Eingereichte Fälle älter als die gemessene Abschlussbasis"),
        ["title.unknown"] = ("Not understood", "درخواست نامشخص", "طلب غير مفهوم", "Nicht verstanden"),

        // Answers
        ["answer.caseSummary"] = ("Case {0} is {1} with priority {2}.", "پرونده {0} در وضعیت {1} با اولویت {2} است.", "الحالة {0} بحالة {1} بأولوية {2}.", "Fall {0} ist {1} mit Priorität {2}."),
        ["answer.caseFacts"] = ("It has {0} restoration line(s), {1} linked asset(s), {2} production task(s) and {3} quality record(s).", "این پرونده {0} خط ترمیم، {1} دارایی پیوندشده، {2} کار تولیدی و {3} رکورد کیفیت دارد.", "تحتوي على {0} سطر ترميم و{1} أصلًا مرتبطًا و{2} مهمة إنتاج و{3} سجل جودة.", "Der Fall hat {0} Restaurationszeilen, {1} verknüpfte Dateien, {2} Produktionsaufgaben und {3} Qualitätsdatensätze."),
        ["answer.blockers"] = ("Recorded attention items: {0}", "موارد نیازمند توجه ثبت‌شده: {0}", "عناصر الانتباه المسجلة: {0}", "Erfasste Hinweise: {0}"),
        ["answer.caseNotFound"] = ("No accessible case matches that reference. Check the case number or your permissions.", "هیچ پروندهٔ قابل‌دسترسی با این مشخصات یافت نشد؛ شمارهٔ پرونده یا دسترسی خود را بررسی کنید.", "لا توجد حالة يمكن الوصول إليها بهذا المرجع. تحقق من رقم الحالة أو أذوناتك.", "Kein zugänglicher Fall entspricht dieser Referenz. Prüfen Sie Fallnummer oder Berechtigungen."),
        ["answer.caseMatches"] = ("{0} matching case(s) found.", "{0} پروندهٔ مطابق یافت شد.", "تم العثور على {0} حالة مطابقة.", "{0} passende Fälle gefunden."),
        ["answer.noCases"] = ("No accessible cases match that search.", "هیچ پروندهٔ قابل‌دسترسی با این جستجو مطابقت ندارد.", "لا توجد حالات يمكن الوصول إليها تطابق هذا البحث.", "Keine zugänglichen Fälle entsprechen dieser Suche."),
        ["answer.production"] = ("{0} production job(s) matched; {1} blocked.", "{0} کار تولیدی مطابق یافت شد؛ {1} مورد مسدود است.", "تم العثور على {0} مهمة إنتاج؛ {1} محظورة.", "{0} Produktionsaufgaben gefunden; {1} blockiert."),
        ["answer.productionNone"] = ("No production jobs match that filter.", "هیچ کار تولیدی با این فیلتر مطابقت ندارد.", "لا توجد مهام إنتاج تطابق هذا التصفية.", "Keine Produktionsaufgaben entsprechen diesem Filter."),
        ["answer.qualityCase"] = ("{0} inspection(s) and {1} active hold(s) are recorded for this case.", "برای این پرونده {0} بازرسی و {1} توقف فعال ثبت شده است.", "تم تسجيل {0} فحصًا و{1} تعليقًا نشطًا لهذه الحالة.", "Für diesen Fall sind {0} Prüfungen und {1} aktive Sperren erfasst."),
        ["answer.qualityOrg"] = ("{0} active hold(s) are recorded for this organization.", "برای این سازمان {0} توقف فعال ثبت شده است.", "تم تسجيل {0} تعليقًا نشطًا لهذه المؤسسة.", "Für diese Organisation sind {0} aktive Sperren erfasst."),
        ["answer.qualityPatterns"] = ("In the last 90 days, {0} inspection(s) were recorded and {1} recurring pattern(s) met the detection floor. Top observation item: {2}. Top NCR category: {3}. These are recorded associations, not a root cause.", "در ۹۰ روز اخیر {0} بازرسی ثبت شده و {1} الگوی تکرارشونده به حد تشخیص رسیده است. پرتکرارترین آیتم مشاهده: {2}. پرتکرارترین دستهٔ NCR: {3}. اینها ارتباط ثبت‌شده هستند، نه علت ریشه‌ای.", "خلال ٩٠ يومًا سُجلت {0} عملية فحص و{1} نمط متكرر بلغ حد الكشف. أكثر بند مشاهدة: {2}. أكثر فئة NCR: {3}. هذه ارتباطات مسجلة وليست سببًا جذريًا.", "In den letzten 90 Tagen wurden {0} Prüfung(en) erfasst und {1} wiederkehrende Muster erreichten die Erkennungsschwelle. Häufigstes Beobachtungselement: {2}. Häufigste NCR-Kategorie: {3}. Dies sind erfasste Zusammenhänge, keine Ursache."),
        ["answer.qualityPatternsNone"] = ("No recurring pattern met the detection floor in the last 90 days. This does not prove the absence of a quality issue.", "هیچ الگوی تکرارشونده‌ای در ۹۰ روز اخیر به حد تشخیص نرسید. این به معنای نبود مسئلهٔ کیفیت نیست.", "لم يبلغ أي نمط متكرر حد الكشف خلال ٩٠ يومًا. هذا لا يثبت غياب مشكلة جودة.", "In den letzten 90 Tagen erreichte kein wiederkehrendes Muster die Erkennungsschwelle. Das beweist nicht die Abwesenheit eines Qualitätsproblems."),
        ["answer.noInspections"] = ("No inspection is recorded. A missing inspection is not a pass.", "هیچ بازرسی‌ای ثبت نشده است؛ نبود بازرسی به معنای قبولی نیست.", "لا يوجد فحص مسجل. غياب الفحص لا يعني النجاح.", "Es ist keine Prüfung erfasst. Eine fehlende Prüfung ist kein Bestehen."),
        ["answer.assetsCase"] = ("{0} linked digital asset(s) are recorded for this case.", "برای این پرونده {0} دارایی دیجیتال پیوندشده ثبت شده است.", "تم تسجيل {0} أصل رقمي مرتبط لهذه الحالة.", "Für diesen Fall sind {0} verknüpfte digitale Dateien erfasst."),
        ["answer.assetsNone"] = ("No digital asset is recorded for this case.", "هیچ دارایی دیجیتالی برای این پرونده ثبت نشده است.", "لا يوجد أصل رقمي مسجل لهذه الحالة.", "Für diesen Fall ist keine digitale Datei erfasst."),
        ["answer.documents"] = ("{0} authorized document(s) matched; {1} verified and {2} awaiting review. Extract candidates are not verified knowledge.", "{0} سند مجاز مطابق یافت شد؛ {1} تأییدشده و {2} در انتظار بازبینی. مقادیر استخراج‌شده دانش تأییدشده نیستند.", "تم العثور على {0} مستند مصرح به؛ {1} موثق و{2} بانتظار المراجعة. الحقول المستخرجة ليست معرفة موثقة.", "{0} autorisierte Dokumente gefunden; {1} verifiziert und {2} wartend auf Prüfung. Extrahierte Felder sind kein verifiziertes Wissen."),
        ["answer.documentsNone"] = ("No authorized document matches that request.", "هیچ سند مجازی با این درخواست مطابقت ندارد.", "لا يوجد مستند مصرح به يطابق هذا الطلب.", "Kein autorisiertes Dokument entspricht dieser Anfrage."),
        ["answer.knowledgeAssistant"] = ("{0} authorized evidence excerpt(s) support this question; {1} verified. No generative model was used. Open the cited source before acting.", "{0} قطعهٔ شاهد مجاز این پرسش را پشتیبانی می‌کند؛ {1} تأییدشده. هیچ مدل مولد استفاده نشد. پیش از اقدام، منبع استنادشده را باز کنید.", "يدعم هذا السؤال {0} مقتطف دليل مصرح به؛ {1} موثق. لم يُستخدم نموذج توليدي. افتح المصدر المستشهد به قبل الإجراء.", "{0} autorisierte Evidenzauszüge stützen diese Frage; {1} verifiziert. Es wurde kein generatives Modell verwendet. Öffnen Sie die zitierte Quelle vor dem Handeln."),
        ["answer.knowledgeAssistantNone"] = ("No authorized source excerpt supports this question. Missing evidence is reported as missing, not answered from model knowledge.", "هیچ قطعهٔ شاهد مجازی این پرسش را پشتیبانی نمی‌کند. نبود شاهد به‌عنوان نبود گزارش می‌شود، نه پاسخ از دانش مدل.", "لا يوجد مقتطف مصدر مصرح به يدعم هذا السؤال. يُبلغ عن غياب الدليل كغياب ولا يُجاب من معرفة النموذج.", "Kein autorisierter Quellenauszug stützt diese Frage. Fehlende Evidenz wird als fehlend gemeldet, nicht aus Modellwissen beantwortet."),
        ["answer.forecast"] = ("{0} completed operations are estimated over the next {1} days (empirical range {2}-{3}). Readiness: {4}.", "برای {1} روز آینده حدود {0} عملیات تکمیل‌شده برآورد می‌شود (بازهٔ تجربی {2} تا {3}). آمادگی: {4}.", "يُقدَّر إنجاز {0} عملية خلال {1} يومًا (النطاق التجريبي {2}–{3}). الجاهزية: {4}.", "Für die nächsten {1} Tage werden etwa {0} abgeschlossene Vorgänge geschätzt (empirische Spanne {2}–{3}). Bereitschaft: {4}."),
        ["fact.target.completed_operations"] = ("Completed operations", "عملیات تکمیل‌شده", "عمليات مكتملة", "Abgeschlossene Vorgänge"),
        ["fact.target.submitted_cases"] = ("Submitted cases", "پرونده‌های ارسال‌شده", "حالات مرسلة", "Eingereichte Fälle"),
        ["fact.target.completed_cases"] = ("Completed cases", "پرونده‌های تکمیل‌شده", "حالات مكتملة", "Abgeschlossene Fälle"),
        ["fact.target.individual_remaining"] = ("Job remaining duration", "مدت باقی‌ماندهٔ کار", "المدة المتبقية للمهمة", "Restdauer Auftrag"),
        ["fact.target.delay_risk"] = ("Delay risk", "ریسک تأخیر", "مخاطر التأخر", "Verzögerungsrisiko"),
        ["fact.target.workcell_completions"] = ("Workcell completions", "تکمیل سلول کاری", "إنجاز خلية العمل", "Workcell-Fertigstellungen"),
        ["fact.forecast7d"] = ("7-day completed operations", "عملیات تکمیل‌شدهٔ ۷ روز", "عمليات مكتملة خلال ٧ أيام", "Abgeschlossene Vorgänge (7 Tage)"),
        ["fact.inspections"] = ("Inspections (90 days)", "بازرسی‌ها (۹۰ روز)", "عمليات الفحص (٩٠ يومًا)", "Prüfungen (90 Tage)"),
        ["fact.failedRate"] = ("Failed-inspection proportion", "نسبت بازرسی ناموفق", "نسبة الفحوصات الفاشلة", "Anteil fehlgeschlagener Prüfungen"),
        ["fact.patterns"] = ("Patterns meeting floor", "الگوهای رسیده به حد", "الأنماط البالغة الحد", "Muster über der Schwelle"),
        ["fact.topCriterion"] = ("Top observation item", "پرتکرارترین آیتم مشاهده", "أكثر بند مشاهدة", "Häufigstes Beobachtungselement"),
        ["fact.topNcr"] = ("Top NCR category", "پرتکرارترین دستهٔ NCR", "أكثر فئة NCR", "Häufigste NCR-Kategorie"),
        ["fact.rework"] = ("Rework tasks", "کارهای دوباره‌کاری", "مهام إعادة العمل", "Nacharbeitsaufgaben"),
        ["fact.delayDue"] = ("Jobs with recorded due dates", "کارهای دارای سررسید ثبت‌شده", "مهام بتاريخ استحقاق مسجل", "Aufträge mit erfasster Fälligkeit"),
        ["answer.forecastIndividual"] = ("Remaining duration for {0}: {1} hours (empirical range {2}–{3}).", "مدت باقی‌مانده برای {0}: {1} ساعت (بازهٔ تجربی {2} تا {3}).", "المدة المتبقية لـ {0}: {1} ساعة (النطاق التجريبي {2}–{3}).", "Restdauer für {0}: {1} Stunden (empirische Spanne {2}–{3})."),
        ["answer.forecastUnavailable"] = ("A forecast cannot be produced: {0}. No value was invented.", "پیش‌بینی ممکن نیست: {0}. هیچ مقداری ساخته نشد.", "لا يمكن إنتاج توقع: {0}. لم يتم اختراع أي قيمة.", "Eine Prognose ist nicht möglich: {0}. Es wurde kein Wert erfunden."),
        ["answer.forecastDelay"] = ("{0} active task(s) have recorded due dates; {1} are projected beyond the date at the baseline central estimate. Historical comparable miss rate: {2}.", "{0} کار فعال تاریخ سررسید ثبت‌شده دارد؛ {1} مورد با برآورد مرکزی مبنا از تاریخ فراتر می‌رود. نرخ تأخیر تاریخی قابل‌مقایسه: {2}.", "{0} مهمة نشطة لها تواريخ استحقاق مسجلة؛ {1} متوقع تجاوز التاريخ بالتقدير المركزي. معدل التأخر التاريخي المماثل: {2}.", "{0} aktive Aufgaben haben erfasste Fälligkeitsdaten; {1} überschreiten den Termin laut zentraler Basisschätzung. Historische Vergleichsrate: {2}."),
        ["answer.assetMeta"] = ("Asset {0} is version {1}, {2} bytes, type {3}.", "دارایی {0} نسخهٔ {1}، {2} بایت، نوع {3} است.", "الأصل {0} إصدار {1}، {2} بايت، النوع {3}.", "Datei {0} ist Version {1}, {2} Bytes, Typ {3}."),
        ["answer.materials"] = ("{0} material movement(s) are recorded.", "{0} گردش مواد ثبت شده است.", "تم تسجيل {0} حركة مواد.", "{0} Materialbewegungen erfasst."),
        ["answer.materialsNone"] = ("No material movement is recorded for this case.", "هیچ گردش موادی برای این پرونده ثبت نشده است.", "لا توجد حركة مواد مسجلة لهذه الحالة.", "Für diesen Fall ist keine Materialbewegung erfasst."),
        ["answer.equipment"] = ("{0} equipment record(s) matched.", "{0} رکورد تجهیزات مطابق یافت شد.", "تم العثور على {0} سجل معدات.", "{0} Anlagendatensätze gefunden."),
        ["answer.equipmentNone"] = ("No equipment record matched.", "هیچ رکورد تجهیزاتی مطابقت نداشت.", "لا يوجد سجل معدات مطابق.", "Kein Anlagendatensatz entspricht."),
        ["answer.workflow"] = ("{0} active production task(s); {1} currently blocked; {2} evidence-backed insight(s) in the selected window.", "{0} کار تولید فعال؛ {1} مورد مسدود؛ {2} یافتهٔ مستند در بازهٔ انتخابی.", "{0} مهمة إنتاج نشطة؛ {1} متوقفة حالياً؛ {2} نتيجة مدعومة بالأدلة في النافذة المحددة.", "{0} aktive Produktionsaufgaben; {1} derzeit blockiert; {2} evidenzbasierte Hinweise im gewählten Zeitraum."),
        ["answer.workflowNone"] = ("No production task is recorded in the selected window. Nothing was inferred.", "هیچ کار تولیدی در بازهٔ انتخابی ثبت نشده است؛ چیزی استنتاج نشد.", "لا توجد مهمة إنتاج مسجلة في النافذة المحددة؛ لم يتم استنتاج أي شيء.", "Im gewählten Zeitraum ist keine Produktionsaufgabe erfasst; es wurde nichts abgeleitet."),
        ["answer.attention"] = ("{0} open case(s), {1} blocked production job(s), {2} active quality hold(s).", "{0} پروندهٔ باز، {1} کار تولیدی مسدود و {2} توقف کیفیت فعال.", "{0} حالة مفتوحة، {1} مهمة إنتاج محظورة، {2} تعليق جودة نشط.", "{0} offene Fälle, {1} blockierte Produktionsaufgaben, {2} aktive Qualitätssperren."),
        ["answer.navigation"] = ("Open {0} from the main menu.", "بخش {0} را از منوی اصلی باز کنید.", "افتح {0} من القائمة الرئيسية.", "Öffnen Sie {0} über das Hauptmenü."),
        ["answer.capabilities"] = ("This is a deterministic, read-only copilot. I answer the listed intents from authorized records; no external model is configured.", "این دستیار قطعی و فقط‌خواندنی است. به پرسش‌های فهرست‌شده از رکوردهای مجاز پاسخ می‌دهم؛ هیچ مدل بیرونی پیکربندی نشده است.", "هذا مساعد حتمي للقراءة فقط. أجيب عن النوايا المدرجة من السجلات المصرح بها؛ لا يوجد نموذج خارجي مهيأ.", "Dies ist ein deterministischer, schreibgeschützter Copilot. Ich beantworte die aufgeführten Absichten aus autorisierten Datensätzen; kein externes Modell ist konfiguriert."),
        ["answer.capabilitiesLlm"] = ("This is a read-only copilot grounded in authorized records. A local language model ({0}) rephrases verified facts over a loopback connection, and each composed answer is checked against those facts before display; no external model is used.", "این دستیار فقط‌خواندنی است و پاسخ‌ها را از رکوردهای مجاز می‌سازد. یک مدل زبانی محلی ({0}) حقایق تأییدشده را از طریق حلقهٔ محلی بازنویسی می‌کند و هر پاسخ پیش از نمایش با همان حقایق بررسی می‌شود؛ هیچ مدل بیرونی استفاده نمی‌شود.", "هذا مساعد للقراءة فقط يستند إلى السجلات المصرح بها. يعيد نموذج لغوي محلي ({0}) صياغة الحقائق الموثقة عبر اتصال محلي، وتُفحص كل إجابة مركبة مقابل تلك الحقائق قبل عرضها؛ لا يُستخدم نموذج خارجي.", "Dies ist ein schreibgeschützter, auf autorisierte Datensätze gestützter Copilot. Ein lokales Sprachmodell ({0}) formuliert verifizierte Fakten über Loopback um, und jede zusammengesetzte Antwort wird vor der Anzeige gegen diese Fakten geprüft; kein externes Modell wird verwendet."),
        ["answer.capabilitiesExternal"] = ("This is a read-only copilot grounded in authorized records. An external model ({0}) writes answers from minimized verified facts only after your explicit consent, and each answer is checked against those facts.", "این دستیار فقط‌خواندنی است و پاسخ‌ها را از رکوردهای مجاز می‌سازد. یک مدل بیرونی ({0}) فقط پس از رضایت صریح شما پاسخ را از حقایق تأییدشدهٔ کمینه‌شده می‌نویسد و هر پاسخ با همان حقایق بررسی می‌شود.", "هذا مساعد للقراءة فقط يستند إلى السجلات المصرح بها. يكتب نموذج خارجي ({0}) الإجابات من الحقائق الموثقة والمختصرة بعد موافقتك الصريحة فقط، وتُفحص كل إجابة مقابل تلك الحقائق.", "Dies ist ein schreibgeschützter, auf autorisierte Datensätze gestützter Copilot. Ein externes Modell ({0}) schreibt Antworten aus minimierten verifizierten Fakten nur nach Ihrer ausdrücklichen Zustimmung, und jede Antwort wird gegen diese Fakten geprüft."),
        ["answer.unknown"] = ("I could not match that to an available capability. No data was retrieved.", "این درخواست با قابلیت موجودی مطابقت نداشت؛ هیچ داده‌ای بازیابی نشد.", "لم أتمكن من مطابقة ذلك بقدرة متاحة. لم يتم استرجاع أي بيانات.", "Ich konnte das keiner verfügbaren Funktion zuordnen. Es wurden keine Daten abgerufen."),
        ["answer.contextUnverified"] = ("The supplied context could not be verified; the answer uses organization-wide scope only.", "زمینهٔ ارسالی تأیید نشد؛ پاسخ فقط از دامنهٔ سازمان استفاده می‌کند.", "تعذر التحقق من السياق المقدم؛ تستخدم الإجابة نطاق المؤسسة فقط.", "Der übergebene Kontext konnte nicht verifiziert werden; die Antwort nutzt nur den Organisationsbereich."),
        ["answer.permission"] = ("This capability requires the {0} permission, which your membership does not have.", "این قابلیت به دسترسی {0} نیاز دارد که عضویت شما آن را ندارد.", "تتطلب هذه القدرة إذن {0} غير المتوفر لعضويتك.", "Diese Funktion erfordert die Berechtigung {0}, die Ihre Mitgliedschaft nicht hat."),
        ["answer.missingContext"] = ("Provide a case number or open the copilot from a case to use this capability.", "برای استفاده از این قابلیت، شمارهٔ پرونده را وارد کنید یا دستیار را از داخل پرونده باز کنید.", "أدخل رقم حالة أو افتح المساعد من داخل حالة لاستخدام هذه القدرة.", "Geben Sie eine Fallnummer an oder öffnen Sie den Copilot aus einem Fall."),
        ["answer.feedback"] = ("Feedback recorded.", "بازخورد ثبت شد.", "تم تسجيل الملاحظات.", "Feedback erfasst."),
        ["answer.noData"] = ("No authorized record matched. Nothing was inferred.", "هیچ رکورد مجازی مطابقت نداشت و هیچ چیزی استنتاج نشد.", "لم يطابق أي سجل مصرح به ولم يتم استنتاج شيء.", "Kein autorisierter Datensatz entsprach. Es wurde nichts abgeleitet."),
        ["answer.retrievalFailed"] = ("The records could not be retrieved right now. Open the source screen and try again.", "در حال حاضر رکوردها بازیابی نشدند؛ صفحهٔ منبع را باز کنید و دوباره تلاش کنید.", "تعذر استرجاع السجلات الآن. افتح شاشة المصدر وحاول مرة أخرى.", "Die Datensätze konnten gerade nicht abgerufen werden. Öffnen Sie den Quellbildschirm und versuchen Sie es erneut."),
        ["answer.clinicalRefusal"] = ("I can't help with diagnosis or treatment decisions. I provide operational summaries from your lab records only — case status, production, quality holds and schedules. Please consult a licensed clinician for clinical advice.", "نمی‌توانم در تصمیم‌های تشخیص یا درمان کمک کنم. من فقط خلاصه‌های عملیاتی از رکوردهای آزمایشگاه شما ارائه می‌دهم — وضعیت پرونده، تولید، توقف‌های کیفیت و زمان‌بندی. برای مشاورهٔ بالینی به پزشک دارای مجوز مراجعه کنید.", "لا يمكنني المساعدة في قرارات التشخيص أو العلاج. أقدم ملخصات تشغيلية من سجلات مختبرك فقط — حالة الحالات والإنتاج وتعليقات الجودة والجداول. استشر طبيبًا مرخصًا للحصول على مشورة سريرية.", "Ich kann bei Diagnose- oder Behandlungsentscheidungen nicht helfen. Ich liefere nur operative Zusammenfassungen aus Ihren Labordatensätzen — Fallstatus, Produktion, Qualitätssperren und Termine. Bitte wenden Sie sich für klinische Beratung an eine zugelassene Fachperson."),

        // Fact labels
        ["label.status"] = ("Status", "وضعیت", "الحالة", "Status"),
        ["label.priority"] = ("Priority", "اولویت", "الأولوية", "Priorität"),
        ["label.due"] = ("Due", "موعد", "الاستحقاق", "Fällig"),
        ["label.clinic"] = ("Clinic", "کلینیک", "العيادة", "Klinik"),
        ["label.teeth"] = ("Teeth with records", "دندان‌های دارای رکورد", "أسنان لها سجلات", "Zähne mit Einträgen"),
        ["label.restorations"] = ("Restorations", "ترمیم‌ها", "الترميمات", "Restaurationen"),
        ["label.assets"] = ("Assets", "دارایی‌ها", "الأصول", "Dateien"),
        ["label.production"] = ("Production", "تولید", "الإنتاج", "Produktion"),
        ["label.blocked"] = ("Blocked", "مسدود", "محظور", "Blockiert"),
        ["label.quality"] = ("Quality", "کیفیت", "الجودة", "Qualität"),
        ["label.holds"] = ("Active holds", "توقف‌های فعال", "التعليقات النشطة", "Aktive Sperren"),
        ["label.materials"] = ("Materials", "مواد", "المواد", "Materialien"),
        ["label.documentFamily"] = ("Family", "خانوادهٔ سند", "عائلة المستند", "Dokumentfamilie"),
        ["label.documentRevision"] = ("Declared revision", "ویرایش اعلام‌شده", "الإصدار المعلن", "Angegebene Revision"),
        ["label.documentVerification"] = ("Verification", "تأیید", "التحقق", "Verifizierung"),
        ["label.shipments"] = ("Shipments", "مرسوله‌ها", "الشحنات", "Sendungen"),
        ["label.designPin"] = ("Pinned design", "طراحی پین‌شده", "التصميم المثبت", "Fixiertes Design"),
        ["label.lastActivity"] = ("Last activity", "آخرین فعالیت", "آخر نشاط", "Letzte Aktivität"),
        ["label.workcell"] = ("Workcell", "سلول کاری", "خلية العمل", "Arbeitszelle"),
        ["label.equipment"] = ("Equipment", "تجهیز", "المعدات", "Anlage"),
        ["label.job"] = ("Job", "کار", "المهمة", "Aufgabe"),
        ["label.case"] = ("Case", "پرونده", "الحالة", "Fall"),
        ["label.quantity"] = ("Quantity", "مقدار", "الكمية", "Menge"),
        ["label.lot"] = ("Lot", "بچ", "الدفعة", "Charge"),
        ["label.expiry"] = ("Expiry", "انقضا", "الانتهاء", "Ablauf"),
        ["label.type"] = ("Type", "نوع", "النوع", "Typ"),
        ["label.location"] = ("Location", "محل", "الموقع", "Standort"),
        ["label.calibrationDue"] = ("Calibration due", "موعد کالیبراسیون", "استحقاق المعايرة", "Kalibrierung fällig"),
        ["label.version"] = ("Version", "نسخه", "الإصدار", "Version"),
        ["label.size"] = ("Size", "اندازه", "الحجم", "Größe"),
        ["label.created"] = ("Created", "ایجاد", "أُنشئ", "Erstellt"),
        ["label.operation"] = ("Current operation", "عملیات جاری", "العملية الحالية", "Aktueller Vorgang"),
        ["label.blocker"] = ("Recorded blocker", "مانع ثبت‌شده", "العائق المسجل", "Erfasste Blockade"),
        ["label.workflowActive"] = ("Active tasks", "کارهای فعال", "المهام النشطة", "Aktive Aufgaben"),
        ["label.workflowBlocked"] = ("Blocked tasks", "کارهای مسدود", "المهام المتوقفة", "Blockierte Aufgaben"),
        ["label.workflowInsights"] = ("Insights", "یافته‌ها", "النتائج", "Hinweise"),
        ["unit.task"] = ("task", "کار", "مهمة", "Aufgabe"),
        ["unit.tasks"] = ("tasks", "کار", "مهام", "Aufgaben"),
        ["unit.edge"] = ("edge", "یال", "حافة", "Kante"),
        ["unit.edges"] = ("edges", "یال", "حواف", "Kanten"),
        ["unit.hours"] = ("h", "ساعت", "ساعة", "Std."),
        ["unit.percent"] = ("%", "%", "%", "%"),

        // Limitations
        ["limit.records"] = ("Answers use currently persisted records only; open the source record to confirm.", "پاسخ‌ها فقط از رکوردهای ثبت‌شدهٔ کنونی استفاده می‌کنند؛ برای تأیید، رکورد منبع را باز کنید.", "تستخدم الإجابات السجلات المحفوظة حاليًا فقط؛ افتح السجل المصدر للتأكيد.", "Antworten nutzen nur aktuell gespeicherte Datensätze; öffnen Sie den Quelldatensatz zur Bestätigung."),
        ["limit.clinical"] = ("Operational assistance only; this is not a clinical decision or a design/quality approval.", "فقط کمک عملیاتی است؛ تصمیم بالینی یا تأیید طراحی/کیفیت نیست.", "مساعدة تشغيلية فقط؛ ليست قرارًا سريريًا أو موافقة تصميم/جودة.", "Nur operative Unterstützung; keine klinische Entscheidung oder Design-/Qualitätsfreigabe."),
        ["limit.noExternal"] = ("This answer was assembled by the local deterministic engine; no external model or network call was made for it.", "این پاسخ با موتور قطعی محلی ساخته شده است؛ برای همین پاسخ هیچ مدل بیرونی یا فراخوانی شبکه انجام نشده است.", "أُعدّت هذه الإجابة بالمحرك الحتمي المحلي؛ لم يُستخدم نموذج خارجي ولم يُجرَ اتصال شبكة لهذه الإجابة.", "Diese Antwort wurde von der lokalen deterministischen Engine erstellt; für sie wurde kein externes Modell und kein Netzwerkaufruf verwendet."),
        ["limit.localLlm"] = ("This answer was rephrased by the local language model from the verified facts above; the model runs over a loopback connection, so no data leaves this machine, and the wording was checked against those facts.", "این پاسخ را مدل زبانی محلی از روی همان حقایق تأییدشده بازنویسی کرده است؛ مدل فقط از طریق حلقهٔ محلی اجرا می‌شود، داده‌ای از دستگاه بیرون نمی‌رود و جمله‌بندی با همان حقایق بررسی شده است.", "أعادت صياغة هذه الإجابة نموذج لغوي محلي من الحقائق الموثقة أعلاه؛ يعمل النموذج عبر اتصال محلي فقط، فلا تغادر أي بيانات هذا الجهاز، وقد فُحصت الصياغة مقابل تلك الحقائق.", "Diese Antwort wurde vom lokalen Sprachmodell aus den oben verifizierten Fakten umformuliert; das Modell läuft nur über Loopback, es verlassen keine Daten dieses Gerät, und die Formulierung wurde gegen diese Fakten geprüft."),
        ["limit.externalModel"] = ("This answer was written by an external model from the minimized verified facts, after your explicit consent; the wording was checked against those facts.", "این پاسخ را مدل بیرونی پس از رضایت صریح شما از روی حقایق تأییدشدهٔ کمینه‌شده نوشته است؛ جمله‌بندی با همان حقایق بررسی شده است.", "كتب هذه الإجابة نموذج خارجي من الحقائق الموثقة والمختصرة بعد موافقتك الصريحة؛ فُحصت الصياغة مقابل تلك الحقائق.", "Diese Antwort wurde von einem externen Modell aus den minimierten verifizierten Fakten geschrieben, nach Ihrer ausdrücklichen Zustimmung; die Formulierung wurde gegen diese Fakten geprüft."),
        ["limit.composition"] = ("The model's wording could not be verified against the source facts, so the verified template answer is shown instead.", "جمله‌بندی مدل با حقایق منبع تأیید نشد؛ به‌جای آن، پاسخ قالبیِ تأییدشده نمایش داده می‌شود.", "تعذر التحقق من صياغة النموذج مقابل حقائق المصدر؛ لذلك تُعرض الإجابة القالبية الموثقة بدلًا منها.", "Die Formulierung des Modells konnte nicht gegen die Quellfakten geprüft werden; daher wird die verifizierte Vorlagenantwort angezeigt."),
        ["limit.registry"] = ("Equipment status is registry data, not live machine telemetry.", "وضعیت تجهیزات دادهٔ ثبت‌شده است، نه تله‌متری زندهٔ دستگاه.", "حالة المعدات بيانات سجل وليست قياسًا حيًا للجهاز.", "Der Anlagenstatus ist Registerdaten, keine Live-Telemetrie."),
        ["limit.missing"] = ("A missing record is reported as missing, never as a positive result.", "رکورد غایب به‌عنوان غایب گزارش می‌شود، هرگز به‌عنوان نتیجهٔ مثبت.", "يُبلغ عن السجل الغائب كغائب، وليس نتيجة إيجابية.", "Ein fehlender Datensatz wird als fehlend gemeldet, nie als positives Ergebnis."),
        ["limit.redaction"] = ("Patient reference is withheld from assistant answers.", "مرجع بیمار از پاسخ‌های دستیار حذف می‌شود.", "يُحجب مرجع المريض من إجابات المساعد.", "Die Patientenreferenz wird aus Copilot-Antworten zurückgehalten."),
        ["limit.permission"] = ("Sections without permission are omitted server-side, not hidden by the browser.", "بخش‌های بدون دسترسی در سرور حذف می‌شوند، نه در مرورگر پنهان.", "تُحذف الأقسام غير المصرح بها من الخادم ولا يخفيها المتصفح.", "Bereiche ohne Berechtigung werden serverseitig ausgelassen, nicht im Browser versteckt."),
        ["limit.workflow"] = ("Workflow intelligence is read-only: it observes persisted records and never changes a task, case, assignment, or priority.", "هوش جریان کار فقط خواندنی است: رکوردهای ذخیره‌شده را مشاهده می‌کند و هرگز کار، پرونده، تخصیص یا اولویت را تغییر نمی‌دهد.", "ذكاء سير العمل للقراءة فقط: يراقب السجلات المحفوظة ولا يغير أي مهمة أو حالة أو إسناد أو أولوية.", "Workflow-Intelligenz ist schreibgeschützt: sie beobachtet gespeicherte Datensätze und ändert keine Aufgabe, keinen Fall, keine Zuweisung und keine Priorität."),
        ["limit.workflowBounded"] = ("The analysis is bounded to the most recent rows; the response discloses the cap.", "تحلیل به جدیدترین رکوردها محدود است و سقف آن در پاسخ اعلام می‌شود.", "يقتصر التحليل على أحدث السجلات ويُعلن الحد في الاستجابة.", "Die Analyse ist auf die neuesten Datensätze begrenzt; die Antwort nennt das Limit."),
        ["limit.workflowNoSla"] = ("No SLA, target, or capacity limit is invented. Values are observations, not violations.", "هیچ SLA، هدف یا سقف ظرفیتی ساخته نمی‌شود؛ مقادیر مشاهده‌اند، نه تخلف.", "لا يتم اختراع أي اتفاقية مستوى خدمة أو هدف أو حد سعة؛ القيم ملاحظات وليست مخالفات.", "Es werden keine SLA, Ziele oder Kapazitätsgrenzen erfunden; Werte sind Beobachtungen, keine Verstöße."),
        ["limit.workflowBlockedAge"] = ("Blocked-task age is unavailable because no block-entry timestamp is persisted.", "سن کار مسدود در دسترس نیست زیرا زمان ورود به وضعیت مسدود ذخیره نمی‌شود.", "عمر المهمة المتوقفة غير متاح لأن وقت الدخول إلى حالة التوقف غير محفوظ.", "Das Alter blockierter Aufgaben ist nicht verfügbar, weil kein Zeitstempel für den Blockiereintritt gespeichert wird."),
        ["limit.workflowHandoff"] = ("Handoff completion duration is unavailable; only creation time and current status are persisted.", "مدت تکمیل تحویل در دسترس نیست؛ فقط زمان ایجاد و وضعیت فعلی ذخیره می‌شود.", "مدة إكمال التسليم غير متاحة؛ يتم حفظ وقت الإنشاء والحالة الحالية فقط.", "Die Dauer des Übergabeabschlusses ist nicht verfügbar; nur Erstellungszeit und aktueller Status sind gespeichert."),
        ["limit.documents"] = ("Document answers use persisted keyword-indexed text. No OCR, semantic index, or external model is configured; extracted candidates are not verified knowledge.", "پاسخ‌های اسناد از متن نمایه‌شدهٔ کلیدواژه‌ای ذخیره‌شده استفاده می‌کنند. هیچ OCR، نمایهٔ معنایی یا مدل بیرونی پیکربندی نشده است؛ مقادیر استخراج‌شده دانش تأییدشده نیستند.", "تستخدم إجابات المستندات النص المفهرس بالكلمات المفتاحية. لا يوجد OCR أو فهرس دلالي أو نموذج خارجي مهيأ؛ الحقول المستخرجة ليست معرفة موثقة.", "Dokumentantworten nutzen gespeicherten, stichwortindizierten Text. Es sind kein OCR, kein semantischer Index und kein externes Modell konfiguriert; extrahierte Felder sind kein verifiziertes Wissen."),
        ["limit.knowledgeAssistant"] = ("Answers are verbatim evidence excerpts selected by keyword retrieval. Verification status, revision and page are shown per citation; a source label or ranking is not approval.", "پاسخ‌ها قطعه‌های شاهد عیناً بازیابی‌شده با کلیدواژه هستند. وضعیت تأیید، ویرایش و صفحه برای هر استناد نمایش داده می‌شود؛ برچسب یا رتبهٔ منبع به معنای تأیید نیست.", "الإجابات مقتطفات دليل حرفية مختارة بالكلمات المفتاحية. تُعرض حالة التحقق والإصدار والصفحة لكل استشهاد؛ وسم المصدر أو ترتيبه ليس موافقة.", "Antworten sind wörtliche, per Stichwort gefundene Evidenzauszüge. Verifizierungsstatus, Revision und Seite werden je Zitat angezeigt; Quellenlabel oder Ranking sind keine Freigabe."),
        ["limit.forecast"] = ("Forecasting uses deterministic historical baselines only: no trained ML model, no LLM calculation, no invented SLA or capacity, and empirical ranges are not formal guarantees.", "پیش‌بینی فقط از مبناهای تاریخی قطعی استفاده می‌کند: هیچ مدل یادگیری ماشین آموزش‌دیده، محاسبهٔ LLM، SLA یا ظرفیت ساختگی وجود ندارد و بازه‌های تجربی تضمین رسمی نیستند.", "يستخدم التنبؤ خطوط أساس تاريخية حتمية فقط: لا يوجد نموذج تعلم آلي مدرب أو حساب LLM أو اتفاقية مستوى خدمة أو سعة مختلقة، والنطاقات التجريبية ليست ضمانات رسمية.", "Die Prognose nutzt ausschließlich deterministische historische Baselines: kein trainiertes ML-Modell, keine LLM-Berechnung, keine erfundene SLA oder Kapazität; empirische Spannen sind keine formalen Garantien."),
        ["limit.quality"] = ("Quality answers use persisted inspections, holds and nonconformance records; no clinical judgment is made.", "پاسخ‌های کیفیت از بازرسی‌ها، توقف‌ها و عدم‌انطباق‌های ثبت‌شده استفاده می‌کنند؛ هیچ داوری بالینی انجام نمی‌شود.", "تستخدم إجابات الجودة عمليات الفحص والتوقفات وعدم المطابقة المسجلة؛ لا يتم إصدار حكم سريري.", "Qualitätsantworten nutzen erfasste Prüfungen, Sperren und Nichtkonformitäten; es wird kein klinisches Urteil gefällt."),
        ["limit.qualityPatterns"] = ("Quality patterns are deterministic counts and proportions over free-text categories and observation items; no clinical threshold, causal claim, or generative model is used.", "الگوهای کیفیت شمارش و نسبت قطعی روی دسته‌ها و آیتم‌های مشاهدهٔ متنی هستند؛ هیچ آستانهٔ بالینی، ادعای علیت یا مدل مولد استفاده نمی‌شود.", "أنماط الجودة عدّ ونسب حتمية على الفئات والنصوص الحرة؛ لا يوجد حد سريري أو ادعاء سببية أو نموذج توليدي.", "Qualitätsmuster sind deterministische Zählungen und Anteile über Freitextkategorien und Beobachtungselemente; kein klinischer Schwellenwert, keine Kausalaussage, kein generatives Modell."),
        ["limit.session"] = ("Conversation is held in this browser session only and is not persisted.", "گفتگو فقط در همین نشست مرورگر نگه داشته می‌شود و ذخیره نمی‌شود.", "تُحفظ المحادثة في جلسة المتصفح هذه فقط ولا تُخزن.", "Die Unterhaltung wird nur in dieser Browsersitzung gehalten und nicht gespeichert."),
        ["limit.budget"] = ("AI usage budget reached: this answer uses the deterministic template only and no model was called. Try again after the budget window resets.", "سقف مصرف هوش مصنوعی تکمیل شد: این پاسخ فقط از قالب قطعی استفاده می‌کند و هیچ مدلی فراخوانی نشد. پس از بازنشانی بازهٔ مصرف دوباره تلاش کنید.", "تم بلوغ حد استخدام الذكاء الاصطناعي: تستخدم هذه الإجابة القالب الحتمي فقط ولم يتم استدعاء أي نموذج. حاول مرة أخرى بعد إعادة تعيين نافذة الاستخدام.", "KI-Nutzungsbudget erreicht: Diese Antwort nutzt nur die deterministische Vorlage; es wurde kein Modell aufgerufen. Versuchen Sie es nach dem Zurücksetzen des Budgetfensters erneut."),
        ["limit.provider"] = ("The language model was unavailable, so this answer uses the deterministic template only. The failure was recorded for the operator; no action is needed from you.", "مدل زبانی در دسترس نبود؛ این پاسخ فقط از قالب قطعی استفاده می‌کند. این خطا برای راهبر ثبت شد؛ اقدامی از سوی شما لازم نیست.", "تعذر الوصول إلى النموذج اللغوي؛ تستخدم هذه الإجابة القالب الحتمي فقط. سُجل العطل للمشغّل ولا يلزم منك أي إجراء.", "Das Sprachmodell war nicht verfügbar; diese Antwort nutzt nur die deterministische Vorlage. Der Fehler wurde für den Betreiber protokolliert; Sie müssen nichts tun."),
        ["cap.description"] = ("Read-only answer from persisted, permission-scoped records.", "پاسخ فقط‌خواندنی از رکوردهای ثبت‌شده و محدود به دسترسی شما.", "إجابة للقراءة فقط من سجلات محفوظة ومقيدة بالأذونات.", "Schreibgeschützte Antwort aus gespeicherten, berechtigungsbeschränkten Datensätzen."),
        ["cap.available"] = ("Available", "در دسترس", "متاحة", "Verfügbar"),
        ["cap.unavailable"] = ("Permission required: {0}", "نیازمند دسترسی: {0}", "مطلوب إذن: {0}", "Berechtigung erforderlich: {0}"),

        // Suggestions
        ["sug.summarizeCase"] = ("Summarize this case", "این پرونده را خلاصه کن", "لخص هذه الحالة", "Diesen Fall zusammenfassen"),
        ["sug.blockedJobs"] = ("Which production jobs are blocked?", "کدام کارهای تولیدی مسدود هستند؟", "أي مهام الإنتاج محظورة؟", "Welche Produktionsaufgaben sind blockiert?"),
        ["sug.quality"] = ("Show the quality records for this case", "سوابق کیفیت این پرونده را نشان بده", "اعرض سجلات الجودة لهذه الحالة", "Qualitätsdatensätze dieses Falls anzeigen"),
        ["sug.qualityPatterns"] = ("Show recurring quality patterns", "الگوهای تکرارشوندهٔ کیفیت را نشان بده", "اعرض أنماط الجودة المتكررة", "Wiederkehrende Qualitätsmuster anzeigen"),
        ["sug.assets"] = ("Find the manufacturing files for this case", "فایل‌های ساخت این پرونده را پیدا کن", "اعثر على ملفات التصنيع لهذه الحالة", "Fertigungsdateien dieses Falls finden"),
        ["sug.documents"] = ("Find manufacturer documents for a product", "اسناد سازنده برای یک محصول را پیدا کن", "اعثر على مستندات الشركة المصنعة لمنتج", "Herstellerdokumente für ein Produkt finden"),
        ["sug.knowledgeAssistant"] = ("What does the manual say about sintering temperature?", "کتابچه دربارهٔ دمای سینتر چه می‌گوید؟", "ماذا يقول الدليل عن درجة حرارة التلبيد؟", "Was sagt das Handbuch zur Sintertemperatur?"),
        ["sug.forecast"] = ("Forecast production volume for the next week", "حجم تولید هفتهٔ آینده را پیش‌بینی کن", "توقع حجم الإنتاج للأسبوع القادم", "Produktionsvolumen für die nächste Woche prognostizieren"),
        ["sug.materials"] = ("Which material lots are linked to this case?", "کدام بچ‌های مواد به این پرونده مرتبط‌اند؟", "أي دفعات مواد مرتبطة بهذه الحالة؟", "Welche Materialchargen sind mit diesem Fall verknüpft?"),
        ["sug.attention"] = ("What needs attention today?", "امروز چه چیزی نیازمند توجه است؟", "ما الذي يحتاج إلى انتباه اليوم؟", "Was benötigt heute Aufmerksamkeit?"),
        ["sug.capabilities"] = ("What can you do?", "چه کارهایی می‌توانی انجام دهی؟", "ماذا يمكنك أن تفعل؟", "Was kannst du tun?"),
        ["sug.workflow"] = ("Where is work accumulating?", "کار کجا انباشته می‌شود؟", "أين يتراكم العمل؟", "Wo sammelt sich Arbeit an?"),
        ["sug.navigation"] = ("Where do I find material lots?", "بچ‌های مواد کجا هستند؟", "أين أجد دفعات المواد؟", "Wo finde ich Materialchargen?"),

        // Status / priority values
        ["status.Draft"] = ("Draft", "پیش‌نویس", "مسودة", "Entwurf"),
        ["status.Submitted"] = ("Submitted", "ارسال‌شده", "مُرسلة", "Eingereicht"),
        ["status.Accepted"] = ("Accepted", "پذیرفته‌شده", "مقبولة", "Angenommen"),
        ["status.Rejected"] = ("Rejected", "ردشده", "مرفوضة", "Abgelehnt"),
        ["status.Completed"] = ("Completed", "تکمیل‌شده", "مكتملة", "Abgeschlossen"),
        ["status.Cancelled"] = ("Cancelled", "لغوشده", "ملغاة", "Storniert"),
        ["status.Active"] = ("Active", "فعال", "نشط", "Aktiv"),
        ["status.Inactive"] = ("Inactive", "غیرفعال", "غير نشط", "Inaktiv"),
        ["status.Blocked"] = ("Blocked", "مسدود", "محظورة", "Blockiert"),
        ["status.InProgress"] = ("In progress", "در حال انجام", "قيد التنفيذ", "In Bearbeitung"),
        ["status.Pending"] = ("Pending", "در انتظار", "معلّقة", "Ausstehend"),
        ["status.Done"] = ("Done", "انجام‌شده", "منجزة", "Erledigt"),
        ["status.Pass"] = ("Pass", "قبول", "ناجح", "Bestanden"),
        ["status.Fail"] = ("Fail", "رد", "فاشل", "Nicht bestanden"),
        ["status.Open"] = ("Open", "باز", "مفتوح", "Offen"),
        ["status.Released"] = ("Released", "آزادشده", "مُفرج عنها", "Freigegeben"),
        ["status.OutOfService"] = ("Out of service", "خارج از سرویس", "خارج الخدمة", "Außer Betrieb"),
        ["status.Retired"] = ("Retired", "بازنشسته", "متقاعدة", "Außer Betrieb genommen"),
        ["priority.Normal"] = ("Normal", "عادی", "عادي", "Normal"),
        ["priority.Rush"] = ("Rush", "فوری", "مستعجل", "Eilig"),
        ["priority.High"] = ("High", "بالا", "مرتفع", "Hoch"),
        ["priority.Urgent"] = ("Urgent", "فوری", "عاجل", "Dringend"),
        ["blocker.task.blocked"] = ("Task blocked", "کار مسدود", "المهمة محظورة", "Aufgabe blockiert"),
        ["blocker.quality.hold-active"] = ("Active quality hold", "توقف کیفیت فعال", "تعليق جودة نشط", "Aktive Qualitätssperre"),
        ["blocker.quality.failed-without-rework"] = ("Failed inspection without rework", "بازرسی ردشده بدون دوباره‌کاری", "فحص فاشل دون إعادة عمل", "Fehlgeschlagene Prüfung ohne Nacharbeit"),
        ["blocker.handoff.missing"] = ("Design handoff missing", "تحویل طراحی موجود نیست", "تسليم التصميم مفقود", "Designübergabe fehlt"),
        ["blocker.handoff.newer-version"] = ("Newer design version available", "نسخهٔ جدیدتر طراحی موجود است", "إصدار تصميم أحدث متاح", "Neuere Designversion verfügbar"),
        ["blocker.equipment.out-of-service"] = ("Equipment out of service", "تجهیز خارج از سرویس", "المعدات خارج الخدمة", "Anlage außer Betrieb"),
        ["blocker.assets.missing"] = ("Manufacturing assets missing", "دارایی‌های ساخت موجود نیست", "أصول التصنيع مفقودة", "Fertigungsdateien fehlen"),
        ["blocker.organization.suspended"] = ("Organization suspended", "سازمان تعلیق شده است", "المؤسسة معلقة", "Organisation gesperrt"),
    };

    public static bool IsSupported(string? lang) =>
        lang is "en" or "fa" or "ar" or "de";

    public static string Normalize(string? lang) =>
        IsSupported(lang) ? lang! : DefaultLang;

    public static string P(string? lang, string key)
    {
        var lang2 = Normalize(lang);
        if (!Phrases.TryGetValue(key, out var row)) return key;
        return lang2 switch
        {
            "fa" => row.Fa,
            "ar" => row.Ar,
            "de" => row.De,
            _ => row.En,
        };
    }

    public static string F(string? lang, string key, params object?[] args) =>
        string.Format(P(lang, key), args);

    /// <summary>Meta answer that names the engine actually configured. A local
    /// LLM is described as a local model, never as "deterministic", and an
    /// external model is never claimed to be local.</summary>
    public static string CapabilityAnswer(string? lang, CopilotEngine? engine)
    {
        var e = engine ?? CopilotEngineInfo.Engine;
        if (e.ExternalModel) return F(lang, "answer.capabilitiesExternal", e.Model);
        if (!string.Equals(e.Provider, CopilotEngineInfo.Provider, StringComparison.Ordinal))
            return F(lang, "answer.capabilitiesLlm", e.Model);
        return P(lang, "answer.capabilities");
    }

    public static string StatusValue(string? lang, string? status) =>
        status is null ? string.Empty
        : Phrases.ContainsKey($"status.{status}") ? P(lang, $"status.{status}") : status;

    public static string PriorityValue(string? lang, string? priority) =>
        priority is null ? string.Empty
        : Phrases.ContainsKey($"priority.{priority}") ? P(lang, $"priority.{priority}") : priority;

    public static string BlockerValue(string? lang, string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return string.Empty;
        var key = $"blocker.{code}";
        return Phrases.ContainsKey(key) ? P(lang, key) : code;
    }
}
