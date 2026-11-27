// G45 service-level acceptance: server-side full-history audit export.
// Pure unit tests over a stub IAuditReader (no DB): hard cap + truncation
// flag, formula-injection guard, CSV shape, permission gate. Real-reader
// wiring is covered by AuditExportIntegrationTests (relay → export).

using DentalLab.Application.Audit;
using DentalLab.Application.Identity;

namespace DentalLab.UnitTests;

file sealed class StubAuditReader : IAuditReader
{
    private readonly int _total;
    private readonly Func<int, AuditEntry>? _entry;

    public StubAuditReader(int total, Func<int, AuditEntry>? entry = null)
    {
        _total = total;
        _entry = entry;
    }

    public Task<AuditPage> QueryAsync(
        Guid orgId, string? action, DateTimeOffset? from, DateTimeOffset? to,
        int page, int pageSize, CancellationToken ct = default,
        string? actor = null, string? resourceKind = null, string? resourceId = null)
    {
        var start = (page - 1) * pageSize;
        var items = new List<AuditEntry>();
        for (var i = start; i < Math.Min(start + pageSize, _total); i++)
            items.Add(_entry is null ? Row(i) : _entry(i));
        if (actor is not null) items = items.Where(e => e.ActorId == actor || e.ActorKind == actor).ToList();
        if (resourceKind is not null) items = items.Where(e => e.ResourceKind == resourceKind).ToList();
        if (resourceId is not null) items = items.Where(e => e.ResourceId == resourceId).ToList();
        return Task.FromResult(new AuditPage(items, _total, pageSize));
    }

    public Task<AuditPage> QueryByActorAsync(
        string actorId, int page, int pageSize, CancellationToken ct = default)
    {
        var items = new List<AuditEntry>();
        for (var i = 0; i < _total; i++)
            items.Add(_entry is null ? Row(i) : _entry(i));
        var mine = items.Where(e => e.ActorId == actorId).ToList();
        return Task.FromResult(new AuditPage(mine, mine.Count, pageSize));
    }

    private static AuditEntry Row(int i) => new(
        Guid.NewGuid(), Guid.NewGuid(), "user", $"actor-{i}", "case.created",
        "case", $"case-{i}", "ok", null, null, Guid.NewGuid(),
        DateTimeOffset.UtcNow);
}

public sealed class AuditExportServiceTests
{
    private static MembershipContext Owner() => new(
        Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, true, [], 1);

    [Fact]
    public async Task Export_Caps_At_2000_Rows_With_Truncation_Flag()
    {
        var svc = new AuditExportService(new StubAuditReader(2500));
        var result = await svc.ExportAsync(Owner(), null, null, null);
        Assert.True(result.IsSuccess);
        Assert.Equal(2500, result.Value!.Total);
        Assert.Equal(2000, result.Value.RowCount);
        Assert.True(result.Value.Truncated);
        // Header + exactly 2000 data lines.
        Assert.Equal(2001, result.Value.Csv
            .Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [Fact]
    public async Task Export_Small_History_Is_Not_Truncated()
    {
        var svc = new AuditExportService(new StubAuditReader(3));
        var result = await svc.ExportAsync(Owner(), null, null, null);
        Assert.True(result.IsSuccess);
        Assert.Equal(3, result.Value!.Total);
        Assert.Equal(3, result.Value.RowCount);
        Assert.False(result.Value.Truncated);
    }

    [Fact]
    public async Task Export_Guards_Formula_Cells_And_Keeps_Header_Stable()
    {
        AuditEntry Evil(int i) => new(
            Guid.NewGuid(), Guid.NewGuid(), "user", "actor", "=cmd|evil",
            "case", "c1", "ok", "@mention, with \"quotes\"", "-dash", Guid.NewGuid(),
            new DateTimeOffset(2026, 10, 21, 12, 0, 0, TimeSpan.Zero));
        var svc = new AuditExportService(new StubAuditReader(1, Evil));
        var result = await svc.ExportAsync(Owner(), null, null, null);
        Assert.True(result.IsSuccess);
        var lines = result.Value!.Csv
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.TrimEnd('\r')).ToArray();
        Assert.Equal("time,action,actorKind,actorId,resourceKind,resourceId,outcome,detail,reason,correlationId", lines[0]);
        Assert.Contains("'=cmd|evil", lines[1]);
        Assert.Contains("'@mention, with \"\"quotes\"\"\"", lines[1]);
        Assert.Contains("'-dash", lines[1]);
    }

    [Fact]
    public async Task Export_Requires_Audit_Export_Permission()
    {
        var svc = new AuditExportService(new StubAuditReader(1));
        var bare = new MembershipContext(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, false, ["audit.read"], 1);
        var denied = await svc.ExportAsync(bare, null, null, null);
        Assert.True(denied.IsFailure);
        Assert.Equal("forbidden", denied.Error!.Code);
    }
}
