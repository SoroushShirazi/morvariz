// M03 foundation: testable UTC clock. Business timestamps are UTC (INV-016);
// the organization's timezone is applied at presentation/SLA layers, never here.

namespace DentalLab.Domain.Common;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
