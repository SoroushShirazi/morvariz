// Licensing: configuration surface. Only the PUBLIC key is needed to run the app;
// the private key is read by exactly one place (the operator .lic export endpoint)
// and is never required for normal operation. DeviceId identifies this
// installation; when it is absent the machine name is reported honestly.

namespace DentalLab.Application.Licensing;

public sealed class LicensingOptions
{
    public const string SectionName = "Licensing";

    /// <summary>Base64 SubjectPublicKeyInfo (DER) or PEM of the license-signing public key.
    /// Empty means "no offline file verification" — online rows still work.</summary>
    public string? PublicKey { get; set; }

    /// <summary>Optional base64 PKCS#8 (DER) or PEM private key. Only the operator
    /// export endpoint reads it; when absent that endpoint answers 409.</summary>
    public string? PrivateKey { get; set; }

    /// <summary>Stable installation id. Falls back to the machine name.</summary>
    public string? DeviceId { get; set; }

    /// <summary>Path to the offline license file. Relative paths resolve against the
    /// application base directory; defaults to morvariz.lic.</summary>
    public string? FilePath { get; set; }

    public string ResolveFilePath() =>
        Path.GetFullPath(string.IsNullOrWhiteSpace(FilePath) ? LicenseFile.FileName : FilePath!, AppContext.BaseDirectory);
}

public static class LicenseDevice
{
    /// <summary>The installation id this process reports. Honest fallback, never invented.</summary>
    public static string Current(string? configured) =>
        string.IsNullOrWhiteSpace(configured) ? Environment.MachineName : configured.Trim();
}
