// Phase 33 unit guarantees: explicit units and dimensional compatibility.
// These rules protect the conversion engine from silently converting unrelated
// quantities (for example count units to mass).

using DentalLab.Domain.Inventory;

namespace DentalLab.UnitTests;

public sealed class InventoryUnitsTests
{
    [Theory]
    [InlineData("g", "kg")]
    [InlineData("mg", "g")]
    [InlineData("ml", "l")]
    [InlineData("cm", "mm")]
    [InlineData("pack", "box")]
    public void Compatible_units_share_a_dimension(string from, string to)
    {
        Assert.True(UnitsOfMeasure.Compatible(from, to));
    }

    [Theory]
    [InlineData("kg", "ml")]
    [InlineData("pc", "g")]
    [InlineData("m", "l")]
    [InlineData("box", "kg")]
    public void Incompatible_dimensions_are_rejected(string from, string to)
    {
        Assert.False(UnitsOfMeasure.Compatible(from, to));
    }

    [Fact]
    public void Unknown_units_are_never_compatible()
    {
        Assert.False(UnitsOfMeasure.Compatible("widgets", "widgets"));
        Assert.False(UnitsOfMeasure.IsSupported("widgets"));
    }

    [Fact]
    public void Normalization_is_case_and_whitespace_insensitive()
    {
        Assert.Equal("kg", UnitsOfMeasure.Normalize(" KG "));
        Assert.True(UnitsOfMeasure.IsSupported("Box"));
    }

    [Fact]
    public void Count_units_share_a_dimension_but_still_need_an_explicit_factor()
    {
        Assert.Equal("count", UnitsOfMeasure.Dimension("pc"));
        Assert.Equal("count", UnitsOfMeasure.Dimension("box"));
        Assert.Equal("count", UnitsOfMeasure.Dimension("set"));
        Assert.True(UnitsOfMeasure.Compatible("pc", "box"));
        // Compatibility permits configuration; it never performs an implicit conversion.
        Assert.True(UnitsOfMeasure.Compatible("pc", "set"));
    }
}
