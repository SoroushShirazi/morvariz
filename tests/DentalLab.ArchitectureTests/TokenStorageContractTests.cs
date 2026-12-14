// P1 lock: refresh tokens must never be readable from JavaScript.
// - No `refreshToken` identifier and no `dl.accessToken` key may exist anywhere
//   under frontend/src (access token lives in runtime memory only; the refresh
//   credential lives in the HttpOnly cookie and is never named in JS logic).
// - The API must not accept refresh/logout credentials in a JSON body
//   (no RefreshRequest/LogoutRequest DTOs); both endpoints are cookie + CSRF only.

namespace DentalLab.ArchitectureTests;

public sealed class TokenStorageContractTests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "frontend", "src")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new InvalidOperationException("Repo root (frontend/src) not found from " + AppContext.BaseDirectory);
    }

    [Fact]
    public void Frontend_never_stores_or_names_refresh_credentials()
    {
        var src = Path.Combine(FindRepoRoot(), "frontend", "src");
        var violations = new List<string>();
        foreach (var file in Directory.EnumerateFiles(src, "*.*", SearchOption.AllDirectories)
                     .Where(f => f.EndsWith(".ts", StringComparison.OrdinalIgnoreCase)
                              || f.EndsWith(".tsx", StringComparison.OrdinalIgnoreCase)))
        {
            var text = File.ReadAllText(file);
            if (text.Contains("refreshToken", StringComparison.Ordinal))
                violations.Add($"{Path.GetRelativePath(src, file)}: contains 'refreshToken'");
            if (text.Contains("dl.accessToken", StringComparison.Ordinal))
                violations.Add($"{Path.GetRelativePath(src, file)}: contains 'dl.accessToken'");
        }
        Assert.True(violations.Count == 0,
            "Credential-storage contract violated:\n" + string.Join("\n", violations));
    }

    /// <summary>
    /// localStorage is shared across tabs, so the UI metadata record (`dl.session`:
    /// memberships, active org, selection state) legitimately lives there — keeping it
    /// in sessionStorage made every new tab look signed-out while the HttpOnly refresh
    /// cookie was still valid. What must never reach it is a credential: the access
    /// token stays in runtime memory and the refresh token stays in the HttpOnly cookie.
    /// The stored record is therefore pinned to its metadata whitelist below.
    /// </summary>
    [Fact]
    public void Frontend_never_persists_credentials_to_localStorage()
    {
        var src = Path.Combine(FindRepoRoot(), "frontend", "src");
        var violations = new List<string>();
        foreach (var file in Directory.EnumerateFiles(src, "*.*", SearchOption.AllDirectories)
                     .Where(f => f.EndsWith(".ts", StringComparison.OrdinalIgnoreCase)
                              || f.EndsWith(".tsx", StringComparison.OrdinalIgnoreCase)))
        {
            foreach (var line in File.ReadLines(file))
            {
                if (!line.Contains("localStorage", StringComparison.Ordinal)) continue;
                if (line.Contains("dl.accessToken", StringComparison.Ordinal)
                    || (line.Contains("token", StringComparison.OrdinalIgnoreCase)
                        && line.Contains("dl.", StringComparison.Ordinal)))
                    violations.Add($"{Path.GetRelativePath(src, file)}: {line.Trim()}");
            }
        }
        Assert.True(violations.Count == 0,
            "localStorage credential-key contract violated:\n" + string.Join("\n", violations));

        // The persisted shape itself: metadata keys only, no credential fields.
        var sessionText = File.ReadAllText(Path.Combine(src, "auth", "session.tsx"));
        var start = sessionText.IndexOf("interface StoredMeta", StringComparison.Ordinal);
        Assert.True(start >= 0, "auth/session.tsx must declare the persisted StoredMeta shape");
        // Only the interface body (comment prose around it may mention tokens).
        var end = sessionText.IndexOf('}', start);
        Assert.True(end > start, "StoredMeta must be a closed interface declaration");
        var storedMeta = sessionText.Substring(start, end - start);
        Assert.DoesNotContain("token", storedMeta, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("password", storedMeta, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("memberships", storedMeta, StringComparison.Ordinal);
    }

    [Fact]
    public void Api_has_no_json_body_for_refresh_or_logout()
    {
        var api = typeof(Program).Assembly;
        var names = api.GetTypes().Select(t => t.Name).ToList();
        Assert.DoesNotContain(names, n => n.Contains("RefreshRequest", StringComparison.Ordinal));
        Assert.DoesNotContain(names, n => n.Contains("LogoutRequest", StringComparison.Ordinal));
    }

    [Fact]
    public void Refresh_cookie_is_HttpOnly_Strict_PathScoped()
    {
        var root = FindRepoRoot();
        var path = Path.Combine(root, "src", "DentalLab.Api", "Identity", "AuthCookies.cs");
        var text = File.ReadAllText(path);
        Assert.Contains("HttpOnly = true", text);
        Assert.Contains("SameSiteMode.Strict", text);
        Assert.Contains("RefreshPath", text);
        Assert.DoesNotContain("SameSiteMode.None", text);
    }
}
