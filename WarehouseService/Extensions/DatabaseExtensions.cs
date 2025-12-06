using Microsoft.EntityFrameworkCore;

namespace WarehouseService.Extensions;

public static class DatabaseExtensions
{
    /// <summary>
    /// Ensures database is migrated on application startup
    /// </summary>
    public static async Task EnsureDatabaseMigratedAsync<TContext>(this IServiceProvider serviceProvider) 
        where TContext : DbContext
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<TContext>();
        await context.Database.MigrateAsync();
    }
}

