using NotificationService.Helpers;
using NotificationService.Services;
using NotificationService.Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<RabbitMqSettings>(builder.Configuration.GetSection("RabbitMqSettings"));
builder.Services.Configure<EmailSettings>(builder.Configuration.GetSection("EmailSettings"));

builder.Services.AddSingleton<EmailService>();
builder.Services.AddHostedService<RabbitMqBackgroundService>();

// OpenTelemetry configuration
builder.Services.AddServiceTelemetry("notification-service", includeEntityFrameworkCore: false, additionalSource: "SAD.Messaging");

var app = builder.Build();

app.UseRouting();

app.MapGet("/", () => "Notification Service is Running");

app.Run();
