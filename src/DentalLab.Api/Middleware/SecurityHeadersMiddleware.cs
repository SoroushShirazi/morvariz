// M36-security + W1-2: minimal, breakage-free response hardening. Same-origin app
// with no iframes and no cross-origin API consumers unless explicitly configured.
//
// CSP (W1-2) is built from TransportSecurityOptions and verified against the real
// SPA dependencies (checked in the frontend sources, not guessed):
//   * script-src 'self' (+ sha256 of inline <script> blocks found in the served
//     shell). The only inline code in frontend/index.html is the pre-paint theme
//     bootstrap; hashing it keeps the no-flash behavior without 'unsafe-inline'.
//     Vite/React/GSAP ship no eval, so no 'unsafe-eval'.
//   * style-src 'self' 'unsafe-inline': Tailwind utilities plus React/GSAP inline
//     style attributes.
//   * img-src 'self' data: blob: — data: favicon, blob: previews/downloads.
//   * frame-src 'self' blob: — FilePreviewDialog renders authorized PDF blobs in
//     an iframe (frontend/src/components/ui.tsx); default-src 'self' alone would
//     silently break PDF preview.
//   * connect-src 'self' + configured CORS origins (only used when an operator
//     runs the SPA on another origin), object-src 'none', base-uri 'self',
//     frame-ancestors 'self', form-action 'self'.
// JSON-LD injected at runtime (SeoHead) is a data block, not executable script,
// so it is unaffected by script-src.
//
// HSTS is applied by the transport pipeline (UseTransportHsts) so it can be
// gated per environment; this middleware stays deployment-agnostic.
// Batch 49: Cache-Control no-store for API responses (no ResponseCache/ETag usage
// anywhere in src or frontend/src — verified by grep; API clients must never
// cache case/portal/financial payloads in shared or disk caches). Static files
// are served before routing and never reach this middleware, so bundle caching
// is unaffected. The middleware sits before routing/rate limiting/authentication
// so 401/403/429 responses carry the same headers as successful ones.

using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using DentalLab.Api.Configuration;

namespace DentalLab.Api.Middleware;

/// <summary>Precomputed header values (built once at startup, no per-request work).</summary>
public sealed record SecurityHeadersPolicy(string ContentSecurityPolicy);

public sealed class SecurityHeadersMiddleware(RequestDelegate next, SecurityHeadersPolicy policy)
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
            headers.TryAdd("Content-Security-Policy", policy.ContentSecurityPolicy);
            headers.TryAdd("Cache-Control", "no-store, max-age=0");
            headers.TryAdd("Pragma", "no-cache");
            return Task.CompletedTask;
        });
        await next(context);
    }
}

public static partial class ContentSecurityPolicy
{
    // Script elements in the served shell. [^>]* is safe here: the shell is a
    // static build artifact we own, never user input.
    [GeneratedRegex(@"<script\b(?<attrs>[^>]*)>(?<body>.*?)</script\s*>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex ScriptElement();

    private static readonly string[] ExecutableScriptTypes =
        ["module", "text/javascript", "application/javascript"];

    /// <summary>
    /// SHA-256 allowlist for inline scripts in the served SPA shell (the pre-paint
    /// theme bootstrap). External <script src> tags and non-executable data blocks
    /// (application/ld+json) are skipped: CSP hashes only apply to executable code.
    /// Returns an empty list when the host does not serve a shell (Vite dev).
    /// </summary>
    public static IReadOnlyList<string> InlineScriptHashes(string? shellRoot)
    {
        if (string.IsNullOrWhiteSpace(shellRoot))
            return [];

        var indexPath = Path.Combine(shellRoot, "index.html");
        string html;
        try
        {
            if (!File.Exists(indexPath))
                return [];
            var info = new FileInfo(indexPath);
            if (info.Length > 4 * 1024 * 1024)
                return [];
            html = File.ReadAllText(indexPath, Encoding.UTF8);
        }
        catch (IOException)
        {
            return [];
        }
        catch (UnauthorizedAccessException)
        {
            return [];
        }

        var hashes = new List<string>();
        foreach (Match match in ScriptElement().Matches(html))
        {
            var attributes = match.Groups["attrs"].Value;
            if (SrcAttributePattern().IsMatch(attributes))
                continue;

            var type = TypeAttribute(attributes);
            if (type is not null && !ExecutableScriptTypes.Contains(type, StringComparer.OrdinalIgnoreCase))
                continue;

            var body = match.Groups["body"].Value;
            if (body.Length == 0)
                continue;

            // The HTML parser normalizes CRLF/CR to LF while preprocessing the
            // input stream, and CSP hashes the post-parse script text. Hashing raw
            // bytes would mismatch on CRLF shells (the built index.html has mixed
            // endings) and silently block the inline bootstrap.
            var normalized = body.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
            var digest = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
            hashes.Add($"'sha256-{Convert.ToBase64String(digest)}'");
        }

        return hashes.Distinct(StringComparer.Ordinal).ToArray();
    }

    /// <summary>Full policy for the header. Directive order is stable for tests and review.</summary>
    public static string Build(TransportSecurityOptions transport, IReadOnlyList<string> inlineScriptHashes)
    {
        var scriptSrc = new List<string> { "'self'" };
        scriptSrc.AddRange(inlineScriptHashes);

        var connectSrc = new List<string> { "'self'" };
        connectSrc.AddRange(transport.NormalizedCorsOrigins);

        string[] directives =
        [
            "default-src 'self'",
            $"script-src {string.Join(' ', scriptSrc)}",
            "style-src 'self' 'unsafe-inline'",
            "img-src 'self' data: blob:",
            "font-src 'self' data:",
            $"connect-src {string.Join(' ', connectSrc)}",
            "frame-src 'self' blob:",
            "frame-ancestors 'self'",
            "object-src 'none'",
            "base-uri 'self'",
            "form-action 'self'"
        ];

        return string.Join("; ", directives);
    }

    private static string? TypeAttribute(string attributes)
    {
        var match = TypeAttributePattern().Match(attributes);
        return match.Success ? match.Groups["value"].Value.Trim() : null;
    }

    [GeneratedRegex(@"\btype\s*=\s*(?:""(?<value>[^""]*)""|'(?<value>[^']*)'|(?<value>[^\s>]+))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TypeAttributePattern();

    [GeneratedRegex(@"\bsrc\s*=", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SrcAttributePattern();
}
