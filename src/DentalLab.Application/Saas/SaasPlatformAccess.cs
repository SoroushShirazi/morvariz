// Feature 45: platform-operator boundary. Organization ownership is NOT a
// platform credential: the owner permission bypass is deliberately not used
// here. Operators are configured centrally (user id/e-mail) or, in explicit
// test/development environments, by a configured e-mail domain.

using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using Microsoft.Extensions.Options;

namespace DentalLab.Application.Saas;

public sealed record SaasPlatformIdentity(bool IsPlatformAdmin, string Reason, string? Email);

public sealed class SaasPlatformAccess(
    IUserAccounts users,
    IOptions<SaasPlatformOptions> options)
{
    public async Task<SaasPlatformIdentity> ResolveAsync(Guid userId, CancellationToken ct = default)
    {
        var o = options.Value;
        if (userId == Guid.Empty) return new(false, "No authenticated user.", null);
        if (o.AdminUserIds.Contains(userId)) return new(true, "Configured operator id.", null);
        var user = await users.FindByIdAsync(userId, ct);
        var email = user?.Email;
        if (!string.IsNullOrWhiteSpace(email))
        {
            if (o.AdminEmails.Any(e => string.Equals(e, email, StringComparison.OrdinalIgnoreCase)))
                return new(true, "Configured operator e-mail.", email);
            if (!string.IsNullOrWhiteSpace(o.DevEmailDomain)
                && email.EndsWith("@" + o.DevEmailDomain.TrimStart('@'), StringComparison.OrdinalIgnoreCase))
                return new(true, "Development operator domain (test environment only).", email);
        }
        return new(false, "Not a platform operator.", email);
    }
}
