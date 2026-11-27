// Licensing: the offline .lic envelope (v1) shared with the operator console.
//
// Envelope:  { "v":1, "alg":"ECDSA-P256", "payload":"<base64 canonical JSON>",
//              "signature":"<base64 detached signature over the RAW payload bytes>" }
//
// Canonical JSON: keys sorted ascending (ordinal), no whitespace, null kept,
// arrays in declared order — see CanonicalJson. The signature is computed over the
// decoded payload bytes, never over the base64 text, so both sides must produce
// byte-identical payloads for the same input.
//
// ALGORITHM NOTE (deliberate, documented): the master brief names Ed25519. .NET 10
// ships no standalone System.Security.Cryptography.Ed25519 primitive (only composite
// ML-DSA identifiers), so this implementation uses ECDSA P-256 + SHA-256 and says so
// in the envelope's "alg". The signature is the WebCrypto raw r||s form (P1363),
// which the dependency-free console can produce with crypto.subtle.

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace DentalLab.Application.Licensing;

/// <summary>Signed payload carried by morvariz.lic. Field names match the brief exactly.</summary>
public sealed record LicenseFilePayload(
    int V,
    Guid LicenseId,
    Guid OrgId,
    string? DeviceId,
    string PlanCode,
    int? Seats,
    IReadOnlyList<string> Features,
    DateTimeOffset IssuedAtUtc,
    DateTimeOffset ExpiresAtUtc);

public sealed record LicenseFileEnvelope(int V, string Alg, string Payload, string Signature);

/// <summary>Canonical JSON: sorted keys, no whitespace, stable number/bool/null forms.
/// Mirrors JSON.stringify with sorted keys — the console's byte-identical twin.</summary>
public static class CanonicalJson
{
    private static readonly JsonWriterOptions WriterOptions = new()
    {
        Indented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        SkipValidation = false
    };

    public static byte[] ToUtf8(IEnumerable<KeyValuePair<string, object?>> fields)
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, WriterOptions))
        {
            writer.WriteStartObject();
            foreach (var field in fields.OrderBy(f => f.Key, StringComparer.Ordinal))
                Write(writer, field.Key, field.Value);
            writer.WriteEndObject();
        }
        return buffer.ToArray();
    }

    public static string ToJson(IEnumerable<KeyValuePair<string, object?>> fields) =>
        Encoding.UTF8.GetString(ToUtf8(fields));

    private static void Write(Utf8JsonWriter writer, string name, object? value)
    {
        switch (value)
        {
            case null:
                writer.WriteNull(name);
                break;
            case string text:
                writer.WriteString(name, text);
                break;
            case bool flag:
                writer.WriteBoolean(name, flag);
                break;
            case int number:
                writer.WriteNumber(name, number);
                break;
            case long longNumber:
                writer.WriteNumber(name, longNumber);
                break;
            case DateTimeOffset instant:
                writer.WriteString(name, LicenseFile.FormatUtc(instant));
                break;
            case IReadOnlyList<string> list:
                writer.WriteStartArray(name);
                foreach (var item in list) writer.WriteStringValue(item);
                writer.WriteEndArray();
                break;
            default:
                throw new ArgumentException(
                    $"Canonical JSON supports string/bool/int/long/ISO-date/null/string-array only (field '{name}').");
        }
    }
}

public static class LicenseFile
{
    public const int Version = 1;
    public const string Algorithm = "ECDSA-P256";
    public const string FileName = "morvariz.lic";

    /// <summary>ISO-8601 UTC with milliseconds — the same shape as JS toISOString().</summary>
    public static string FormatUtc(DateTimeOffset instant) =>
        instant.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

    /// <summary>Canonical payload bytes: the exact bytes that are signed and verified.</summary>
    public static byte[] CanonicalPayloadBytes(LicenseFilePayload payload) =>
        CanonicalJson.ToUtf8(
        [
            new("deviceId", payload.DeviceId),
            new("expiresAt", FormatUtc(payload.ExpiresAtUtc)),
            new("features", payload.Features),
            new("issuedAt", FormatUtc(payload.IssuedAtUtc)),
            new("licenseId", payload.LicenseId.ToString("D")),
            new("orgId", payload.OrgId.ToString("D")),
            new("planCode", payload.PlanCode),
            new("seats", payload.Seats),
            new("v", payload.V)
        ]);

