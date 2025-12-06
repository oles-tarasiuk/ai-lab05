using Microsoft.EntityFrameworkCore;
using FeedbackService.Database;
using FeedbackService.Extensions;
using FeedbackService.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddDbContext<FeedbackDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddJwtAuthentication(builder.Configuration);
builder.Services.AddAuthorization();

builder.Services.AddHttpClient<IOrderServiceHttpClient, OrderServiceHttpClient>(client =>
{
    var orderServiceUrl = builder.Configuration["OrderService:Url"] ?? "http://order-service:8080";
    client.BaseAddress = new Uri(orderServiceUrl);
    client.Timeout = TimeSpan.FromSeconds(30);
})
.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
{
    ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
});

builder.Services.AddScoped<IFeedbackService, FeedbackService.Services.FeedbackService>();

// OpenTelemetry configuration
builder.Services.AddServiceTelemetry("feedback-service");

var app = builder.Build();

// Ensure database is migrated
await app.Services.EnsureDatabaseMigratedAsync<FeedbackDbContext>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
