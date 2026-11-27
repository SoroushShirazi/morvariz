// M03 foundation: ambient tenant scope (AsyncLocal flows across awaits, not across threads).

using DentalLab.Application.Tenancy;

namespace DentalLab.Infrastructure.Tenancy;

public sealed class AsyncLocalTenantScope : ITenantScope
{
    private static readonly AsyncLocal<Guid?> _current = new();

    public Guid? CurrentTenantId => _current.Value;

    public IDisposable BeginScope(Guid tenantId)
    {
        var previous = _current.Value;
        _current.Value = tenantId;
        return new Scope(previous);
    }

    private sealed class Scope(Guid? previous) : IDisposable
    {
        private bool _disposed;
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _current.Value = previous;
        }
    }
}
