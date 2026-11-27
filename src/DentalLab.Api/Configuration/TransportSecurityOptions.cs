// W1-2 (transport security, P0): the deployment-facing half of HTTP hardening.
//
// Everything here is opt-in by configuration but fail-closed by default:
//   * HTTPS redirect + HSTS default ON outside Development (single-lab hosts are
//     reached over the LAN, so plain HTTP must not survive in production), and
//     OFF in Development where Kestrel serves loopback HTTP only.
//   * Forwarded headers are OFF unless an operator both enables them and lists at
//     least one trusted proxy/network. `ForwardedHeadersOptions` treats an EMPTY
//     KnownProxies + KnownIPNetworks pair as "trust every peer" (the middleware
//     only checks the immediate peer when at least one anchor exists). We clear
//     the framework's loopback default and never register the middleware without
//     explicit anchors, so a spoofed X-Forwarded-Proto cannot turn an HTTP
//     request into HTTPS (which would bypass HTTPS redirection) and a spoofed
//     X-Forwarded-For cannot evade per-IP rate limits.
//   * CORS is OFF for the same-origin SPA (the API serves the SPA shell). The
//     named policy exists only when explicit origins are configured and always
//     pairs AllowCredentials with an exact origin list — never AllowAnyOrigin,
//     which the browser rejects with credentials anyway and which would expose
//     the HttpOnly refresh cookie flow to any site.
//   * X-Forwarded-Host is deliberately NOT processed: the app builds absolute
//     links from the request host, so trusting a proxied host header would let a
//     fronting proxy or a client forge password-reset/invite links. TLS
//     termination must preserve the original Host (standard proxy behavior).

using System.ComponentModel.DataAnnotations;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.Extensions.Options;
using IpNetwork = System.Net.IPNetwork;

namespace DentalLab.Api.Configuration;

public sealed class TransportSecurityOptions
{
    public const string SectionName = "TransportSecurity";

    /// <summary>
    /// null = environment default (ON outside Development). Operators behind a
    /// TLS-terminating proxy that does not forward the scheme should keep the
    /// forwarded-header section configured instead of disabling this.
    /// </summary>
    public bool? HttpsRedirectionEnabled { get; set; }

    /// <summary>null = environment default (ON outside Development).</summary>
    public bool? HstsEnabled { get; set; }

    /// <summary>180 days: long enough for a lab pilot, short enough to back out.</summary>
    [Range(1, 730)]
    public int HstsMaxAgeDays { get; set; } = 180;

    /// <summary>
    /// Off by default: includeSubDomains extends the commitment to every sibling
    /// host under the same domain (mail, VPN, other apps), which the lab operator
    /// must decide — never a silent default.
    /// </summary>
    public bool HstsIncludeSubDomains { get; set; }

    /// <summary>Only effective together with at least one trusted proxy/network.</summary>
    public bool ForwardedHeadersEnabled { get; set; }

    /// <summary>How many proxy hops may rewrite client IP/scheme (1 = the first proxy).</summary>
    [Range(1, 5)]
    public int ForwardLimit { get; set; } = 1;

    /// <summary>Exact proxy IPs whose X-Forwarded-For/Proto headers are trusted.</summary>
    public string[] KnownProxies { get; set; } = [];

    /// <summary>CIDR ranges of trusted proxies (e.g. 10.20.0.0/16).</summary>
    public string[] KnownNetworks { get; set; } = [];

    /// <summary>
    /// Absolute http(s) origins allowed to call the API cross-origin. Empty =
    /// same-origin only (the SPA is served by this host). Also accepted under
    /// Cors:AllowedOrigins; configure exactly one of the two.
    /// </summary>
    public string[] CorsAllowedOrigins { get; set; } = [];

    /// <summary>
    /// Hard request-body cap in bytes. null (default) derives FileStorage:MaxBytes
    /// + multipart headroom, so the transport limit can never be smaller than the
    /// upload cap the application already accepts.
    /// </summary>
    [Range(1024, 4L * 1024 * 1024 * 1024)]
    public long? MaxRequestBodyBytes { get; set; }

    /// <summary>
    /// End-to-end request deadline. 0 disables it. Bounds runaway requests and
    /// half-open uploads; SSE clients reconnect automatically when a stream is
    /// closed (the tracking stream is a hint channel, never a durable feed).
    /// </summary>
    [Range(0, 86_400)]
    public int RequestTimeoutSeconds { get; set; } = 1800;

    public bool ResolveHttpsRedirection(IHostEnvironment environment) =>
        HttpsRedirectionEnabled ?? !environment.IsDevelopment();

    public bool ResolveHsts(IHostEnvironment environment) =>
        HstsEnabled ?? !environment.IsDevelopment();

    public TimeSpan HstsMaxAge => TimeSpan.FromDays(HstsMaxAgeDays);

