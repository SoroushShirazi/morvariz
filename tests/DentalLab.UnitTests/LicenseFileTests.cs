// Licensing unit acceptance: the offline .lic envelope. Canonical JSON must be
// byte-identical for the same input (that is what the console signs), the detached
// signature covers the decoded payload bytes, and any tampering or foreign key is
// rejected with a reason instead of an exception.

using System.Security.Cryptography;
using System.Text;
using DentalLab.Application.Licensing;

namespace DentalLab.UnitTests;

public sealed class LicenseFileTests
{
    private static readonly LicenseFilePayload Payload = new(
        LicenseFile.Version,
        Guid.Parse("11111111-1111-1111-1111-111111111111"),
        Guid.Parse("22222222-2222-2222-2222-222222222222"),
        "lab-pc-1",
        "Demo24h",
        3,
        ["core"],
        new DateTimeOffset(2026, 11, 25, 10, 0, 0, TimeSpan.Zero),
        new DateTimeOffset(2026, 11, 26, 10, 0, 0, TimeSpan.Zero));

    private const string GoldenPayload =
        "{\"deviceId\":\"lab-pc-1\"," +
        "\"expiresAt\":\"2026-11-26T10:00:00.000Z\"," +
        "\"features\":[\"core\"]," +
        "\"issuedAt\":\"2026-11-25T10:00:00.000Z\"," +
        "\"licenseId\":\"11111111-1111-1111-1111-111111111111\"," +
        "\"orgId\":\"22222222-2222-2222-2222-222222222222\"," +
        "\"planCode\":\"Demo24h\"," +
        "\"seats\":3," +
        "\"v\":1}";

    private static (string PublicKey, string PrivateKey) NewKeys()
    {
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return (Convert.ToBase64String(ecdsa.ExportSubjectPublicKeyInfo()),
            Convert.ToBase64String(ecdsa.ExportPkcs8PrivateKey()));
    }

    private static void AssertSamePayload(LicenseFilePayload expected, LicenseFilePayload? actual)
    {
        Assert.NotNull(actual);
        Assert.Equal(expected.V, actual!.V);
        Assert.Equal(expected.LicenseId, actual.LicenseId);
        Assert.Equal(expected.OrgId, actual.OrgId);
        Assert.Equal(expected.DeviceId, actual.DeviceId);
        Assert.Equal(expected.PlanCode, actual.PlanCode);
        Assert.Equal(expected.Seats, actual.Seats);
        Assert.Equal(expected.Features, actual.Features);
        Assert.Equal(expected.IssuedAtUtc, actual.IssuedAtUtc);
        Assert.Equal(expected.ExpiresAtUtc, actual.ExpiresAtUtc);
    }

    [Fact]
    public void Canonical_payload_is_exactly_the_golden_bytes()
    {
        var bytes = LicenseFile.CanonicalPayloadBytes(Payload);
        Assert.Equal(GoldenPayload, Encoding.UTF8.GetString(bytes));
        Assert.DoesNotContain(" ", Encoding.UTF8.GetString(bytes));
        Assert.DoesNotContain("\n", Encoding.UTF8.GetString(bytes));
    }

    [Fact]
    public void Canonical_json_sorts_keys_regardless_of_input_order_and_keeps_null()
    {
        var forward = CanonicalJson.ToJson(
        [
            new("b", 2),
            new("a", "x"),
            new("n", null)
        ]);
        var reversed = CanonicalJson.ToJson(
        [
            new("n", null),
            new("a", "x"),
            new("b", 2)
        ]);
        Assert.Equal("{\"a\":\"x\",\"b\":2,\"n\":null}", forward);
        Assert.Equal(forward, reversed);
    }

    [Fact]
    public void Canonical_payload_is_stable_across_repeated_calls()
    {
        var first = LicenseFile.CanonicalPayloadBytes(Payload);
        var second = LicenseFile.CanonicalPayloadBytes(Payload with { Features = ["core"] });
        Assert.Equal(first, second);
    }

    [Fact]
    public void Signed_envelope_verifies_and_round_trips_every_field()
    {
        var (publicKey, privateKey) = NewKeys();
        var json = LicenseFile.CreateEnvelopeJson(Payload, privateKey);

        Assert.True(LicenseFile.TryVerify(json, publicKey, out var parsed, out var error), error);
        Assert.NotNull(parsed);
        AssertSamePayload(Payload, parsed);
        Assert.Contains("\"alg\":\"ECDSA-P256\"", json);
    }

