// M36 unit: national-code HMAC binding + pepper validation + mobile masking.
// Synthetic codes only ("1234567891" is a modulus-11-valid test vector).

using System.ComponentModel.DataAnnotations;
using DentalLab.Application.Identity;

namespace DentalLab.UnitTests;

public sealed class IdentityBindingTests
{
    private const string Pepper = "test-only-pepper-min-16-chars-0123456789abcdef";
    private const string ValidCode = "1234567891";

    [Fact]
    public void Hash_Is_Deterministic_And_PepperBound()
    {
        var a = IdentityBinding.HashNationalCode(Pepper, ValidCode);
        var b = IdentityBinding.HashNationalCode(Pepper, ValidCode);
        Assert.Equal(a, b);
        Assert.Matches(@"^[0-9A-F]{64}$", a);
        Assert.NotEqual(a, IdentityBinding.HashNationalCode(Pepper + "x", ValidCode));
        Assert.NotEqual(a, IdentityBinding.HashNationalCode(Pepper, "2345678909"));
    }

    [Fact]
    public void Hash_Accepts_PersianDigits_Like_Runtime_Path()
    {
        Assert.Equal(
            IdentityBinding.HashNationalCode(Pepper, ValidCode),
            IdentityBinding.HashNationalCode(Pepper, "۱۲۳۴۵۶۷۸۹۱"));
    }

    [Fact]
    public void Matches_Uniform_On_Mismatch_And_Malformed()
    {
        var stored = IdentityBinding.HashNationalCode(Pepper, ValidCode);
        Assert.True(IdentityBinding.MatchesNationalCode(Pepper, stored, ValidCode));
        Assert.False(IdentityBinding.MatchesNationalCode(Pepper, stored, "2345678909"));
        Assert.False(IdentityBinding.MatchesNationalCode(Pepper, stored, "not-a-code"));
        Assert.False(IdentityBinding.MatchesNationalCode(Pepper, null, ValidCode));
        Assert.False(IdentityBinding.MatchesNationalCode(Pepper, "", ValidCode));
    }

    [Fact]
    public void MaskMobile_Keeps_No_Middle_Digits()
    {
        var masked = IdentityBinding.MaskMobile("+989120000010");
        Assert.Equal("+9891****10", masked);
        Assert.DoesNotContain("200000", masked);
        Assert.Equal("***", IdentityBinding.MaskMobile(""));
    }

    public static TheoryData<OtpOptions, bool> PepperCases => new()
    {
        { new OtpOptions { CodePepper = "test-only-otp-pepper-min-16-chars-0123456789", NationalCodePepper = "" }, false },
        { new OtpOptions { CodePepper = "test-only-otp-pepper-min-16-chars-0123456789", NationalCodePepper = "short" }, false },
        { new OtpOptions { CodePepper = "", NationalCodePepper = Pepper }, false },
        { new OtpOptions { CodePepper = "short", NationalCodePepper = Pepper }, false },
        { new OtpOptions { CodePepper = "test-only-otp-pepper-min-16-chars-0123456789", NationalCodePepper = Pepper }, true },
    };

    [Theory]
    [MemberData(nameof(PepperCases))]
    public void OtpOptions_Pepper_Validates(OtpOptions options, bool valid)
    {
        var results = new List<ValidationResult>();
        var ok = Validator.TryValidateObject(options, new ValidationContext(options), results, true);
        Assert.Equal(valid, ok);
    }
}
