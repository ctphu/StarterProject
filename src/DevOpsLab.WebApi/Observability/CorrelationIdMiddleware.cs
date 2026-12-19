// =============================================================================
// Session 12 - src/DevOpsLab.WebApi/Observability/CorrelationIdMiddleware.cs   (NEW FILE)
//
// NOT COMPILED while these materials were prepared (no .NET SDK / NuGet access
// in the preparation environment). Build and run the test suite before class.
// =============================================================================

using System.Text.RegularExpressions;
using Serilog.Context;

namespace DevOpsLab.WebApi.Observability;

/// <summary>
/// Gives every request ONE id and puts it on every log line the request writes.
///
///   - The caller (or a service in front of us) sent X-Correlation-ID: keep it.
///     Generating a new one would cut the thread that joins the logs of two services.
///   - It did not, or the value is unsafe: generate one.
///   - Return it in the response header, so a user can report "it failed, the
///     code was 7c1e…" - and you can find exactly that request.
/// </summary>
public sealed partial class CorrelationIdMiddleware
{
    public const string HeaderName = "X-Correlation-ID";

    private readonly RequestDelegate _next;

    public CorrelationIdMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = FromRequest(context) ?? Guid.NewGuid().ToString("N");

        // The problem+json body of an error already carries traceId =
        // TraceIdentifier (ExceptionHandlingMiddleware). Make it the same id.
        context.TraceIdentifier = correlationId;

        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        // Every log event written while this request runs - by any class, at
        // any depth - gets the property "correlationId".
        using (LogContext.PushProperty("correlationId", correlationId))
        {
            await _next(context);
        }
    }

    /// <summary>
    /// A header is input from outside. Accept it only if it is short and made of
    /// harmless characters: otherwise a caller could write anything - newlines,
    /// fake JSON, megabytes - into our logs.
    /// </summary>
    private static string? FromRequest(HttpContext context)
    {
        var value = context.Request.Headers[HeaderName].ToString();
        return SafeId().IsMatch(value) ? value : null;
    }

    [GeneratedRegex("^[A-Za-z0-9._-]{8,64}$")]
    private static partial Regex SafeId();
}

public static class CorrelationIdMiddlewareExtensions
{
    public static IApplicationBuilder UseCorrelationId(this IApplicationBuilder app)
        => app.UseMiddleware<CorrelationIdMiddleware>();
}
