// MP12: canonical tooth numbering. Exhaustive FDI -> Universal -> FDI and FDI -> Palmer
// coverage for all 52 positions, plus rejection vectors shared by intake, preflight,
// Studio measurements and the API validator.

using DentalLab.Domain.Cases;

namespace DentalLab.UnitTests;

public sealed class ToothNumberingTests
{
    public static TheoryData<string, string, string> CanonicalPositions => new()
    {
        // Permanent: FDI, Universal, Palmer
        { "11", "8", "1┘" }, { "12", "7", "2┘" }, { "13", "6", "3┘" }, { "14", "5", "4┘" },
        { "15", "4", "5┘" }, { "16", "3", "6┘" }, { "17", "2", "7┘" }, { "18", "1", "8┘" },
        { "21", "9", "└1" }, { "22", "10", "└2" }, { "23", "11", "└3" }, { "24", "12", "└4" },
        { "25", "13", "└5" }, { "26", "14", "└6" }, { "27", "15", "└7" }, { "28", "16", "└8" },
        { "31", "24", "┌1" }, { "32", "23", "┌2" }, { "33", "22", "┌3" }, { "34", "21", "┌4" },
        { "35", "20", "┌5" }, { "36", "19", "┌6" }, { "37", "18", "┌7" }, { "38", "17", "┌8" },
        { "41", "32", "1┐" }, { "42", "31", "2┐" }, { "43", "30", "3┐" }, { "44", "29", "4┐" },
        { "45", "28", "5┐" }, { "46", "27", "6┐" }, { "47", "26", "7┐" }, { "48", "25", "8┐" },
        // Deciduous: FDI, Universal letter, Palmer letter
        { "51", "E", "A┘" }, { "52", "D", "B┘" }, { "53", "C", "C┘" }, { "54", "B", "D┘" }, { "55", "A", "E┘" },
        { "61", "F", "└A" }, { "62", "G", "└B" }, { "63", "H", "└C" }, { "64", "I", "└D" }, { "65", "J", "└E" },
        { "71", "O", "┌A" }, { "72", "N", "┌B" }, { "73", "M", "┌C" }, { "74", "L", "┌D" }, { "75", "K", "┌E" },
        { "81", "P", "A┐" }, { "82", "Q", "B┐" }, { "83", "R", "C┐" }, { "84", "S", "D┐" }, { "85", "T", "E┐" }
    };

    [Fact]
    public void Catalog_contains_all_52_positions_in_fdi_order()
    {
        Assert.Equal(52, ToothNumbering.All.Count);
        Assert.Equal(32, ToothNumbering.All.Count(t => t.Dentition == ToothDentition.Permanent));
        Assert.Equal(20, ToothNumbering.All.Count(t => t.Dentition == ToothDentition.Deciduous));
        Assert.Equal(["11", "12", "13", "14", "15", "16", "17", "18", "21", "22"],
            ToothNumbering.All.Take(10).Select(t => t.Code));
        Assert.Equal("48", ToothNumbering.All[31].Code);
        Assert.Equal("51", ToothNumbering.All[32].Code);
        Assert.Equal("85", ToothNumbering.All[51].Code);
        Assert.Equal(52, ToothNumbering.All.Select(t => t.Code).Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(CanonicalPositions))]
    public void Every_position_has_the_expected_universal_and_palmer_notation(
        string fdi, string universal, string palmer)
    {
        Assert.True(ToothNumbering.TryParseFdi(fdi, out var position), fdi);
        Assert.Equal(universal, position!.Universal);
        Assert.Equal(palmer, position.Palmer);
    }

    [Theory]
    [MemberData(nameof(CanonicalPositions))]
    public void Universal_round_trips_to_the_same_fdi_position(string fdi, string universal, string _)
    {
        Assert.True(ToothNumbering.TryParseFdi(fdi, out var direct));
        Assert.True(ToothNumbering.TryParseUniversal(universal, out var parsed));
        Assert.Equal(direct, parsed);
        Assert.Equal(fdi, parsed!.Code);
    }

    [Theory]
    [MemberData(nameof(CanonicalPositions))]
    public void Fdi_round_trips_through_the_catalog(string fdi, string _, string palmer)
    {
        var position = ToothNumbering.All.Single(t => t.Code == fdi);
        Assert.Equal(fdi, position.Code);
        Assert.Equal(palmer, position.Palmer);
        Assert.True(ToothNumbering.IsValidFdi(fdi));
    }

