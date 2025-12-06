using FeedbackService.Database;
using FeedbackService.DTOs;
using FeedbackService.Entities;
using FeedbackService.Services;
using FeedbackService.Tests.Helpers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace FeedbackService.Tests.Services;

public class FeedbackServiceTests : IDisposable
{
    private readonly FeedbackDbContext _context;
    private readonly Mock<ILogger<FeedbackService.Services.FeedbackService>> _loggerMock;
    private readonly FeedbackService.Services.FeedbackService _feedbackService;

    public FeedbackServiceTests()
    {
        _context = TestHelpers.CreateInMemoryDbContext();
        _loggerMock = new Mock<ILogger<FeedbackService.Services.FeedbackService>>();
        _feedbackService = new FeedbackService.Services.FeedbackService(_context);
    }

    [Fact]
    public async Task CreateFeedbackAsync_ValidData_ReturnsFeedbackDto()
    {
        // Arrange
        var customerId = 1;
        var dto = new CreateFeedbackDto
        {
            OrderId = 100,
            Rating = 5,
            Comment = "Excellent service!",
            WorkerRatings = new List<WorkerRatingDto>
            {
                new WorkerRatingDto { WorkerId = 10, Rating = 5 },
                new WorkerRatingDto { WorkerId = 11, Rating = 4 }
            }
        };

        // Act
        var result = await _feedbackService.CreateFeedbackAsync(customerId, dto);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(customerId, result.CustomerId);
        Assert.Equal(dto.OrderId, result.OrderId);
        Assert.Equal(dto.Rating, result.Rating);
        Assert.Equal(dto.Comment, result.Comment);
        Assert.Equal(2, result.WorkerRatings.Count);
        
        var feedback = await _context.Feedbacks.Include(f => f.WorkerRatings).FirstOrDefaultAsync();
        Assert.NotNull(feedback);
        Assert.Equal(2, feedback.WorkerRatings.Count);
    }