    /// <summary>
    /// Forwarded headers are only wired when the operator enabled them AND named
    /// at least one trusted peer. Empty trust anchors must never reach
    /// ForwardedHeadersMiddleware: it then trusts every immediate peer.
    /// </summary>
    public bool HasForwardedHeaderTrustAnchors =>
        KnownProxies.Length > 0 || KnownNetworks.Length > 0;

    public bool ShouldEnableForwardedHeaders =>
        ForwardedHeadersEnabled && HasForwardedHeaderTrustAnchors;

    /// <summary>Trimmed, de-duplicated, slash-normalized origins (never a wildcard).</summary>
    public string[] NormalizedCorsOrigins => CorsAllowedOrigins
        .Where(origin => !string.IsNullOrWhiteSpace(origin))
        .Select(origin => origin.Trim().TrimEnd('/'))
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToArray();
}

/// <summary>
/// Single source of truth for the effective transport settings: used by the
/// options pipeline for validation AND eagerly in Program for the Kestrel body
/// cap, the CSP header and the request timeout. Merging the Cors alias in both
/// places keeps a single list authoritative.
/// </summary>
public static class TransportSecurityConfiguration
{
    public const string CorsAliasSection = "Cors:AllowedOrigins";

    public static TransportSecurityOptions Load(IConfiguration configuration)
    {
        var options = new TransportSecurityOptions();
        configuration.GetSection(TransportSecurityOptions.SectionName).Bind(options);
        ApplyCorsAlias(configuration, options);
        return options;
    }

    /// <summary>
    /// `Cors:AllowedOrigins` is the operator-facing list; `TransportSecurity:CorsAllowedOrigins`
    /// is accepted for symmetry. Two different lists would silently split the
    /// allowlist, so configuring both is a startup error.
    /// </summary>
    public static void ApplyCorsAlias(IConfiguration configuration, TransportSecurityOptions options)
    {
        var alias = configuration.GetSection(CorsAliasSection).Get<string[]>() ?? [];
        if (alias.Length == 0)
            return;

        if (options.CorsAllowedOrigins.Length > 0)
            throw new InvalidOperationException(
                $"Both {CorsAliasSection} and {TransportSecurityOptions.SectionName}:CorsAllowedOrigins are configured. " +
                "Configure exactly one list.");

        options.CorsAllowedOrigins = alias;
    }
}

/// <summary>
/// Fail-fast startup validation. Optional values are validated at the boundary
/// instead of being trusted by the middleware, so a typo (wildcard origin,
/// malformed CIDR, body cap below the upload cap) stops the host with a precise
/// message instead of weakening or breaking the deployment at request time.
/// </summary>
public sealed class TransportSecurityOptionsValidator(long fileStorageMaxBytes) : IValidateOptions<TransportSecurityOptions>
{
    public ValidateOptionsResult Validate(string? name, TransportSecurityOptions options)
    {
        var failures = new List<string>();

        foreach (var proxy in options.KnownProxies)
        {
            if (!IPAddress.TryParse(proxy, out _))
                failures.Add($"{TransportSecurityOptions.SectionName}:KnownProxies entry '{proxy}' is not an IP address.");
        }

        foreach (var network in options.KnownNetworks)
        {
            if (!IpNetwork.TryParse(network, out var parsed))
            {
                failures.Add($"{TransportSecurityOptions.SectionName}:KnownNetworks entry '{network}' is not a CIDR range (e.g. 10.20.0.0/16).");
                continue;
            }

            // A /0 range trusts every peer, i.e. the "0.0.0.0/0" mistake this
            // fail-closed design exists to prevent.
            if (parsed.PrefixLength == 0)
                failures.Add($"{TransportSecurityOptions.SectionName}:KnownNetworks must not trust every address ('{network}').");
        }

        foreach (var origin in options.NormalizedCorsOrigins)
        {
            if (origin.Contains('*', StringComparison.Ordinal))
            {
                failures.Add($"{TransportSecurityOptions.SectionName}:CorsAllowedOrigins must list exact origins, never '{origin}'.");
                continue;
            }

            if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                || uri.AbsolutePath != "/"
                || !string.IsNullOrEmpty(uri.Query)
                || !string.IsNullOrEmpty(uri.Fragment)
                || uri.UserInfo.Length > 0)
            {
                failures.Add($"{TransportSecurityOptions.SectionName}:CorsAllowedOrigins entry '{origin}' must be an absolute http(s) origin without path, query or user info.");
            }
        }

