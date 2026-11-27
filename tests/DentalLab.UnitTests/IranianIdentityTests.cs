// Iranian identity validation vectors: normalization parity, checksum edges,
// rejection paths. Uses only synthetic identifiers; no real personal data.

using DentalLab.Domain.Identity;

namespace DentalLab.UnitTests;

public sealed class IranianIdentityTests
{
    [Theory]
    [InlineData("09123456789", "+989123456789")]
    [InlineData("0912 345 6789", "+989123456789")]
    [InlineData("0912-345-6789", "+989123456789")]
    [InlineData("+989123456789", "+989123456789")]
    [InlineData("989123456789", "+989123456789")]
    [InlineData("00989123456789", "+989123456789")]
    [InlineData("۰۹۱۲۳۴۵۶۷۸۹", "+989123456789")] // Persian digits
    [InlineData("٠٩١٢٣٤٥٦٧٨٩", "+989123456789")] // Arabic digits
    public void Mobile_normalizes_to_e164(string input, string expected)
    {
        Assert.True(IranianMobile.TryNormalize(input, out var canonical));
        Assert.Equal(expected, canonical);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("0912345678")]    // short
    [InlineData("091234567890")]  // long
    [InlineData("02122334455")]   // landline
    [InlineData("09abcdefghi")]   // letters
    [InlineData("19123456789")]   // bad prefix
    [InlineData("+129123456789")] // foreign
    public void Mobile_rejects_bad_input(string? input)
    {
        Assert.False(IranianMobile.TryNormalize(input, out var canonical));
        Assert.Equal(string.Empty, canonical);
    }

    [Theory]
    [InlineData("0499370899")]   // checksum remainder 2 -> check 9
    [InlineData("0076229645")]   // checksum remainder 0 -> check 0
    [InlineData("۰۴۹۹۳۷۰۸۹۹")]  // Persian digits, same vector
    public void NationalCode_accepts_valid_checksum(string input)
    {
        Assert.True(IranianNationalCode.IsValidStructure(input));
    }

    [Theory]
    [InlineData("0499370898")]   // check digit off by one
    [InlineData("0076229646")]
    [InlineData("1111111111")]   // all same
    [InlineData("0000000000")]   // all same
    [InlineData("049937089")]    // short
    [InlineData("04993708990")]  // long
    [InlineData("049937089a")]   // letters
    [InlineData(null)]
    [InlineData("")]
    public void NationalCode_rejects_bad_input(string? input)
    {
        Assert.False(IranianNationalCode.IsValidStructure(input));
    }

    [Fact]
    public void NationalCode_checksum_boundary_remainder_one()
    {
        // Find a vector with remainder 1 (check digit must equal 1).
        string? found = null;
        for (var n = 100000000; n < 100001200 && found is null; n++)
        {
            var s = n.ToString("D9") + "0";
            var sum = 0;
            for (var i = 0; i < 9; i++) sum += (s[i] - '0') * (10 - i);
            if (sum % 11 == 1) found = s.Substring(0, 9) + "1";
        }
        Assert.NotNull(found);
        Assert.True(IranianNationalCode.IsValidStructure(found));
        Assert.False(IranianNationalCode.IsValidStructure(found!.Substring(0, 9) + "2"));
    }
}