    [Theory]
    [InlineData("11", ToothDentition.Permanent, ToothArch.Maxilla, 1, 1, ToothKind.Incisor)]
    [InlineData("13", ToothDentition.Permanent, ToothArch.Maxilla, 1, 3, ToothKind.Canine)]
    [InlineData("15", ToothDentition.Permanent, ToothArch.Maxilla, 1, 5, ToothKind.Premolar)]
    [InlineData("18", ToothDentition.Permanent, ToothArch.Maxilla, 1, 8, ToothKind.Molar)]
    [InlineData("21", ToothDentition.Permanent, ToothArch.Maxilla, 2, 1, ToothKind.Incisor)]
    [InlineData("36", ToothDentition.Permanent, ToothArch.Mandible, 3, 6, ToothKind.Molar)]
    [InlineData("48", ToothDentition.Permanent, ToothArch.Mandible, 4, 8, ToothKind.Molar)]
    [InlineData("51", ToothDentition.Deciduous, ToothArch.Maxilla, 5, 1, ToothKind.Incisor)]
    [InlineData("53", ToothDentition.Deciduous, ToothArch.Maxilla, 5, 3, ToothKind.Canine)]
    [InlineData("54", ToothDentition.Deciduous, ToothArch.Maxilla, 5, 4, ToothKind.Molar)]
    [InlineData("65", ToothDentition.Deciduous, ToothArch.Maxilla, 6, 5, ToothKind.Molar)]
    [InlineData("71", ToothDentition.Deciduous, ToothArch.Mandible, 7, 1, ToothKind.Incisor)]
    [InlineData("85", ToothDentition.Deciduous, ToothArch.Mandible, 8, 5, ToothKind.Molar)]
    public void Position_exposes_arch_quadrant_dentition_and_kind(
        string fdi, ToothDentition dentition, ToothArch arch, int quadrant, int position, ToothKind kind)
    {
        Assert.True(ToothNumbering.TryParseFdi(fdi, out var tooth));
        Assert.Equal(dentition, tooth!.Dentition);
        Assert.Equal(arch, tooth.Arch);
        Assert.Equal(quadrant, tooth.Quadrant);
        Assert.Equal(position, tooth.Position);
        Assert.Equal(kind, tooth.Kind);
    }

    [Theory]
    [InlineData("09")]
    [InlineData("10")]
    [InlineData("19")]
    [InlineData("20")]
    [InlineData("29")]
    [InlineData("39")]
    [InlineData("49")]
    [InlineData("50")]
    [InlineData("56")]
    [InlineData("60")]
    [InlineData("66")]
    [InlineData("70")]
    [InlineData("76")]
    [InlineData("80")]
    [InlineData("86")]
    [InlineData("99")]
    [InlineData("1")]
    [InlineData("111")]
    [InlineData("A1")]
    [InlineData("  ")]
    [InlineData(null)]
    public void Invalid_fdi_is_rejected(string? value)
    {
        Assert.False(ToothNumbering.IsValidFdi(value));
        Assert.False(ToothNumbering.TryParseFdi(value, out _));
    }

    [Theory]
    [InlineData(" 11 ", "11")]
    [InlineData("36\t", "36")]
    [InlineData("85", "85")]
    public void Fdi_validation_trims_surrounding_whitespace(string value, string expected)
    {
        Assert.True(ToothNumbering.TryParseFdi(value, out var tooth));
        Assert.Equal(expected, tooth!.Code);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("33")]
    [InlineData("01")]
    [InlineData("U")]
    [InlineData("AA")]
    [InlineData("1A")]
    [InlineData("")]
    [InlineData(null)]
    public void Invalid_universal_is_rejected(string? value)
    {
        Assert.False(ToothNumbering.TryParseUniversal(value, out _));
    }

    [Theory]
    [InlineData("a", "55")]
    [InlineData("t", "85")]
    [InlineData("F", "61")]
    [InlineData("k", "75")]
    public void Universal_primary_letters_are_case_insensitive(string value, string expected)
    {
        Assert.True(ToothNumbering.TryParseUniversal(value, out var tooth));
        Assert.Equal(expected, tooth!.Code);
    }

    [Fact]
    public void Notation_keys_are_stable_and_lowercase()
    {
        Assert.True(ToothNumbering.TryParseFdi("11", out var upper));
        Assert.Equal("permanent", upper!.DentitionKey);
        Assert.Equal("maxilla", upper.ArchKey);
        Assert.Equal("incisor", upper.KindKey);

        Assert.True(ToothNumbering.TryParseFdi("85", out var lower));
        Assert.Equal("deciduous", lower!.DentitionKey);
        Assert.Equal("mandible", lower.ArchKey);
        Assert.Equal("molar", lower.KindKey);
    }
}
