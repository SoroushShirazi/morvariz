// Feature 40: real DNS TXT lookup for domain-ownership challenges.
// Uses the system-configured resolver via DnsClient with a bounded timeout.
// Any failure (NXDOMAIN, timeout, malformed response) surfaces as a failure
// result — verification succeeds only when the exact token is observed.

using DentalLab.Application.Branding;
using DentalLab.Domain.Common;

namespace DentalLab.Infrastructure.Branding;

public sealed class DnsClientTxtResolver : IDnsTxtResolver
{
    public async Task<Result<IReadOnlyList<string>>> GetTxtAsync(string host, CancellationToken ct = default)
    {
        try
        {
            var client = new DnsClient.LookupClient { Timeout = TimeSpan.FromSeconds(8) };
            var response = await client.QueryAsync(host, DnsClient.QueryType.TXT).ConfigureAwait(false);
            if (response.HasError)
                return Result<IReadOnlyList<string>>.Fail(Errors.DependencyUnavailable(
                    $"DNS lookup failed ({response.Header.ResponseCode})."));
            var records = response.Answers.TxtRecords()
                .SelectMany(r => r.Text)
                .ToList();
            return Result<IReadOnlyList<string>>.Ok(records);
        }
        catch (DnsClient.DnsResponseException ex)
        {
            return Result<IReadOnlyList<string>>.Fail(Errors.DependencyUnavailable(
                $"DNS lookup failed ({ex.Code})."));
        }
        catch (Exception ex) when (ex is TimeoutException or OperationCanceledException)
        {
            return Result<IReadOnlyList<string>>.Fail(Errors.DependencyUnavailable("DNS lookup timed out."));
        }
        catch (Exception)
        {
            return Result<IReadOnlyList<string>>.Fail(Errors.DependencyUnavailable("DNS lookup failed."));
        }
    }
}
