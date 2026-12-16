using System.Collections.Concurrent;
using System.Data.Common;
using System.Diagnostics;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace NhatTanHRM.Services;

public sealed class RequestPerformanceMetrics
{
    private int queryCount;
    private long sqlTicks;

    public int QueryCount => Volatile.Read(ref queryCount);
    public double SqlMilliseconds => TimeSpan.FromTicks(Interlocked.Read(ref sqlTicks)).TotalMilliseconds;
    public double ActionMilliseconds { get; set; }
    public double ResultMilliseconds { get; set; }

    public void Record(TimeSpan elapsed)
    {
        Interlocked.Increment(ref queryCount);
        Interlocked.Add(ref sqlTicks, elapsed.Ticks);
    }
}

public sealed class RequestSqlInterceptor(RequestPerformanceMetrics metrics) : DbCommandInterceptor
{
    public override DbDataReader ReaderExecuted(DbCommand command, CommandExecutedEventData eventData, DbDataReader result)
    {
        metrics.Record(eventData.Duration);
        return result;
    }

    public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
        DbDataReader result, CancellationToken cancellationToken = default)
    {
        metrics.Record(eventData.Duration);
        return ValueTask.FromResult(result);
    }

    public override object? ScalarExecuted(DbCommand command, CommandExecutedEventData eventData, object? result)
    {
        metrics.Record(eventData.Duration);
        return result;
    }

    public override ValueTask<object?> ScalarExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
        object? result, CancellationToken cancellationToken = default)
    {
        metrics.Record(eventData.Duration);
        return ValueTask.FromResult(result);
    }

    public override int NonQueryExecuted(DbCommand command, CommandExecutedEventData eventData, int result)
    {
        metrics.Record(eventData.Duration);
        return result;
    }

    public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
        int result, CancellationToken cancellationToken = default)
    {
        metrics.Record(eventData.Duration);
        return ValueTask.FromResult(result);
    }
}

public sealed class RequestTimingFilter(RequestPerformanceMetrics metrics) : IAsyncActionFilter, IAsyncResultFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var timer = Stopwatch.StartNew();
        try { await next(); }
        finally { metrics.ActionMilliseconds = timer.Elapsed.TotalMilliseconds; }
    }

    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        var timer = Stopwatch.StartNew();
        try { await next(); }
        finally { metrics.ResultMilliseconds = timer.Elapsed.TotalMilliseconds; }
    }
}

public static class RequestPerformanceDiagnostics
{
    private static readonly ConcurrentDictionary<string, byte> SeenRoutes = new(StringComparer.Ordinal);

    public static async Task Measure(HttpContext context, RequestDelegate next,
        RequestPerformanceMetrics metrics, ILogger<RequestPerformanceMetrics> logger)
    {
        var timer = Stopwatch.StartNew();
        try { await next(context); }
        finally
        {
            var controller = context.Request.RouteValues["controller"]?.ToString();
            if (controller is not null)
            {
                var action = context.Request.RouteValues["action"]?.ToString() ?? "Request";
                var route = controller + "." + action;
                var firstForRoute = SeenRoutes.TryAdd(route, 0);
                logger.LogInformation("RequestPerf Route={Route} FirstForRoute={FirstForRoute} Status={Status} " +
                    "TotalMs={TotalMs:F1} ActionMs={ActionMs:F1} ResultMs={ResultMs:F1} SqlCount={SqlCount} SqlMs={SqlMs:F1}",
                    route, firstForRoute, context.Response.StatusCode, timer.Elapsed.TotalMilliseconds,
                    metrics.ActionMilliseconds, metrics.ResultMilliseconds, metrics.QueryCount, metrics.SqlMilliseconds);
            }
        }
    }
}
