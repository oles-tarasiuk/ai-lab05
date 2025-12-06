using NotificationService.Helpers;
using NotificationService.Services;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<RabbitMqSettings>(builder.Configuration.GetSection("RabbitMqSettings"));
builder.Services.Configure<EmailSettings>(builder.Configuration.GetSection("EmailSettings"));

builder.Services.AddSingleton<EmailService>();
builder.Services.AddHostedService<RabbitMqBackgroundService>();

builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource
        .AddService(serviceName: "notification-service", serviceVersion: "1.0.0"))
    .WithTracing(tracing => tracing
        .AddAspNetCoreInstrumentation(options => { options.RecordException = true; })
        .AddHttpClientInstrumentation(options => { options.RecordException = true; })
        .AddSource("SAD.Messaging")
        .AddOtlpExporter(options => { options.Endpoint = new Uri("http://jaeger:4317"); }));

var app = builder.Build();

app.UseRouting();

app.MapGet("/", () => "Notification Service is Running");

app.Run();
