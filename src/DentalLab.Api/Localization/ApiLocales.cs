// Language resolution for the problem+json contract.
// Precedence (explicit and narrow — no guessing):
//   1. explicit request-level locale: `?locale=` query or `X-Locale` header (validated);
//   2. `Accept-Language` (first supported prefix wins: fa/en/ar/de, e.g. fa-IR → fa);
//   3. safe fallback "en" (keeps the historical contract byte-compatible).
// There is deliberately NO authenticated-user preference or organization default here:
// no such column exists in the model, and inventing one would be a second source of truth.
// The frontend sends the user's selected language as Accept-Language on every call.

namespace DentalLab.Api.Localization;

public static class ApiLocales
{
    public static readonly string[] Supported = ["fa", "en", "ar", "de", "ru"];
    public const string Fallback = "en";

    public static bool IsSupported(string? value) =>
        value is not null && Supported.Contains(Normalize(value));

    public static string Normalize(string value)
    {
        var v = value.Trim().ToLowerInvariant();
        var dash = v.IndexOfAny(['-', '_']);
        if (dash > 0) v = v[..dash];
        return v;
    }

    public static string Resolve(HttpRequest request)
    {
        // 1. explicit request-level locale wins (query first, then header).
        var explicitLocale = request.Query.TryGetValue("locale", out var q) && q.Count > 0
            ? q.ToString()
            : request.Headers.TryGetValue("X-Locale", out var h) ? h.ToString() : null;
        if (explicitLocale is not null)
        {
            var normalized = Normalize(explicitLocale);
            if (Supported.Contains(normalized)) return normalized;
            // Unsupported explicit values fall through to Accept-Language, never throw.
        }

        // 2. Accept-Language: first supported language tag in quality order wins.
        if (request.Headers.TryGetValue("Accept-Language", out var accepted))
        {
            foreach (var range in accepted.ToString().Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                var tag = range.Split(';')[0].Trim();
                if (tag is "*" or "") continue;
                if (Supported.Contains(Normalize(tag))) return Normalize(tag);
            }
        }

        // 3. safe fallback.
        return Fallback;
    }
}