        if (options.MaxRequestBodyBytes is { } bodyCap && bodyCap < fileStorageMaxBytes)
        {
            failures.Add(
                $"{TransportSecurityOptions.SectionName}:MaxRequestBodyBytes ({bodyCap}) is smaller than " +
                $"FileStorage:MaxBytes ({fileStorageMaxBytes}); uploads of the maximum allowed size would be rejected by the transport.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}

/// <summary>
/// Builds <see cref="ForwardedHeadersOptions"/> with an explicit allowlist. The
/// framework default (loopback) is cleared first so the effective trust set is
/// exactly what the operator wrote — nothing implicit survives a review.
/// </summary>
public static class ForwardedHeaderTrust
{
    public static void Apply(ForwardedHeadersOptions target, TransportSecurityOptions options)
    {
        // Only the client IP and the scheme: X-Forwarded-Host stays untrusted
        // (absolute-link forgery), X-Forwarded-Prefix is never used by this host.
        target.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        target.ForwardLimit = options.ForwardLimit;

        target.KnownProxies.Clear();
        target.KnownIPNetworks.Clear();

        foreach (var proxy in options.KnownProxies)
            target.KnownProxies.Add(IPAddress.Parse(proxy));

        foreach (var network in options.KnownNetworks)
            target.KnownIPNetworks.Add(IpNetwork.Parse(network));
    }

    public static ForwardedHeadersOptions Build(TransportSecurityOptions options)
    {
        var forwarded = new ForwardedHeadersOptions();
        Apply(forwarded, options);
        return forwarded;
    }
}

public static class TransportSecurityLimits
{
    /// <summary>Multipart framing headroom added above the file cap.</summary>
    public const long MultipartHeadroomBytes = 1024 * 1024;

    /// <summary>
    /// The body cap is either the operator's explicit value or the upload cap
    /// plus headroom — never a hardcoded number that could undercut uploads.
    /// </summary>
    public static long ResolveMaxRequestBodyBytes(TransportSecurityOptions options, long fileStorageMaxBytes) =>
        options.MaxRequestBodyBytes ?? (fileStorageMaxBytes + MultipartHeadroomBytes);
}

/// <summary>
/// DI registration + pipeline placement helpers. Tests exercise these same
/// methods on a minimal host, so the production ordering cannot drift from the
/// asserted ordering.
/// </summary>
public static class TransportSecuritySetup
{
    /// <summary>Named policy for the SPA; never registered without explicit origins.</summary>
    public const string SpaCorsPolicy = "MorvarizSpa";

    public const string DefaultStorageMaxBytesKey = "FileStorage:MaxBytes";
    public const long DefaultStorageMaxBytes = 200L * 1024 * 1024;

    public static IServiceCollection AddTransportSecurity(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        _ = environment; // gating is resolved at pipeline time from the live environment.

        services.AddOptions<TransportSecurityOptions>()
            .BindConfiguration(TransportSecurityOptions.SectionName)
            .Configure(options => TransportSecurityConfiguration.ApplyCorsAlias(configuration, options))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        var fileStorageMaxBytes = configuration.GetValue<long?>(DefaultStorageMaxBytesKey) ?? DefaultStorageMaxBytes;
        services.AddSingleton<IValidateOptions<TransportSecurityOptions>>(
            new TransportSecurityOptionsValidator(fileStorageMaxBytes));

        var effective = TransportSecurityConfiguration.Load(configuration);
        if (effective.ShouldEnableForwardedHeaders)
        {
            services.Configure<ForwardedHeadersOptions>(options => ForwardedHeaderTrust.Apply(options, effective));
        }

        // HSTS values come from the validated section; the middleware is only
        // added by the pipeline when enabled for the current environment.
        services.Configure<HstsOptions>(hsts =>
        {
            hsts.MaxAge = effective.HstsMaxAge;
            hsts.IncludeSubDomains = effective.HstsIncludeSubDomains;
        });

        var origins = effective.NormalizedCorsOrigins;
        if (origins.Length > 0)
        {
            services.AddCors(options => options.AddPolicy(SpaCorsPolicy, policy => policy
                // Exact origins only. AllowCredentials() requires it (a wildcard is
                // rejected by browsers and would leak the refresh-cookie flow).
                .WithOrigins(origins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials()));
        }

        return services;
    }

    /// <summary>Must run before anything that reads the scheme or client IP.</summary>
    public static IApplicationBuilder UseTransportForwardedHeaders(
        this IApplicationBuilder app, TransportSecurityOptions options)
    {
        if (options.ShouldEnableForwardedHeaders)
            app.UseForwardedHeaders();
        return app;
    }

    public static IApplicationBuilder UseTransportHsts(
        this IApplicationBuilder app, TransportSecurityOptions options, IHostEnvironment environment)
    {
        if (!options.ResolveHsts(environment))
            return app;

        // Max age / includeSubDomains are registered in AddTransportSecurity.
        app.UseHsts();
        return app;
    }

    public static IApplicationBuilder UseTransportHttpsRedirection(
        this IApplicationBuilder app, TransportSecurityOptions options, IHostEnvironment environment)
    {
        if (options.ResolveHttpsRedirection(environment))
            app.UseHttpsRedirection();
        return app;
    }

    /// <summary>Enable the CORS policy only when explicit origins exist (same-origin SPA needs none).</summary>
    public static IApplicationBuilder UseTransportCors(
        this IApplicationBuilder app, TransportSecurityOptions options)
    {
        if (options.NormalizedCorsOrigins.Length > 0)
            app.UseCors(SpaCorsPolicy);
        return app;
    }
}
