using Microsoft.EntityFrameworkCore;
using OrderService.Database;
using OrderService.Extensions;
using OrderService.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddDbContext<OrderDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddJwtAuthentication(builder.Configuration);
builder.Services.AddAuthorization();

builder.Services.AddHttpClient<IWarehouseHttpClient, WarehouseHttpClient>(client =>
{
    var warehouseUrl = builder.Configuration["WarehouseUrl"] ?? "http://warehouse-service:8080";
    client.BaseAddress = new Uri(warehouseUrl);
    client.Timeout = TimeSpan.FromSeconds(30);
})
.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
{
    ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
});

builder.Services.AddHttpClient();

builder.Services.AddScoped<OperationsService>();
builder.Services.AddScoped<WorkOrderService>();

builder.Services.AddSingleton<IRabbitMqProducer, RabbitMqProducer>();
builder.Services.AddScoped<IWarehouseHttpClient, WarehouseHttpClient>();
builder.Services.AddSingleton<ProcessingTracker>();
builder.Services.AddSingleton<ProcessingCompletionConsumer>();

// OpenTelemetry configuration
builder.Services.AddServiceTelemetry("order-service");

var app = builder.Build();

// Ensure database is migrated
await app.Services.EnsureDatabaseMigratedAsync<OrderDbContext>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();