    [Fact]
    public void Signature_covers_the_raw_payload_bytes_not_the_base64_text()
    {
        var (publicKey, privateKey) = NewKeys();
        var json = LicenseFile.CreateEnvelopeJson(Payload, privateKey);
        Assert.True(LicenseFile.TryParseEnvelope(json, out var envelope, out _));

        using var ecdsa = LicenseFile.ImportPublicKey(publicKey);
        var bytes = Convert.FromBase64String(envelope!.Payload);
        Assert.True(ecdsa.VerifyData(bytes, Convert.FromBase64String(envelope.Signature), HashAlgorithmName.SHA256));
        // Verifying the base64 text instead of the bytes must fail.
        Assert.False(ecdsa.VerifyData(
            Encoding.UTF8.GetBytes(envelope.Payload), Convert.FromBase64String(envelope.Signature),
            HashAlgorithmName.SHA256));
    }

    [Fact]
    public void Tampered_payload_fails_verification()
    {
        var (publicKey, privateKey) = NewKeys();
        var json = LicenseFile.CreateEnvelopeJson(Payload, privateKey);
        Assert.True(LicenseFile.TryParseEnvelope(json, out var envelope, out _));

        // Mutate the decoded payload bytes and keep the original signature: only the
        // signature can reject this, so verification must fail on the signature.
        var original = Encoding.UTF8.GetString(Convert.FromBase64String(envelope!.Payload));
        var mutated = Encoding.UTF8.GetBytes(original.Replace("\"seats\":3", "\"seats\":300"));
        Assert.NotEqual(original, Encoding.UTF8.GetString(mutated));
        var forged = LicenseFile.EnvelopeJson(Payload,
            envelope with { Payload = Convert.ToBase64String(mutated) });

        Assert.False(LicenseFile.TryVerify(forged, publicKey, out var parsed, out var error));
        Assert.Null(parsed);
        Assert.Contains("signature", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Foreign_signing_key_fails_verification()
    {
        var (publicKey, _) = NewKeys();
        var (_, otherPrivateKey) = NewKeys();
        var json = LicenseFile.CreateEnvelopeJson(Payload, otherPrivateKey);
        Assert.False(LicenseFile.TryVerify(json, publicKey, out _, out var error));
        Assert.Contains("signature", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Envelope_with_another_algorithm_is_rejected_explicitly()
    {
        var (publicKey, privateKey) = NewKeys();
        var json = LicenseFile.CreateEnvelopeJson(Payload, privateKey)
            .Replace("\"alg\":\"ECDSA-P256\"", "\"alg\":\"Ed25519\"");
        Assert.False(LicenseFile.TryVerify(json, publicKey, out _, out var error));
        Assert.Contains("Ed25519", error);
    }

    [Fact]
    public void Invalid_json_and_bad_base64_are_rejected_without_throwing()
    {
        var (publicKey, _) = NewKeys();
        Assert.False(LicenseFile.TryVerify("{not json", publicKey, out _, out var jsonError));
        Assert.Contains("JSON", jsonError);

        var badBase64 = "{\"v\":1,\"alg\":\"ECDSA-P256\",\"payload\":\"%%%\",\"signature\":\"%%%\"}";
        Assert.False(LicenseFile.TryVerify(badBase64, publicKey, out _, out var base64Error));
        Assert.Contains("base64", base64Error);
    }

    [Fact]
    public void Missing_public_key_means_no_file_verification()
    {
        var (_, privateKey) = NewKeys();
        var json = LicenseFile.CreateEnvelopeJson(Payload, privateKey);
        Assert.False(LicenseFile.TryVerify(json, string.Empty, out _, out var error));
        Assert.Contains("public key", error);
    }

    [Fact]
    public void Payload_missing_a_required_field_is_rejected()
    {
        var incomplete = Encoding.UTF8.GetBytes("{\"v\":1,\"licenseId\":\"11111111-1111-1111-1111-111111111111\"}");
        Assert.False(LicenseFile.TryParsePayload(incomplete, out _, out var error));
        Assert.Contains("orgId", error);
    }

    [Fact]
    public void Pem_keys_are_accepted_as_well_as_base64_der()
    {
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var privatePem = ecdsa.ExportPkcs8PrivateKeyPem();
        var publicPem = ecdsa.ExportSubjectPublicKeyInfoPem();
        var json = LicenseFile.CreateEnvelopeJson(Payload, privatePem);
        Assert.True(LicenseFile.TryVerify(json, publicPem, out var parsed, out var error), error);
        AssertSamePayload(Payload, parsed);
    }
}
