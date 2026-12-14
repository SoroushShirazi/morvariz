// Iranian identity primitives: mobile normalization (E.164) + national-code
// structural checksum. CHECKSUM-FORMAT VALIDATION ONLY — a valid checksum
// proves nothing about the holder or about any mobile/code ownership link.
// Real identity binding requires an authorized provider (BLOCKED, no fake).

namespace DentalLab.Domain.Identity;

public static class IranianMobile
{
    // Canonical storage form is E.164 (+989xxxxxxxxx). Returns false for
    // landlines, short/long input, letters, or unknown prefixes.
    public static bool TryNormalize(string? input, out string canonical)
    {
        canonical = string.Empty;
        if (string.IsNullOrWhiteSpace(input)) return false;
        var digits = new System.Text.StringBuilder(input.Length);
        foreach (var ch in input.Trim())
        {
            if (ch >= '0' && ch <= '9') digits.Append(ch);
            else if (ch >= '۰' && ch <= '۹') digits.Append((char)('0' + (ch - '۰')));
            else if (ch >= '٠' && ch <= '٩') digits.Append((char)('0' + (ch - '٠')));
            else if (ch is ' ' or '-' or '(' or ')' || ch == '+') continue;
            else return false;
        }
        var d = digits.ToString();
        string national;
        if (d.Length == 11 && d.StartsWith("09")) national = d;
        else if (d.Length == 12 && d.StartsWith("98")) national = "0" + d.Substring(2);
        else if (d.Length == 14 && d.StartsWith("0098")) national = "0" + d.Substring(4);
        else return false;
        if (national.Length != 11 || !national.StartsWith("09")) return false;
        foreach (var ch in national)
            if (ch < '0' || ch > '9') return false;
        canonical = "+98" + national.Substring(1);
        return true;
    }
}

public static class IranianNationalCode
{
    // Official modulus-11 structure check. Rejects all-same-digit strings.
    public static bool IsValidStructure(string? input)
    {
        var digits = NormalizeDigits(input);
        if (digits is null || digits.Length != 10) return false;
        var same = true;
        for (var i = 1; i < 10; i++) same &= digits[i] == digits[0];
        if (same) return false;
        var sum = 0;
        for (var i = 0; i < 9; i++) sum += (digits[i] - '0') * (10 - i);
        var remainder = sum % 11;
        var check = digits[9] - '0';
        return remainder < 2 ? check == remainder : check == 11 - remainder;
    }

    public static string? NormalizeDigits(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        var digits = new System.Text.StringBuilder(input.Length);
        foreach (var ch in input.Trim())
        {
            if (ch >= '0' && ch <= '9') digits.Append(ch);
            else if (ch >= '۰' && ch <= '۹') digits.Append((char)('0' + (ch - '۰')));
            else if (ch >= '٠' && ch <= '٩') digits.Append((char)('0' + (ch - '٠')));
            else return null;
        }
        return digits.ToString();
    }
}
