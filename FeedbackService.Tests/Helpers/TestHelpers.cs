using FeedbackService.Database;
using Microsoft.EntityFrameworkCore;

namespace FeedbackService.Tests.Helpers;

public static class TestHelpers
{
    public static FeedbackDbContext CreateInMemoryDbContext(string? databaseName = null)
    {
        var options = new DbContextOptionsBuilder<FeedbackDbContext>()
            .UseInMemoryDatabase(databaseName ?? Guid.NewGuid().ToString())
            .Options;

        return new FeedbackDbContext(options);
    }
}

