// M36-remediation (P1): refresh-token transport moved out of JSON/web storage.
// Cookie contract: HttpOnly always; Secure in every environment except local
// Development (http://127.0.0.1 + TestServer); SameSite=Strict (same-origin SPA,
// no top-level navigation depends on it); Path limited to /api/v1/auth so the
// credential is never sent to business endpoints; session lifetime (expires with
// the browser session) matching the previous tab-scoped sessionStorage semantics.

namespace DentalLab.Api.Identity;

public static class AuthCookies
{
    public const string RefreshName = "dl.refresh";
    public const string RefreshPath = "/api/v1/auth";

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
}
