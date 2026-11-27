// Query-string boolean contract, shared by every endpoint (A9): canonical
// true/false in any case, plus numeric 1/0 as commonly emitted by clients.
// Missing or blank carries the endpoint default. Anything else is a client
// error (the caller gets 422 validation), never a 500: minimal-API bool
// binding throws BadHttpRequestException on unknown text and the catch-all
// handler maps it to `unexpected`. No ambiguous truthiness — only the exact
// spellings below are accepted.
namespace DentalLab.Api.Query;

public static class BoolQuery
{
    public static bool TryParse(string? raw, bool @default, out bool value)
    {
        if (string.IsNullOrWhiteSpace(raw)) { value = @default; return true; }
        var s = raw.Trim();
        if (s.Equals("true", StringComparison.OrdinalIgnoreCase) || s == "1") { value = true; return true; }
        if (s.Equals("false", StringComparison.OrdinalIgnoreCase) || s == "0") { value = false; return true; }
        value = @default;
        return false;
    }

    public static bool TryParseNullable(string? raw, out bool? value)
    {
        if (string.IsNullOrWhiteSpace(raw)) { value = null; return true; }
        if (TryParse(raw, false, out var parsed)) { value = parsed; return true; }
        value = null;
        return false;
    }
}
