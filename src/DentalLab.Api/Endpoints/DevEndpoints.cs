// Development-only tooling. Mapped ONLY when the host runs in Development and the
// DevTools:Enabled flag is on (see Program.cs); production gets 404 by construction.
// Purpose: the dev sender writes confirmation tokens to a gitignored local inbox instead of
// sending email, so the real browser journey (register → confirm → login) needs a way to read
// that local artifact. This is deliberately narrow: one user id in, one token out, no listing,
// no writes, and it refuses to reveal anything for confirmed/unknown accounts.

using DentalLab.Application.Identity.Ports;
using DentalLab.Infrastructure.Identity.Senders;

namespace DentalLab.Api.Endpoints;

public static class DevEndpoints
{
    public static IEndpointRouteBuilder MapDevTools(this IEndpointRouteBuilder app)
    {
        var dev = app.MapGroup("/api/v1/dev").WithTags("DevTools");

        // Reports the directory this host actually writes tokens to. E2E uses it
        // instead of guessing bin/Debug vs Release vs the installed app folder;
        // E2E_INBOX_DIR remains the explicit override. Development-only, like the
        // rest of this group.
        dev.MapGet("/inbox", (IWebHostEnvironment env) =>
            {
                if (!env.IsDevelopment()) return Results.NotFound();
                return Results.Ok(new { directory = DevInboxPaths.EnsureCreated() });
            })
            .WithName("DevGetInboxDirectory")
            .AllowAnonymous();

        dev.MapGet("/confirmation/{userId:guid}", async (
                Guid userId, IUserAccounts users, IWebHostEnvironment env, HttpContext http,
                CancellationToken ct) =>
            {
                // Defense in depth: even if this group is mapped by mistake, refuse outside Development.
                if (!env.IsDevelopment()) return Results.NotFound();

                var user = await users.FindByIdAsync(userId, ct);
                if (user is null) return Results.NotFound();
                if (user.EmailConfirmed)
                    return Results.Ok(new { confirmed = true, token = (string?)null });

                var path = Path.Combine(FileDevInbox.InboxDir, $"confirm-{userId:N}.txt");
                if (!File.Exists(path)) return Results.NotFound();

                string? token = null;
                foreach (var line in await File.ReadAllLinesAsync(path, ct))
                {
                    const string marker = "Confirm-Token: ";
                    if (line.StartsWith(marker, StringComparison.Ordinal))
                    {
                        token = line[marker.Length..].Trim();
                        break;
                    }
                }
                if (string.IsNullOrEmpty(token)) return Results.NotFound();

                return Results.Ok(new
                {
                    confirmed = false,
                    email = user.Email,
                    userId = userId.ToString(),
                    token
                });
            })
            .WithName("DevGetConfirmationToken")
            .AllowAnonymous()
            .RequireRateLimiting(RateLimiting.RateLimitPolicies.Register);

        return app;
    }
}
