// Shared pagination clamp: every list endpoint fails closed on page/pageSize.
// page <= 0 → 1, pageSize outside 1..max → default. Call at the top of each
// list handler: var (page, pageSize) = Paged.Of(page, pageSize);
namespace DentalLab.Api.Query;

public static class Paged
{
    public static (int Page, int PageSize) Of(int page, int pageSize, int max = 200, int @default = 50)
        => (page <= 0 ? 1 : page, pageSize is < 1 || pageSize > max ? @default : pageSize);

    public static int Cap(int? limit, int @default = 50, int max = 500)
        => limit is null or <= 0 ? @default : Math.Min(limit.Value, max);
}
