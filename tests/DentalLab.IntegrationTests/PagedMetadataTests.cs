// Pagination metadata contract: list endpoints normalise page/pageSize at the edge
// (Paged.Of) and echo the EFFECTIVE values, so response metadata can never disagree
// with the rows the service actually served. Pure assertions — no DB, no host.

using DentalLab.Api.Query;

namespace DentalLab.IntegrationTests;

public sealed class PagedMetadataTests
{
    // --- Paged.Of: default edge profile (max 200, default 50) ---

    [Theory]
    [InlineData(1, 50, 1, 50)]           // valid input round-trips unchanged
    [InlineData(9, 200, 9, 200)]         // pageSize == max stays
    [InlineData(4, 1, 4, 1)]             // pageSize == 1 stays
    [InlineData(0, 50, 1, 50)]           // page 0 → 1 (paging is 1-based)
    [InlineData(-7, 50, 1, 50)]          // negative page → 1
    [InlineData(3, 0, 3, 50)]            // pageSize 0 → default
    [InlineData(3, -25, 3, 50)]          // negative pageSize → default
    [InlineData(3, 201, 3, 50)]          // pageSize over max → default
    [InlineData(3, int.MaxValue, 3, 50)] // huge pageSize → default, never the raw value
    [InlineData(int.MaxValue, 50, int.MaxValue, 50)] // page itself is never capped
    public void Of_Default_Profile_Is_One_Based_And_Fails_Closed(int page, int pageSize,
        int expectedPage, int expectedPageSize)
    {
        var (effectivePage, effectivePageSize) = Paged.Of(page, pageSize);

        Assert.Equal(expectedPage, effectivePage);
        Assert.Equal(expectedPageSize, effectivePageSize);
    }

    // --- Paged.Of: profile overrides must be honoured, not ignored ---

    [Theory]
    [InlineData(1, 100, 1, 100)] // at the custom max
    [InlineData(1, 101, 1, 50)]  // one over the custom max → default
    [InlineData(0, 0, 1, 50)]
    public void Of_Honours_Custom_Max(int page, int pageSize, int expectedPage, int expectedPageSize)
    {
        var (effectivePage, effectivePageSize) = Paged.Of(page, pageSize, max: 100);

        Assert.Equal(expectedPage, effectivePage);
        Assert.Equal(expectedPageSize, effectivePageSize);
    }

    [Theory]
    [InlineData(2, 0, 2, 25)]   // explicit default wins over the built-in 50
    [InlineData(2, 500, 2, 25)]
    [InlineData(2, 25, 2, 25)]  // a valid value is not replaced by the default
    public void Of_Honours_Custom_Default(int page, int pageSize, int expectedPage, int expectedPageSize)
    {
        var (effectivePage, effectivePageSize) = Paged.Of(page, pageSize, max: 200, @default: 25);

        Assert.Equal(expectedPage, effectivePage);
        Assert.Equal(expectedPageSize, effectivePageSize);
    }

    // --- Route profiles: the edge range must match the service clamp ---

    [Fact]
    public void InventoryCounts_Edge_Profile_Matches_Service_Clamp()
    {
        // InventoryCountService.SearchCountsAsync clamps pageSize outside 1..200 to 25.
        var (page, pageSize) = Paged.Of(2, 500, max: 200, @default: 25);

        Assert.Equal(2, page);
        Assert.Equal(25, pageSize);
        // Already inside the service range, so the service cannot clamp again and
        // the echoed metadata stays truthful.
        Assert.InRange(pageSize, 1, 200);
    }

    [Fact]
    public void WorkflowIntelligence_Edge_Profile_Never_Exceeds_Service_MaxPageSize()
    {
        // WorkflowIntelligenceService.MaxPageSize = 100.
        var (page, pageSize) = Paged.Of(0, 250, max: 100);

        Assert.Equal(1, page);
        Assert.Equal(50, pageSize);
        Assert.InRange(pageSize, 1, 100);
    }