    [Fact]
    public async Task CreateFeedbackAsync_InvalidRating_ThrowsArgumentException()
    {
        // Arrange
        var customerId = 1;
        var dto = new CreateFeedbackDto
        {
            OrderId = 100,
            Rating = 6, // Invalid: should be 1-5
            Comment = "Test"
        };

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => 
            _feedbackService.CreateFeedbackAsync(customerId, dto));
    }

    [Fact]
    public async Task CreateFeedbackAsync_DuplicateFeedback_ThrowsInvalidOperationException()
    {
        // Arrange
        var customerId = 1;
        var orderId = 100;
        
        // Create first feedback
        var existingFeedback = new Feedback
        {
            OrderId = orderId,
            CustomerId = customerId,
            Rating = 4,
            Comment = "First feedback"
        };
        _context.Feedbacks.Add(existingFeedback);
        await _context.SaveChangesAsync();

        var dto = new CreateFeedbackDto
        {
            OrderId = orderId,
            Rating = 5,
            Comment = "Second feedback"
        };

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => 
            _feedbackService.CreateFeedbackAsync(customerId, dto));
    }

    [Fact]
    public async Task GetFeedbackByOrderIdAsync_ExistingFeedback_ReturnsFeedbackDto()
    {
        // Arrange
        var customerId = 1;
        var orderId = 100;
        var feedback = new Feedback
        {
            OrderId = orderId,
            CustomerId = customerId,
            Rating = 5,
            Comment = "Great service",
            WorkerRatings = new List<WorkerRating>
            {
                new WorkerRating { WorkerId = 10, Rating = 5 }
            }
        };
        _context.Feedbacks.Add(feedback);
        await _context.SaveChangesAsync();

        // Act
        var result = await _feedbackService.GetFeedbackByOrderIdAsync(orderId, customerId);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(orderId, result.OrderId);
        Assert.Equal(customerId, result.CustomerId);
        Assert.Equal(5, result.Rating);
        Assert.Single(result.WorkerRatings);
    }

    [Fact]
    public async Task GetFeedbackByOrderIdAsync_NonExistentFeedback_ReturnsNull()
    {
        // Arrange
        var customerId = 1;
        var orderId = 999;

        // Act
        var result = await _feedbackService.GetFeedbackByOrderIdAsync(orderId, customerId);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task GetAllFeedbacksAsync_ReturnsAllFeedbacks()
    {
        // Arrange
        var feedbacks = new List<Feedback>
        {
            new Feedback { OrderId = 100, CustomerId = 1, Rating = 5, CreatedAtUtc = DateTime.UtcNow.AddDays(-2) },
            new Feedback { OrderId = 101, CustomerId = 2, Rating = 4, CreatedAtUtc = DateTime.UtcNow.AddDays(-1) },
            new Feedback { OrderId = 102, CustomerId = 3, Rating = 3, CreatedAtUtc = DateTime.UtcNow }
        };
        _context.Feedbacks.AddRange(feedbacks);
        await _context.SaveChangesAsync();

        // Act
        var result = await _feedbackService.GetAllFeedbacksAsync();

        // Assert
        Assert.Equal(3, result.Count);
        // Should be ordered by CreatedAtUtc descending (newest first)
        Assert.True(result[0].CreatedAtUtc >= result[1].CreatedAtUtc);
        Assert.True(result[1].CreatedAtUtc >= result[2].CreatedAtUtc);
    }

    [Fact]
    public async Task GetWorkerAverageRatingsAsync_CalculatesAveragesCorrectly()
    {
        // Arrange
        var feedback1 = new Feedback
        {
            OrderId = 100,
            CustomerId = 1,
            Rating = 5,
            WorkerRatings = new List<WorkerRating>
            {
                new WorkerRating { WorkerId = 10, Rating = 5 },
                new WorkerRating { WorkerId = 11, Rating = 4 }
            }
        };
        var feedback2 = new Feedback
        {
            OrderId = 101,
            CustomerId = 2,
            Rating = 4,
            WorkerRatings = new List<WorkerRating>
            {
                new WorkerRating { WorkerId = 10, Rating = 3 },
                new WorkerRating { WorkerId = 12, Rating = 5 }
            }
        };
        _context.Feedbacks.AddRange(feedback1, feedback2);
        await _context.SaveChangesAsync();

        // Act
        var result = await _feedbackService.GetWorkerAverageRatingsAsync();

        // Assert
        Assert.Equal(3, result.Count); // 3 unique workers
        
        var worker10 = result.First(w => w.WorkerId == 10);
        Assert.Equal(4.0, worker10.AverageRating); // (5 + 3) / 2 = 4
        Assert.Equal(2, worker10.TotalRatings);
        
        var worker11 = result.First(w => w.WorkerId == 11);
        Assert.Equal(4.0, worker11.AverageRating);
        Assert.Equal(1, worker11.TotalRatings);
        
        var worker12 = result.First(w => w.WorkerId == 12);
        Assert.Equal(5.0, worker12.AverageRating);
        Assert.Equal(1, worker12.TotalRatings);
    }

    [Fact]
    public async Task OrderHasFeedbackAsync_WithFeedback_ReturnsTrue()
    {
        // Arrange
        var customerId = 1;
        var orderId = 100;
        var feedback = new Feedback
        {
            OrderId = orderId,
            CustomerId = customerId,
            Rating = 5
        };
        _context.Feedbacks.Add(feedback);
        await _context.SaveChangesAsync();

        // Act
        var result = await _feedbackService.OrderHasFeedbackAsync(orderId, customerId);

        // Assert
        Assert.True(result);
    }

    [Fact]
    public async Task OrderHasFeedbackAsync_WithoutFeedback_ReturnsFalse()
    {
        // Arrange
        var customerId = 1;
        var orderId = 999;

        // Act
        var result = await _feedbackService.OrderHasFeedbackAsync(orderId, customerId);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task CreateFeedbackAsync_InvalidWorkerRating_ThrowsArgumentException()
    {
        // Arrange
        var customerId = 1;
        var dto = new CreateFeedbackDto
        {
            OrderId = 100,
            Rating = 5,
            WorkerRatings = new List<WorkerRatingDto>
            {
                new WorkerRatingDto { WorkerId = 10, Rating = 6 } // Invalid: should be 1-5
            }
        };

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => 
            _feedbackService.CreateFeedbackAsync(customerId, dto));
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            _context?.Dispose();
        }
    }
}