    public static string EnvelopeJson(LicenseFilePayload payload, LicenseFileEnvelope envelope) =>
        CanonicalJson.ToJson(
        [
            new("alg", envelope.Alg),
            new("payload", envelope.Payload),
            new("signature", envelope.Signature),
            new("v", envelope.V)
        ]);

    /// <summary>Signs the canonical payload and returns the envelope JSON written to morvariz.lic.</summary>
    public static string CreateEnvelopeJson(LicenseFilePayload payload, string privateKey)
    {
        var bytes = CanonicalPayloadBytes(payload);
        using var ecdsa = ImportPrivateKey(privateKey);
        var signature = ecdsa.SignData(bytes, HashAlgorithmName.SHA256);
        var envelope = new LicenseFileEnvelope(
            Version, Algorithm, Convert.ToBase64String(bytes), Convert.ToBase64String(signature));
        return EnvelopeJson(payload, envelope);
    }

    public static bool TryParseEnvelope(string json, out LicenseFileEnvelope? envelope, out string error)
    {
        envelope = null;
        error = string.Empty;
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return Fail("envelope is not a JSON object", out error);
            var root = document.RootElement;
            if (!root.TryGetProperty("v", out var v) || v.ValueKind != JsonValueKind.Number || v.GetInt32() != Version)
                return Fail($"envelope version must be {Version}", out error);
            if (!root.TryGetProperty("alg", out var alg) || alg.ValueKind != JsonValueKind.String)
                return Fail("envelope algorithm is missing", out error);
            if (!root.TryGetProperty("payload", out var payload) || payload.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(payload.GetString()))
                return Fail("envelope payload is missing", out error);
            if (!root.TryGetProperty("signature", out var signature) || signature.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(signature.GetString()))
                return Fail("envelope signature is missing", out error);
            envelope = new LicenseFileEnvelope(Version, alg.GetString()!, payload.GetString()!, signature.GetString()!);
            return true;
        }
        catch (JsonException)
        {
            return Fail("envelope is not valid JSON", out error);
        }
    }

    /// <summary>
    /// Verifies envelope + detached signature against the configured public key and
    /// parses the payload. Any failure is reported as a reason; nothing throws.
    /// </summary>
    public static bool TryVerify(
        string envelopeJson, string publicKey, out LicenseFilePayload? payload, out string error)
    {
        payload = null;
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(publicKey))
            return Fail("no public key is configured", out error);
        if (!TryParseEnvelope(envelopeJson, out var envelope, out error) || envelope is null)
            return false;
        if (!string.Equals(envelope.Alg, Algorithm, StringComparison.Ordinal))
            return Fail($"unsupported algorithm '{envelope.Alg}' (expected {Algorithm})", out error);

        byte[] bytes;
        byte[] signature;
        try
        {
            bytes = Convert.FromBase64String(envelope.Payload);
            signature = Convert.FromBase64String(envelope.Signature);
        }
        catch (FormatException)
        {
            return Fail("payload/signature is not valid base64", out error);
        }

        try
        {
            using var ecdsa = ImportPublicKey(publicKey);
            if (!ecdsa.VerifyData(bytes, signature, HashAlgorithmName.SHA256))
                return Fail("signature does not match the payload", out error);
        }
        catch (CryptographicException)
        {
            return Fail("public key could not be read or the signature is malformed", out error);
        }

        if (!TryParsePayload(bytes, out var parsed, out error) || parsed is null) return false;
        payload = parsed;
        return true;
    }

    /// <summary>Parses canonical payload bytes. Every field in the brief is required.</summary>
    public static bool TryParsePayload(byte[] bytes, out LicenseFilePayload? payload, out string error)
    {
        payload = null;
        error = string.Empty;
        try
        {
            using var document = JsonDocument.Parse(bytes);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return Fail("payload is not a JSON object", out error);
            if (!root.TryGetProperty("v", out var v) || v.ValueKind != JsonValueKind.Number
                || v.GetInt32() != Version)
                return Fail($"payload version must be {Version}", out error);
            if (!TryGuid(root, "licenseId", out var licenseId)) return Fail("licenseId is missing or invalid", out error);
            if (!TryGuid(root, "orgId", out var orgId)) return Fail("orgId is missing or invalid", out error);
            var deviceId = ReadNullableString(root, "deviceId", out var deviceOk);
            if (!deviceOk) return Fail("deviceId must be a string or null", out error);
            if (!root.TryGetProperty("planCode", out var plan) || plan.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(plan.GetString()))
                return Fail("planCode is missing", out error);
            int? seats = null;
            if (root.TryGetProperty("seats", out var seatElement) && seatElement.ValueKind != JsonValueKind.Null)
            {
                if (seatElement.ValueKind != JsonValueKind.Number) return Fail("seats must be a number or null", out error);
                seats = seatElement.GetInt32();
                if (seats < 0) return Fail("seats cannot be negative", out error);
            }
            var features = new List<string>();
            if (!root.TryGetProperty("features", out var featureElement) || featureElement.ValueKind != JsonValueKind.Array)
                return Fail("features must be an array", out error);
            foreach (var item in featureElement.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.String) return Fail("features must be strings", out error);
                features.Add(item.GetString()!);
            }
            if (!TryInstant(root, "issuedAt", out var issuedAt)) return Fail("issuedAt is missing or invalid", out error);
            if (!TryInstant(root, "expiresAt", out var expiresAt)) return Fail("expiresAt is missing or invalid", out error);
            if (expiresAt <= issuedAt) return Fail("expiresAt must be after issuedAt", out error);

            payload = new LicenseFilePayload(Version, licenseId, orgId, deviceId, plan.GetString()!.Trim(),
                seats, features, issuedAt, expiresAt);
            return true;
        }
        catch (JsonException)
        {
            return Fail("payload is not valid JSON", out error);
        }
    }

    public static ECDsa ImportPublicKey(string key)
    {
        var ecdsa = ECDsa.Create();
        try
        {
            if (key.Contains("BEGIN", StringComparison.Ordinal))
                ecdsa.ImportFromPem(key);
            else
                ecdsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(key.Trim()), out _);
            return ecdsa;
        }
        catch
        {
            ecdsa.Dispose();
            throw;
        }
    }

    private static ECDsa ImportPrivateKey(string key)
    {
        var ecdsa = ECDsa.Create();
        try
        {
            if (key.Contains("BEGIN", StringComparison.Ordinal))
                ecdsa.ImportFromPem(key);
            else
                ecdsa.ImportPkcs8PrivateKey(Convert.FromBase64String(key.Trim()), out _);
            return ecdsa;
        }
        catch
        {
            ecdsa.Dispose();
            throw;
        }
    }

    private static bool Fail(string reason, out string error)
    {
        error = reason;
        return false;
    }

    private static bool TryGuid(JsonElement root, string name, out Guid value)
    {
        value = Guid.Empty;
        return root.TryGetProperty(name, out var element) && element.ValueKind == JsonValueKind.String
            && Guid.TryParse(element.GetString(), out value) && value != Guid.Empty;
    }

    private static string? ReadNullableString(JsonElement root, string name, out bool valid)
    {
        valid = true;
        if (!root.TryGetProperty(name, out var element) || element.ValueKind == JsonValueKind.Null) return null;
        if (element.ValueKind != JsonValueKind.String)
        {
            valid = false;
            return null;
        }
        return element.GetString();
    }

    private static bool TryInstant(JsonElement root, string name, out DateTimeOffset value)
    {
        value = default;
        return root.TryGetProperty(name, out var element) && element.ValueKind == JsonValueKind.String
            && DateTimeOffset.TryParse(element.GetString(), CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out value);
    }
}