    // --- Echo safety: normalising twice must be a no-op ---

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1, -1)]
    [InlineData(1, 1)]
    [InlineData(4, 200)]
    [InlineData(4, 5000)]
    [InlineData(4, int.MaxValue)]
    public void Of_Is_Idempotent_So_Echoed_Metadata_Is_The_Applied_Paging(int page, int pageSize)
    {
        var (firstPage, firstSize) = Paged.Of(page, pageSize);
        var (secondPage, secondSize) = Paged.Of(firstPage, firstSize);

        Assert.Equal((firstPage, firstSize), (secondPage, secondSize));
    }

    // --- Paged.Cap: single-limit list profile (max 500, default 50) ---

    [Theory]
    [InlineData(null, 50)]          // absent limit → default
    [InlineData(0, 50)]             // non-positive → default
    [InlineData(-3, 50)]
    [InlineData(1, 1)]
    [InlineData(120, 120)]          // inside max → unchanged
    [InlineData(500, 500)]          // at max
    [InlineData(501, 500)]          // over max → capped, not defaulted
    [InlineData(int.MaxValue, 500)]
    public void Cap_Defaults_Invalid_Limits_And_Caps_Oversized_Ones(int? limit, int expected)
    {
        Assert.Equal(expected, Paged.Cap(limit));
    }

    [Theory]
    [InlineData(null, 20)]
    [InlineData(0, 20)]
    [InlineData(19, 19)]
    public void Cap_Honours_Custom_Default(int? limit, int expected)
    {
        Assert.Equal(expected, Paged.Cap(limit, @default: 20));
    }

    [Theory]
    [InlineData(99, 99)]
    [InlineData(100, 100)]
    [InlineData(101, 100)]
    public void Cap_Honours_Custom_Max(int limit, int expected)
    {
        Assert.Equal(expected, Paged.Cap(limit, max: 100));
    }

    // --- Envelope: the wire response carries the paging actually applied ---

    [Fact]
    public void Of_Envelope_Echoes_Applied_Paging_And_The_Enforced_Max()
    {
        // A caller asking for page 0 / pageSize 5000 is served page 1 / 50; the
        // envelope must say so instead of repeating the raw request.
        var (page, pageSize) = Paged.Of(0, 5000);
        var envelope = Paged.Of(new[] { "a", "b" }, total: 2, page, pageSize);

        Assert.Equal(new[] { "a", "b" }, envelope.Items);
        Assert.Equal(2, envelope.Total);
        Assert.Equal(1, envelope.Page);
        Assert.Equal(50, envelope.PageSize);
        Assert.Equal(Paged.DefaultMax, envelope.Max);
    }

    [Fact]
    public void Of_Envelope_Honours_A_Custom_Profile_Max()
    {
        var (page, pageSize) = Paged.Of(0, 250, max: 100);
        var envelope = Paged.Of(Array.Empty<int>(), total: 0, page, pageSize, max: 100);

        Assert.Equal(1, envelope.Page);
        Assert.Equal(50, envelope.PageSize);
        Assert.Equal(100, envelope.Max);
    }

    [Fact]
    public void Of_Envelope_Materialises_A_Lazy_Projection_Once()
    {
        var enumerations = 0;
        IEnumerable<int> Project()
        {
            enumerations++;
            yield return 1;
            yield return 2;
        }

        var envelope = Paged.Of(Project(), total: 2, page: 1, pageSize: 50);

        Assert.Equal(1, enumerations);
        Assert.Equal(new[] { 1, 2 }, envelope.Items);
    }

    [Fact]
    public void Of_Envelope_Serialises_The_Documented_Wire_Shape()
    {
        // Minimal APIs serialise with JsonSerializerDefaults.Web; pin the names
        // so a rename cannot silently drop metadata the client relies on.
        var envelope = Paged.Of(new[] { "row" }, total: 1, page: 1, pageSize: 50);
        var json = System.Text.Json.JsonSerializer.Serialize(
            envelope, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));

        using var document = System.Text.Json.JsonDocument.Parse(json);
        var root = document.RootElement;
        Assert.Equal("row", root.GetProperty("items")[0].GetString());
        Assert.Equal(1, root.GetProperty("total").GetInt32());
        Assert.Equal(1, root.GetProperty("page").GetInt32());
        Assert.Equal(50, root.GetProperty("pageSize").GetInt32());
        Assert.Equal(200, root.GetProperty("max").GetInt32());
    }
}
