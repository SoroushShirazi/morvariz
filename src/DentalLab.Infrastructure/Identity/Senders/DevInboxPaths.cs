// Development-only local inbox used by the file email/SMS senders. One resolver
// keeps writers (FileDevInbox/FileSmsInbox), the dev-tools endpoint, and the E2E
// harness on the same directory regardless of Debug/Release/published output.
//
// Resolution order:
//   1. E2E_INBOX_DIR (explicit test/published-host override; absolute, or
//      relative to AppContext.BaseDirectory).
//   2. <AppContext.BaseDirectory>/dev-inbox (repo `dotnet run` output, published
//      app folder, install folder — always next to the running binaries).
//
// The directory is created on demand; CleanForRun removes only token files from
// a previous host start (never unrelated operator files).

namespace DentalLab.Infrastructure.Identity.Senders;

public static class DevInboxPaths
{
    public const string OverrideEnvironmentVariable = "E2E_INBOX_DIR";
    public const string FolderName = "dev-inbox";

    private static readonly string[] TokenFilePatterns =
    [
        "confirm-*.txt",
        "invite-*.txt",
        "reset-*.txt",
        "otp-*.txt"
    ];

    /// <summary>Absolute inbox directory for this host process.</summary>
    public static string Resolve()
    {
        var overrideValue = Environment.GetEnvironmentVariable(OverrideEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(overrideValue))
            return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, FolderName));

        return Path.GetFullPath(overrideValue, AppContext.BaseDirectory);
    }

    /// <summary>Resolves and creates the inbox directory (safe to call repeatedly).</summary>
    public static string EnsureCreated()
    {
        var directory = Resolve();
        Directory.CreateDirectory(directory);
        return directory;
    }

    /// <summary>
    /// Creates the inbox and deletes token files left by a previous host run so
    /// E2E reads only artifacts produced by the current process. Returns the
    /// number of files removed.
    /// </summary>
    public static int CleanForRun()
    {
        var directory = EnsureCreated();
        var removed = 0;
        foreach (var pattern in TokenFilePatterns)
        {
            foreach (var file in Directory.EnumerateFiles(directory, pattern, SearchOption.TopDirectoryOnly))
            {
                try
                {
                    File.Delete(file);
                    removed++;
                }
                catch (IOException)
                {
                    // A concurrent sender may still hold the file; leave it for the next run.
                }
                catch (UnauthorizedAccessException)
                {
                    // Read-only/locked file: cleanup is best effort, never fatal at startup.
                }
            }
        }

        return removed;
    }
}
