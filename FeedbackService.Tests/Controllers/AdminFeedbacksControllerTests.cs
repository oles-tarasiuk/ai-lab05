using System.Security.Claims;
using FeedbackService.Controllers;
using FeedbackService.Database;
using FeedbackService.DTOs;
using FeedbackService.Entities;
using FeedbackService.Services;
using FeedbackService.Tests.Helpers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace FeedbackService.Tests.Controllers;

public class AdminFeedbacksControllerTests : IDisposable
{
    private readonly FeedbackDbContext _context;
    private readonly Mock<IFeedbackService> _feedbackServiceMock;
    private readonly Mock<ILogger<AdminFeedbacksController>> _loggerMock;
    private readonly AdminFeedbacksController _controller;

    public AdminFeedbacksControllerTests()
    {
        _context = TestHelpers.CreateInMemoryDbContext();
        _feedbackServiceMock = new Mock<IFeedbackService>();
        _loggerMock = new Mock<ILogger<AdminFeedbacksController>>();
        _controller = new AdminFeedbacksController(_feedbackServiceMock.Object, _loggerMock.Object);
        
        SetupControllerContext();
    }

    private void SetupControllerContext()
    {
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, "1"),
            new Claim(ClaimTypes.Role, "Admin")
        };
        var identity = new ClaimsIdentity(claims, "Test");
        var principal = new ClaimsPrincipal(identity);
        
        _controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = principal }
        };
    }

    [Fact]
    public async Task GetAllFeedbacks_ValidRequest_ReturnsOkResult()
    {
        // Arrange
        var feedbacks = new List<FeedbackDto>
        {
            new FeedbackDto
            {
                Id = 1,
                OrderId = 100,
                CustomerId = 1,
                Rating = 5,
                Comment = "Great service",
                CreatedAtUtc = DateTime.UtcNow
            },
            new FeedbackDto
            {
                Id = 2,
                OrderId = 101,
                CustomerId = 2,
                Rating = 4,
                Comment = "Good service",
                CreatedAtUtc = DateTime.UtcNow.AddDays(-1)
            }
        };

        _feedbackServiceMock
            .Setup(x => x.GetAllFeedbacksAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(feedbacks);

        // Act
        var result = await _controller.GetAllFeedbacks(CancellationToken.None);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result);
        var returnedFeedbacks = Assert.IsAssignableFrom<List<FeedbackDto>>(okResult.Value);
        Assert.Equal(2, returnedFeedbacks.Count);
        Assert.Equal(100, returnedFeedbacks[0].OrderId);
        Assert.Equal(101, returnedFeedbacks[1].OrderId);
    }

    [Fact]
    public async Task GetAllFeedbacks_ServiceThrowsException_ReturnsInternalServerError()
    {
        // Arrange
        _feedbackServiceMock
            .Setup(x => x.GetAllFeedbacksAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Database error"));

        // Act
        var result = await _controller.GetAllFeedbacks(CancellationToken.None);

        // Assert
        var statusCodeResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    [Fact]
    public async Task GetWorkerAverageRatings_ValidRequest_ReturnsOkResult()
    {
        // Arrange
        var ratings = new List<WorkerAverageRatingDto>
        {
            new WorkerAverageRatingDto
            {
                WorkerId = 10,
                WorkerUsername = "Worker 10",
                AverageRating = 4.5,
                TotalRatings = 10
            },
            new WorkerAverageRatingDto
            {
                WorkerId = 11,
                WorkerUsername = "Worker 11",
                AverageRating = 4.2,
                TotalRatings = 8
            }
        };

        _feedbackServiceMock
            .Setup(x => x.GetWorkerAverageRatingsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(ratings);

        // Act
        var result = await _controller.GetWorkerAverageRatings(CancellationToken.None);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result);
        var returnedRatings = Assert.IsAssignableFrom<List<WorkerAverageRatingDto>>(okResult.Value);
        Assert.Equal(2, returnedRatings.Count);
        Assert.Equal(10, returnedRatings[0].WorkerId);
        Assert.Equal(4.5, returnedRatings[0].AverageRating);
    }

    [Fact]
    public async Task GetWorkerAverageRatings_NoRatings_ReturnsEmptyList()
    {
        // Arrange
        _feedbackServiceMock
            .Setup(x => x.GetWorkerAverageRatingsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<WorkerAverageRatingDto>());

        // Act
        var result = await _controller.GetWorkerAverageRatings(CancellationToken.None);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result);
        var returnedRatings = Assert.IsAssignableFrom<List<WorkerAverageRatingDto>>(okResult.Value);
        Assert.Empty(returnedRatings);
    }

    [Fact]
    public async Task GetWorkerAverageRatings_ServiceThrowsException_ReturnsInternalServerError()
    {
        // Arrange
        _feedbackServiceMock
            .Setup(x => x.GetWorkerAverageRatingsAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Database error"));

        // Act
        var result = await _controller.GetWorkerAverageRatings(CancellationToken.None);

        // Assert
        var statusCodeResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(500, statusCodeResult.StatusCode);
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

