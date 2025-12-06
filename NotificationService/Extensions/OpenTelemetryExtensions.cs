using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace NotificationService.Extensions;

public static class OpenTelemetryExtensions
{
    public static IServiceCollection AddServiceTelemetry(
        this IServiceCollection services, 
        string serviceName, 
        string serviceVersion = "1.0.0",
        bool includeEntityFrameworkCore = false,
        string? additionalSource = null)
    {
        return services.AddOpenTelemetry()
            .ConfigureResource(resource => resource
                .AddService(serviceName: serviceName, serviceVersion: serviceVersion))
            .WithTracing(tracing =>
            {
                tracing.AddAspNetCoreInstrumentation(options =>
                {
                    options.RecordException = true;
                });
                
                tracing.AddHttpClientInstrumentation(options =>
                {
                    options.RecordException = true;
                });

                // EntityFrameworkCore instrumentation is skipped for services without EF Core

                if (!string.IsNullOrEmpty(additionalSource))
                {
                    tracing.AddSource(additionalSource);
                }

                tracing.AddOtlpExporter(options =>
                {
                    options.Endpoint = new Uri("http://jaeger:4317");
                });
            })
            .Services;
    }
}

