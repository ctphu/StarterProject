// =============================================================================
// Session 12 - src/DevOpsLab.WebApi/Observability/ObservabilityExtensions.cs   (NEW FILE)
//
// NOT COMPILED while these materials were prepared. Build and test before class.
// =============================================================================

using System.Reflection;
using Prometheus;
using Serilog;
using Serilog.Events;

namespace DevOpsLab.WebApi.Observability;

/// <summary>
/// The three things that make a running instance observable, in one place and
/// in the one order that works:
///
///   correlation id  -> first, so every later log line carries it
///   HTTP metrics    -> outside the exception handler, so a 500 is counted as a 500
///   request log     -> one summary line per request, with the id, the endpoint,
///                      the status code and the duration
/// </summary>
public static class ObservabilityExtensions
{
    /// <summary>"0.3.0+4f2a9c1…" (what the SDK writes) -> "0.3.0".</summary>
    public static string ApplicationVersion { get; } =
        (typeof(ObservabilityExtensions).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0")
        .Split('+')[0];

    // Always 1. Its only job is the label: "which version is this process?"
    // Prometheus adds environment and colour to it (prometheus.yml).
    private static readonly Gauge BuildInfo = Metrics.CreateGauge(
        "devopslab_build_info",
        "Always 1. The version label says which release this process is running.",
        "version");

    public static WebApplication UseObservability(this WebApplication app)
    {
        BuildInfo.WithLabels(ApplicationVersion).Set(1);

        app.UseCorrelationId();

        // http_requests_received_total, http_request_duration_seconds,
        // http_requests_in_progress - labelled by code, method and endpoint.
        app.UseHttpMetrics();

        app.UseSerilogRequestLogging(options =>
        {
            // A 5xx is an error. Health checks and scrapes arrive every few
            // seconds: logged at Verbose, i.e. not at all - they would drown
            // the lines that matter.
            options.GetLevel = (httpContext, _, exception) =>
                exception is not null || httpContext.Response.StatusCode >= 500
                    ? LogEventLevel.Error
                    : IsNoise(httpContext.Request.Path)
                        ? LogEventLevel.Verbose
                        : LogEventLevel.Information;

            // The route TEMPLATE ("/api/products/{id:guid}"), not the path
            // ("/api/products/3f2c…"): one value per endpoint, so it can be
            // filtered and counted.
            options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
            {
                var endpoint = (httpContext.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText;
                diagnosticContext.Set("endpoint", endpoint ?? "(no endpoint)");
            };
        });

        return app;
    }

    /// <summary>GET /metrics, in the Prometheus text format.</summary>
    public static IEndpointRouteBuilder MapObservability(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapMetrics();
        return endpoints;
    }

    private static bool IsNoise(PathString path) =>
        path.StartsWithSegments("/healthz") || path.StartsWithSegments("/metrics");
}
