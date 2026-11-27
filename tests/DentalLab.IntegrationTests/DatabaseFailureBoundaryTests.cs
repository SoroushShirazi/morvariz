// Regression guard for the installed-app evidence: SqlException 1205 (deadlock victim)
// reached the client as an unhandled 500 with no actionable body. The global EF retry
// strategy is deliberately off (a225ee7), so transient SQL failures are mapped at the
// request boundary. These tests drive the REAL GlobalExceptionHandler and assert the
// problem+json contract, the correlation header, and that no SQL/server text leaks.

using System.Reflection;
using System.Text.Json;
using DentalLab.Api.Errors;
using DentalLab.Api.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

public sealed class DatabaseFailureBoundaryTests
{
    private static readonly Guid CorrelationId = Guid.Parse("3f1c9f0e6b8a4c1e9d2b7a5f4c3e2d10");

    // Minimal request services: the handler writes JSON and reads options, never a DbContext.
    private static readonly IServiceProvider RequestServices = new ServiceCollection()
        .AddOptions()
        .AddLogging()
        .BuildServiceProvider();

    [Fact]
    public async Task Deadlock_1205_wrapped_in_DbUpdateException_is_409_retry_safe_with_correlation_id()
    {
        var sql = SimulatedSqlException(1205,
            "Transaction (Process ID 61) was deadlocked on lock resources with another process " +
            "and has been chosen as the deadlock victim. Rerun the transaction. " +
            "SELECT [c].[Id] FROM [cases].[Cases] AS [c]");
        var exception = new DbUpdateException("An error occurred while saving the entity changes.", sql);

        var response = await HandleAsync(exception);

        Assert.Equal(StatusCodes.Status409Conflict, response.Status);
        Assert.Equal("application/problem+json", response.ContentType);
        Assert.Equal(CorrelationId.ToString("N"), response.CorrelationHeader);
        Assert.Equal(CorrelationId.ToString("N"), response.Body.GetProperty("correlationId").GetString());
        Assert.Equal("conflict", response.Body.GetProperty("code").GetString());
        Assert.Equal(409, response.Body.GetProperty("status").GetInt32());
        Assert.Contains("retried safely", response.Body.GetProperty("detail").GetString());

        // No SQL text, table names, server names or stack traces.
        Assert.DoesNotContain("SELECT", response.Text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("[cases]", response.Text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("deadlock", response.Text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("SqlException", response.Text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Lock_timeout_1222_is_409_retry_safe()
    {
        var response = await HandleAsync(SimulatedSqlException(1222,
            "Lock request time out period exceeded. SELECT * FROM [audit].[AuditEvents]"));

        Assert.Equal(StatusCodes.Status409Conflict, response.Status);
        Assert.Equal("conflict", response.Body.GetProperty("code").GetString());
        Assert.Contains("retried safely", response.Body.GetProperty("detail").GetString());
        Assert.DoesNotContain("SELECT", response.Text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Aggregate_wrapped_deadlock_is_409_not_500()
    {
        var exception = new AggregateException(
            new InvalidOperationException("parallel branch"),
            new AggregateException(SimulatedSqlException(1205, "deadlocked")));

        var response = await HandleAsync(exception);

        Assert.Equal(StatusCodes.Status409Conflict, response.Status);
        Assert.Equal("conflict", response.Body.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData(40613)]
    [InlineData(-2)]
    [InlineData(10054)]
    [InlineData(4060)]
    public async Task Transient_connectivity_failure_is_503_dependency_unavailable(int number)
    {
        var response = await HandleAsync(SimulatedSqlException(number,
            "Database 'DentalLabOs' on server 'sql01' is not currently available. " +
            "SELECT 1 FROM [platform].[Organizations]"));

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, response.Status);
        Assert.Equal("application/problem+json", response.ContentType);
        Assert.Equal(CorrelationId.ToString("N"), response.CorrelationHeader);
        Assert.Equal("dependency-unavailable", response.Body.GetProperty("code").GetString());
        Assert.Contains("temporarily unavailable", response.Body.GetProperty("detail").GetString(),
            StringComparison.OrdinalIgnoreCase);
        Assert.Contains("retry", response.Body.GetProperty("detail").GetString(),
            StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("SELECT", response.Text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("sql01", response.Text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Unmapped_sql_error_stays_500_and_leaks_nothing()
    {
        var response = await HandleAsync(SimulatedSqlException(50000,
            "Custom failure from dbo.SomeProcedure"));

        Assert.Equal(StatusCodes.Status500InternalServerError, response.Status);
        Assert.Equal("unexpected", response.Body.GetProperty("code").GetString());
        Assert.DoesNotContain("SomeProcedure", response.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(CorrelationId.ToString("N"), response.CorrelationHeader);
    }

    private static async Task<HandlerResponse> HandleAsync(Exception exception)
    {
        var handler = new GlobalExceptionHandler(
            Microsoft.Extensions.Logging.Abstractions.NullLogger<GlobalExceptionHandler>.Instance);

        var context = new DefaultHttpContext { RequestServices = RequestServices };
        context.Request.Path = "/api/v1/cases";
        context.RequestAborted = CancellationToken.None;
        context.Items[CorrelationIdMiddleware.ItemKey] = CorrelationId;
        context.Response.Body = new MemoryStream();

        var handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);
        Assert.True(handled, "The handler must claim the transient SQL failure.");

        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body);
        var text = await reader.ReadToEndAsync();
        using var document = JsonDocument.Parse(text);

        return new HandlerResponse(
            context.Response.StatusCode,
            context.Response.ContentType ?? string.Empty,
            context.Response.Headers[CorrelationIdMiddleware.HeaderName].ToString(),
            text,
            document.RootElement.Clone());
    }

    /// <summary>
    /// Builds a real <see cref="SqlException"/> with the given number. SqlException has
    /// internal constructors only; this mirrors the EF Core test suite's approach so the
    /// production classifier sees an authentic exception shape (no fakes).
    /// </summary>
    private static SqlException SimulatedSqlException(int number, string message)
    {
        var errors = (SqlErrorCollection)Activator.CreateInstance(
            typeof(SqlErrorCollection), nonPublic: true)!;

        var errorType = typeof(SqlException).Assembly.GetType(
            "Microsoft.Data.SqlClient.SqlError", throwOnError: true)!;
        var errorCtor = errorType
            .GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance)
            .Single(c => c.GetParameters().Select(p => p.ParameterType).SequenceEqual(
            [
                typeof(int), typeof(byte), typeof(byte), typeof(string), typeof(string),
                typeof(string), typeof(int), typeof(int), typeof(Exception)
            ]));
        var error = errorCtor.Invoke(
            [number, (byte)0, (byte)16, "simulated-server", message, "", 1, 0, null]);

        typeof(SqlErrorCollection)
            .GetMethod("Add", BindingFlags.NonPublic | BindingFlags.Instance)!
            .Invoke(errors, [error]);

        var exceptionCtor = typeof(SqlException).GetConstructor(
            BindingFlags.NonPublic | BindingFlags.Instance, binder: null,
            [typeof(string), typeof(SqlErrorCollection), typeof(Exception), typeof(Guid)],
            modifiers: null)!;
        var sql = (SqlException)exceptionCtor.Invoke([message, errors, null, Guid.Empty]);

        Assert.Equal(number, sql.Number);
        return sql;
    }

    private sealed record HandlerResponse(
        int Status, string ContentType, string CorrelationHeader, string Text, JsonElement Body);
}
