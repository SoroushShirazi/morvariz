// Localization for validator messages.
//
// FluentValidation emits fixed English sentences. The API already localizes the
// problem `title` from a stable code, but `detail` and `errors[field][]` were
// returned verbatim, so a Persian user read English rules. This layer rewrites the
// known standard templates into the request locale and translates the common field
// labels; anything unrecognised is returned unchanged rather than mangled.

using System.Globalization;
using System.Text.RegularExpressions;

namespace DentalLab.Api.Localization;

public static partial class ValidationMessages
{
    /// <summary>Field names the client shows as labels. Unknown names are kept as-is.</summary>
    private static readonly Dictionary<string, (string Fa, string Ar, string De, string Ru)> FieldLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Password"] = ("گذرواژه", "كلمة المرور", "Passwort", "Пароль"),
        ["NewPassword"] = ("گذرواژهٔ جدید", "كلمة المرور الجديدة", "Neues Passwort", "Новый пароль"),
        ["CurrentPassword"] = ("گذرواژهٔ فعلی", "كلمة المرور الحالية", "Aktuelles Passwort", "Текущий пароль"),
        ["Email"] = ("ایمیل", "البريد الإلكتروني", "E-Mail", "Эл. почта"),
        ["UserName"] = ("نام کاربری", "اسم المستخدم", "Benutzername", "Имя пользователя"),
        // FluentValidation uses the DTO's humanized display name, which may carry spaces.
        ["User Name"] = ("نام کاربری", "اسم المستخدم", "Benutzername", "Имя пользователя"),
        ["Display Name"] = ("نام نمایشی", "الاسم الظاهر", "Anzeigename", "Отображаемое имя"),
        ["Full Name"] = ("نام کامل", "الاسم الكامل", "Vollständiger Name", "Полное имя"),
        ["Legal Name"] = ("نام حقوقی", "الاسم القانوني", "Firmenname", "Юридическое название"),
        ["New Password"] = ("گذرواژهٔ جدید", "كلمة المرور الجديدة", "Neues Passwort", "Новый пароль"),
        ["Current Password"] = ("گذرواژهٔ فعلی", "كلمة المرور الحالية", "Aktuelles Passwort", "Текущий пароль"),
        ["Due Date"] = ("تاریخ سررسید", "تاريخ الاستحقاق", "Fälligkeitsdatum", "Срок исполнения"),
        ["DisplayName"] = ("نام نمایشی", "الاسم الظاهر", "Anzeigename", "Отображаемое имя"),
        ["FullName"] = ("نام کامل", "الاسم الكامل", "Vollständiger Name", "Полное имя"),
        ["LegalName"] = ("نام حقوقی", "الاسم القانوني", "Firmenname", "Юридическое название"),
        ["Name"] = ("نام", "الاسم", "Name", "Название"),
        ["Title"] = ("عنوان", "العنوان", "Titel", "Заголовок"),
        ["Reason"] = ("دلیل", "السبب", "Grund", "Причина"),
        ["Notes"] = ("یادداشت", "ملاحظات", "Notizen", "Примечания"),
        ["Amount"] = ("مبلغ", "المبلغ", "Betrag", "Сумма"),
        ["Quantity"] = ("تعداد", "الكمية", "Menge", "Количество"),
        ["DueDate"] = ("تاریخ سررسید", "تاريخ الاستحقاق", "Fälligkeitsdatum", "Срок исполнения"),
        ["Token"] = ("توکن", "الرمز", "Token", "Токен"),
        ["Code"] = ("کد", "الرمز", "Code", "Код"),
        ["Phone"] = ("تلفن", "الهاتف", "Telefon", "Телефон"),
        ["Tooth"] = ("دندان", "السن", "Zahn", "Зуб"),
        ["RoleIds"] = ("نقش‌ها", "الأدوار", "Rollen", "Роли"),
    };

    public static string Localize(string? message, string locale)
    {
        if (string.IsNullOrWhiteSpace(message)) return message ?? string.Empty;
        var lang = ApiLocales.Normalize(locale);
        if (lang == ApiLocales.Fallback) return message;

        var text = message.Trim();

        // ── password composition (custom validator messages) ────────────────
        if (text.Equals("Password must contain a lowercase letter.", StringComparison.OrdinalIgnoreCase))
            return Pick(lang, "گذرواژه باید حداقل یک حرف کوچک لاتین داشته باشد.", "يجب أن تحتوي كلمة المرور على حرف صغير.", "Das Passwort muss einen Kleinbuchstaben enthalten.", "Пароль должен содержать хотя бы одну строчную латинскую букву.");
        if (text.Equals("Password must contain an uppercase letter.", StringComparison.OrdinalIgnoreCase))
            return Pick(lang, "گذرواژه باید حداقل یک حرف بزرگ لاتین داشته باشد.", "يجب أن تحتوي كلمة المرور على حرف كبير.", "Das Passwort muss einen Großbuchstaben enthalten.", "Пароль должен содержать хотя бы одну заглавную латинскую букву.");
        if (text.Equals("Password must contain a digit.", StringComparison.OrdinalIgnoreCase))
            return Pick(lang, "گذرواژه باید حداقل یک رقم داشته باشد.", "يجب أن تحتوي كلمة المرور على رقم.", "Das Passwort muss eine Ziffer enthalten.", "Пароль должен содержать хотя бы одну цифру.");
        if (text.Equals("Password must contain a non-alphanumeric character.", StringComparison.OrdinalIgnoreCase))
            return Pick(lang, "گذرواژه باید حداقل یک نماد (مثل ! یا @) داشته باشد.", "يجب أن تحتوي كلمة المرور على رمز (مثل ! أو @).", "Das Passwort muss ein Sonderzeichen enthalten (z. B. ! oder @).", "Пароль должен содержать хотя бы один символ (например, ! или @).");
        if (text.StartsWith("Passwords must match", StringComparison.OrdinalIgnoreCase) ||
            text.Equals("The password and confirmation password do not match.", StringComparison.OrdinalIgnoreCase))
            return Pick(lang, "گذرواژه و تکرار آن یکسان نیستند.", "كلمتا المرور غير متطابقتين.", "Passwort und Bestätigung stimmen nicht überein.", "Пароли не совпадают.");
        // ── length rules ────────────────────────────────────────────────────
        var atLeast = AtLeastLength().Match(text);
        if (atLeast.Success)
        {
            var field = Label(atLeast.Groups["field"].Value, lang);
            var min = Invariant(atLeast.Groups["min"].Value);
            var entered = Invariant(atLeast.Groups["entered"].Value);
            return Pick(lang, $"{field} باید حداقل {min} کاراکتر باشد؛ {entered} کاراکتر وارد شده است.",
                $"{field} يجب أن يكون {min} أحرف على الأقل؛ تم إدخال {entered}.",
                $"{field} muss mindestens {min} Zeichen lang sein; eingegeben: {entered}.", $"{field} должен содержать не менее {min} символов; введено: {entered}.");
        }

        var atMost = AtMostLength().Match(text);
        if (atMost.Success)
        {
            var field = Label(atMost.Groups["field"].Value, lang);
            var max = Invariant(atMost.Groups["max"].Value);
            var entered = Invariant(atMost.Groups["entered"].Value);
            return Pick(lang, $"{field} نباید بیشتر از {max} کاراکتر باشد؛ {entered} کاراکتر وارد شده است.",
                $"{field} يجب ألا يتجاوز {max} حرفًا؛ تم إدخال {entered}.",
                $"{field} darf höchstens {max} Zeichen lang sein; eingegeben: {entered}.", $"{field} должен содержать не более {max} символов; введено: {entered}.");
        }

        var between = BetweenLength().Match(text);
        if (between.Success)
        {
            var field = Label(between.Groups["field"].Value, lang);
            var min = Invariant(between.Groups["min"].Value);
            var max = Invariant(between.Groups["max"].Value);
            return Pick(lang, $"{field} باید بین {min} و {max} کاراکتر باشد.",
                $"{field} يجب أن يكون بين {min} و {max} حرفًا.",
                $"{field} muss zwischen {min} und {max} Zeichen lang sein.", $"{field} должен содержать от {min} до {max} символов.");
        }

        // ── presence / format ───────────────────────────────────────────────
        var required = RequiredField().Match(text);
        if (required.Success)
        {
            var field = Label(required.Groups["field"].Value, lang);
            return Pick(lang, $"{field} الزامی است.", $"{field} مطلوب.", $"{field} ist erforderlich.", $"{field} обязательно для заполнения.");
        }

        var empty = NotEmpty().Match(text);
        if (empty.Success)
        {
            var field = Label(empty.Groups["field"].Value, lang);
            return Pick(lang, $"{field} نمی‌تواند خالی باشد.", $"{field} لا يمكن أن يكون فارغًا.", $"{field} darf nicht leer sein.", $"{field} не может быть пустым.");
        }

        var email = EmailFormat().Match(text);
        if (email.Success)
            return Pick(lang, "ایمیل معتبر نیست.", "البريد الإلكتروني غير صالح.", "Die E-Mail-Adresse ist ungültig.", "Неверный адрес эл. почты.");
        var phone = PhoneFormat().Match(text);
        if (phone.Success)
            return Pick(lang, "شمارهٔ تلفن معتبر نیست.", "رقم الهاتف غير صالح.", "Die Telefonnummer ist ungültig.", "Неверный номер телефона.");
        var invalid = InvalidFormat().Match(text);
        if (invalid.Success)
        {
            var field = Label(invalid.Groups["field"].Value, lang);
            return Pick(lang, $"{field} قالب درستی ندارد.", $"{field} بتنسيق غير صالح.", $"{field} hat ein ungültiges Format.", $"{field} имеет неверный формат.");
        }

        var range = GreaterThan().Match(text);
        if (range.Success)
        {
            var field = Label(range.Groups["field"].Value, lang);
            var value = Invariant(range.Groups["value"].Value);
            return Pick(lang, $"{field} باید بزرگ‌تر از {value} باشد.", $"{field} يجب أن يكون أكبر من {value}.", $"{field} muss größer als {value} sein.", $"{field} должно быть больше {value}.");
        }

        return message;
    }

    /// <summary>Localizes the field's display label; unknown names stay technical.</summary>
    public static string Label(string field, string locale)
    {
        if (string.IsNullOrWhiteSpace(field)) return field;
        var lang = ApiLocales.Normalize(locale);
        if (lang == ApiLocales.Fallback) return field;

        // FluentValidation may hand us a nested path ("Line.Password"); translate the leaf.
        var leaf = field.Contains('.') ? field[(field.LastIndexOf('.') + 1)..] : field;
        if (!FieldLabels.TryGetValue(leaf, out var labels)) return field;

        return lang switch
        {
            "fa" => labels.Fa,
            "ar" => labels.Ar,
            "de" => labels.De,
            "ru" => labels.Ru,
            _ => field
        };
    }

    private static string Pick(string lang, string fa, string ar, string de, string ru) => lang switch
    {
        "fa" => fa,
        "ar" => ar,
        "de" => de,
        "ru" => ru,
        _ => fa
    };

    private static string Invariant(string raw) =>
        int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n)
            ? n.ToString(CultureInfo.InvariantCulture)
            : raw;

    [GeneratedRegex(@"^The length of '(?<field>[^']+)' must be at least (?<min>\d+) characters?\. You entered (?<entered>\d+) characters?\.$", RegexOptions.IgnoreCase)]
    private static partial Regex AtLeastLength();

    [GeneratedRegex(@"^The length of '(?<field>[^']+)' must be (?<max>\d+) characters? or fewer\. You entered (?<entered>\d+) characters?\.$", RegexOptions.IgnoreCase)]
    private static partial Regex AtMostLength();

    [GeneratedRegex(@"^The length of '(?<field>[^']+)' must be between (?<min>\d+) and (?<max>\d+) characters?\. You entered \d+ characters?\.$", RegexOptions.IgnoreCase)]
    private static partial Regex BetweenLength();

    [GeneratedRegex(@"^'(?<field>[^']+)' is required\.$", RegexOptions.IgnoreCase)]
    private static partial Regex RequiredField();

    [GeneratedRegex(@"^'(?<field>[^']+)' must not be empty\.$", RegexOptions.IgnoreCase)]
    private static partial Regex NotEmpty();

    [GeneratedRegex(@"^'(?<field>[^']+)' is not a valid email address\.$|must be a valid email address", RegexOptions.IgnoreCase)]
    private static partial Regex EmailFormat();

    [GeneratedRegex(@"must be a valid (phone|mobile) number", RegexOptions.IgnoreCase)]
    private static partial Regex PhoneFormat();

    [GeneratedRegex(@"^'(?<field>[^']+)' is not in the correct format\.$|^'(?<field>[^']+)' has an invalid format", RegexOptions.IgnoreCase)]
    private static partial Regex InvalidFormat();

    [GeneratedRegex(@"^'(?<field>[^']+)' must be greater than '(?<value>[^']+)'\.$", RegexOptions.IgnoreCase)]
    private static partial Regex GreaterThan();
}
