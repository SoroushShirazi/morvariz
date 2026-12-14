// M36-security: minimal, breakage-free response hardening. Same-origin app with
// no iframes and no cross-origin API consumers (CORS unconfigured = fail-closed),
// so these headers are safe by construction. CSP is deliberately NOT set here:
// it needs a per-environment policy (Vite dev HMR uses eval) and page-by-page
// verification — tracked as follow-up, not silently half-enforced. HSTS is a
// deployment concern (TLS terminates at the reverse proxy, never on Kestrel dev).
// Batch 49: Cache-Control no-store for API responses (no ResponseCache/ETag usage
// anywhere in src or frontend/src — verified by grep; API clients must never
// cache case/portal/financial payloads in shared or disk caches). Static files
// are served before routing and never reach this middleware, so bundle caching
// is unaffected.

namespace DentalLab.Api.Middleware;

public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers.TryAdd("X-Content-Type-Options", "nosniff");
            headers.TryAdd("Referrer-Policy", "strict-origin-when-cross-origin");
            headers.TryAdd("X-Frame-Options", "SAMEORIGIN");
            headers.TryAdd("Permissions-Policy", "camera=(), microphone=(), geolocation=()");
            headers.TryAdd("Cache-Control", "no-store, max-age=0");
            headers.TryAdd("Pragma", "no-cache");
            return Task.CompletedTask;
        });
        await next(context);
    }
}
