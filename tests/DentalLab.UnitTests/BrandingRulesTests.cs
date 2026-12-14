// Feature 40: pure branding rule tests (no I/O).

using DentalLab.Application.Branding;
using DentalLab.Application.Branding.Ports;
using DentalLab.Domain.Branding;
using Microsoft.Extensions.Options;

namespace DentalLab.UnitTests;

public sealed class BrandingRulesTests
{
    [Theory]
    [InlineData("#ffffff", true)]
    [InlineData("#000000", true)]
    [InlineData("#a1B2c3", true)]
    [InlineData("ffffff", false)]
    [InlineData("#fff", false)]
    [InlineData("#gggggg", false)]
    [InlineData("#ffffff00", false)]
    [InlineData("red", false)]
    [InlineData(null, false)]
    public void Hex_validation_accepts_only_rrggbb(string? value, bool expected)
    {
        Assert.Equal(expected, BrandingRules.IsHexColor(value));
    }

    [Fact]
    public void Contrast_ratio_black_on_white_is_21()
    {
        Assert.Equal(21.0, BrandingRules.ContrastRatio("#000000", "#ffffff"), precision: 5);
    }

    [Fact]
    public void Contrast_ratio_is_symmetric_and_minimum_1()
    {
        Assert.Equal(
            BrandingRules.ContrastRatio("#123456", "#abcdef"),
            BrandingRules.ContrastRatio("#abcdef", "#123456"), precision: 10);
        Assert.True(BrandingRules.ContrastRatio("#777777", "#777777") >= 1.0);
    }

    [Fact]
    public void Suggest_foreground_picks_readable_side()
    {
        Assert.Equal("#000000", BrandingRules.SuggestForeground("#ffffff"));
        Assert.Equal("#ffffff", BrandingRules.SuggestForeground("#000000"));
        // Mid gray fails AA on white (3.95) but passes on black (5.32).
        Assert.Equal("#000000", BrandingRules.SuggestForeground("#808080"));
    }

    [Fact]
    public void Image_dimensions_reject_garbage_and_parse_png_bounds()
    {
        using var garbage = new MemoryStream(new byte[] { 1, 2, 3, 4 });
        Assert.False(ImageDimensions.TryRead(garbage, "image/png", out _, out _));
        using var tiny = new MemoryStream(Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+/p9sAAAAASUVORK5CYII="));
        Assert.True(ImageDimensions.TryRead(tiny, "image/png", out var w, out var h));
        Assert.Equal((1, 1), (w, h));
        using var emptyJpg = new MemoryStream(new byte[] { 0xFF, 0xD8, 0xFF, 0xD9 });
        Assert.False(ImageDimensions.TryRead(emptyJpg, "image/jpeg", out _, out _));
    }

    [Fact]
    public void NormalizeHexColor_lowercases_for_stable_storage()
    {
        Assert.Equal("#abcdef", BrandingRules.NormalizeHexColor("#ABCDEF"));
    }

    private sealed class StubDomainStore : IOrganizationDomainStore
    {
        private readonly OrganizationDomain? _row;
        public StubDomainStore(OrganizationDomain? row) => _row = row;
        public Task<OrganizationDomain?> GetAsync(Guid domainId, CancellationToken ct = default) => Task.FromResult(_row);
        public Task<OrganizationDomain?> GetByHostAsync(string hostLower, CancellationToken ct = default) =>
            Task.FromResult(_row is not null && _row.HostLower == hostLower ? _row : null);
        public Task<List<OrganizationDomain>> ListByOrgAsync(Guid orgId, CancellationToken ct = default) =>
            Task.FromResult(_row is null ? new List<OrganizationDomain>() : new List<OrganizationDomain> { _row });
        public Task AddAsync(OrganizationDomain domain, CancellationToken ct = default) => Task.CompletedTask;
        public Task UpdateAsync(OrganizationDomain domain, CancellationToken ct = default) => Task.CompletedTask;
    }

    private static OrganizationDomainService NormalizeService(string[]? reserved = null) =>
        new(null!, null!, null!, null!, null!, null!, null!,
            Options.Create(new BrandingOptions { ReservedHosts = reserved ?? [] }));

    [Theory]
    [InlineData("Studio.Example.COM.", "studio.example.com")]
    [InlineData("  SHOP.example.com  ", "shop.example.com")]
    [InlineData("münchen.example.com", "xn--mnchen-3ya.example.com")]
    public void NormalizeHost_accepts_valid_hostnames(string input, string expected)
    {
        Assert.Equal(expected, NormalizeService().NormalizeHost(input));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://example.com")]
    [InlineData("example.com/path")]
    [InlineData("example.com:8443")]
    [InlineData("example.com?x=1")]
    [InlineData("192.168.1.10")]
    [InlineData("localhost")]
    [InlineData("svc.internal")]
    [InlineData("x.test")]
    [InlineData("-bad.example.com")]
    [InlineData("a")]
    public void NormalizeHost_rejects_non_domain_input(string? input)
    {
        Assert.Null(NormalizeService().NormalizeHost(input));
    }

    [Fact]
    public void NormalizeHost_rejects_reserved_hosts()
    {
        Assert.Null(NormalizeService(["portal.example.com"]).NormalizeHost("portal.example.com"));
    }

    [Fact]
    public async Task Host_resolver_only_maps_verified_active_domains()
    {
        var org = Guid.NewGuid();
        var active = new OrganizationDomain
        {
            DomainId = Guid.NewGuid(), OrgId = org, HostLower = "shop.example.com",
            Status = OrganizationDomainStatuses.Active
        };
        var resolver = new BrandingHostResolver(new StubDomainStore(active));
        Assert.Equal(org, await resolver.ResolveOrgIdAsync("SHOP.example.com."));
        Assert.Equal(org, await resolver.ResolveOrgIdAsync("shop.example.com:443"));

        var pending = new OrganizationDomain
        {
            DomainId = Guid.NewGuid(), OrgId = org, HostLower = "shop.example.com",
            Status = OrganizationDomainStatuses.Verified
        };
        var pendingResolver = new BrandingHostResolver(new StubDomainStore(pending));
        Assert.Null(await pendingResolver.ResolveOrgIdAsync("shop.example.com"));

        var empty = new BrandingHostResolver(new StubDomainStore(null));
        Assert.Null(await empty.ResolveOrgIdAsync("unknown.example.com"));
        Assert.Null(await empty.ResolveOrgIdAsync(null));
        Assert.Null(await empty.ResolveOrgIdAsync(""));
    }
}
