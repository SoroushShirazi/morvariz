// Authentication policy options.
//
// Why this exists: the API requires a confirmed email before sign-in, but a
// self-hosted installation ships with NO mail transport (`Smtp.Provider` is
// empty). Registration then creates an account that can never be confirmed, and
// sign-in is refused forever — the exact "register works, login never does"
// dead end reported by the owner of an installed build.
//
// Rule: require confirmation only when it can actually be satisfied.
//   1. `Auth:RequireEmailConfirmation` explicit value wins;
//   2. otherwise Development keeps requiring it (the file dev-inbox delivers);
//   3. otherwise Production requires it only when SMTP is configured.
namespace DentalLab.Application.Identity;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    /// <summary>When false, a newly registered account is confirmed immediately.</summary>
    public bool RequireEmailConfirmation { get; set; } = true;
}
