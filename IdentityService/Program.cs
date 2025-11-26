using Microsoft.EntityFrameworkCore;
using IdentityService.Database;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddDbContext<IdentityDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// OpenTelemetry configuration
builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource
        .AddService(serviceName: "identity-service", serviceVersion: "1.0.0"))
    .WithTracing(tracing => tracing
        .AddAspNetCoreInstrumentation(options =>
        {
            options.RecordException = true;
        })
        .AddHttpClientInstrumentation(options =>
        {
            options.RecordException = true;
        })
        .AddEntityFrameworkCoreInstrumentation(options =>
        {
            options.SetDbStatementForText = true;
            options.EnrichWithIDbCommand = (activity, command) =>
            {
                activity.SetTag("db.command.text", command.CommandText);
            };
        })
        .AddOtlpExporter(options =>
        {
            options.Endpoint = new Uri("http://jaeger:4317");
        }));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
    context.Database.Migrate();
    
    // Seed initial users if database is empty
    if (!context.Users.Any())
    {
        SeedUsers(context);
    }
}

static void SeedUsers(IdentityDbContext context)
{
    var users = new[]
    {
        new IdentityService.Entities.User
        {
            Username = "admin",
            Email = "admin@example.com",
            PasswordHash = IdentityService.Helpers.PasswordHasher.HashPassword("password"),
            Role = "Admin"
        },
        new IdentityService.Entities.User
        {
            Username = "customer1",
            Email = "oles.tarasiuk.pz.2022@lpnu.ua",
            PasswordHash = IdentityService.Helpers.PasswordHasher.HashPassword("password123"),
            Role = "Customer"
        },
        new IdentityService.Entities.User
        {
            Username = "worker1",
            Email = "otarasuk9@gmail.com",
            PasswordHash = IdentityService.Helpers.PasswordHasher.HashPassword("password123"),
            Role = "Worker"
        },
        new IdentityService.Entities.User
        {
            Username = "worker2",
            Email = "worker2@example.com",
            PasswordHash = IdentityService.Helpers.PasswordHasher.HashPassword("password123"),
            Role = "Worker"
        }
    };

    context.Users.AddRange(users);
    context.SaveChanges();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapControllers();
app.Run();
