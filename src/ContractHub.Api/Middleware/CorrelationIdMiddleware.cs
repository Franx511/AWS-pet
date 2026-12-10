using ContractHub.Api.Options;
using Microsoft.Extensions.Options;
using Serilog.Context;

namespace ContractHub.Api.Middleware;

public sealed class CorrelationIdMiddleware
{
    private readonly RequestDelegate _next;
    private readonly string _headerName;

    public CorrelationIdMiddleware(RequestDelegate next, IOptions<ContractHubApiOptions> options)
    {
        _next = next;
        _headerName = options.Value.CorrelationIdHeaderName;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = context.Request.Headers.TryGetValue(_headerName, out var existing)
            && !string.IsNullOrWhiteSpace(existing)
            ? existing.ToString()
            : Guid.NewGuid().ToString("N");

        context.Response.Headers[_headerName] = correlationId;

        // Pushed before the request logger runs below it in the pipeline, so every
        // structured log line for this request — including the request-completed
        // summary — carries the same CorrelationId property.
        using (LogContext.PushProperty("CorrelationId", correlationId))
        {
            await _next(context);
        }
    }
}

public static class CorrelationIdMiddlewareExtensions
{
    public static IApplicationBuilder UseCorrelationId(this IApplicationBuilder app)
        => app.UseMiddleware<CorrelationIdMiddleware>();
}
