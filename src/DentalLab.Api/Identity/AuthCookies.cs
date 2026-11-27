// M36-remediation (P1): refresh-token transport moved out of JSON/web storage.
// Cookie contract: HttpOnly always; Secure in every environment except local
// Development (http://127.0.0.1 + TestServer); SameSite=Strict (same-origin SPA,
// no top-level navigation depends on it); Path limited to /api/v1/auth so the
// credential is never sent to business endpoints; session lifetime (expires with
// the browser session) matching the previous tab-scoped sessionStorage semantics.
//
// ACC-01: the refresh credential's narrow Path means /api/v1/me cannot see it, so
// the session list could never tell which row belongs to the caller. A second,
// NON-CREDENTIAL hint cookie carries only the user's own refresh-row id (a GUID).
// It is path-wide so `/api/v1/me/sessions` can mark (and keep) the current row,
// is useless on its own (every /me route still requires the bearer token and
// scopes rows by the token subject), and is cleared with the session.

namespace DentalLab.Api.Identity;

public static class AuthCookies
{
    public const string RefreshName = "dl.refresh";
    public const string RefreshPath = "/api/v1/auth";
    public const string SessionHintName = "dl.session-hint";

    public static CookieOptions RefreshOptions(HttpContext http)
    {
        var secure = !http.RequestServices
            .GetRequiredService<IWebHostEnvironment>().IsDevelopment();
        return new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = SameSiteMode.Strict,
            Path = RefreshPath,
        };
    }

    public static void WriteRefresh(HttpContext http, string refreshToken)
    {
        // Session cookie (no Expires): dies with the browser session, exactly like the
        // previous tab-scoped web storage. Server-side expiry (14d) is still enforced.
        http.Response.Cookies.Append(RefreshName, refreshToken, RefreshOptions(http));
    }

    public static void ClearRefresh(HttpContext http)
    {
        http.Response.Cookies.Delete(RefreshName, new CookieOptions
        {
            Path = RefreshPath,
            SameSite = SameSiteMode.Strict,
            Secure = !http.RequestServices
                .GetRequiredService<IWebHostEnvironment>().IsDevelopment(),
        });
    }

    /// <summary>Path-wide, non-credential marker: the caller's own refresh-row id.
    /// Server-only (HttpOnly) — the UI learns "current" from the sessions API.</summary>
    public static void WriteSessionHint(HttpContext http, Guid sessionId)
    {
        if (sessionId == Guid.Empty) return;
        http.Response.Cookies.Append(SessionHintName, sessionId.ToString("D"), new CookieOptions
        {
            HttpOnly = true,
            Secure = !http.RequestServices
                .GetRequiredService<IWebHostEnvironment>().IsDevelopment(),
            SameSite = SameSiteMode.Strict,
            Path = "/",
        });
    }

    public static void ClearSessionHint(HttpContext http)
    {
        http.Response.Cookies.Delete(SessionHintName, new CookieOptions
        {
            Path = "/",
            SameSite = SameSiteMode.Strict,
            Secure = !http.RequestServices
                .GetRequiredService<IWebHostEnvironment>().IsDevelopment(),
        });
    }
}
