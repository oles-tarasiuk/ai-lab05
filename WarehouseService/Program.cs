using Microsoft.EntityFrameworkCore;
using WarehouseService.Database;
using WarehouseService.Extensions;
using WarehouseService.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddDbContext<WarehouseDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddJwtAuthentication(builder.Configuration);
builder.Services.AddAuthorization();

builder.Services.AddHostedService<OrderCompletedConsumer>();

builder.Services.AddServiceTelemetry("warehouse-service", additionalSource: "SAD.Messaging");

var app = builder.Build();

// Ensure database is migrated
await app.Services.EnsureDatabaseMigratedAsync<WarehouseDbContext>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();