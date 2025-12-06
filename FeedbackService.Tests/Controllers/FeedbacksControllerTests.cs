using System.Security.Claims;
using System.Text.Json;
using FeedbackService.Controllers;
using FeedbackService.Database;
using FeedbackService.DTOs;
using FeedbackService.Entities;
using FeedbackService.Services;
using FeedbackService.Tests.Helpers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace FeedbackService.Tests.Controllers;

public class FeedbacksControllerTests : IDisposable
{
    private readonly FeedbackDbContext _context;
    private readonly Mock<IFeedbackService> _feedbackServiceMock;
    private readonly Mock<IOrderServiceHttpClient> _orderServiceHttpClientMock;
    private readonly Mock<ILogger<FeedbacksController>> _loggerMock;
    private readonly FeedbacksController _controller;

    public FeedbacksControllerTests()
    {
        _context = TestHelpers.CreateInMemoryDbContext();
        _feedbackServiceMock = new Mock<IFeedbackService>();
        _orderServiceHttpClientMock = new Mock<IOrderServiceHttpClient>();
        _loggerMock = new Mock<ILogger<FeedbacksController>>();
        _controller = new FeedbacksController(
            _feedbackServiceMock.Object,
            _orderServiceHttpClientMock.Object,
            _loggerMock.Object);
        
        SetupControllerContext();
    }

    private void SetupControllerContext()
    {
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, "1"),
            new Claim(ClaimTypes.Role, "Customer")
        };
        var identity = new ClaimsIdentity(claims, "Test");
        var principal = new ClaimsPrincipal(identity);
        
        _controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = principal,
                Request = { Headers = { ["Authorization"] = "Bearer test-token" } }
            }
        };
    }

    [Fact]
    public async Task GetCompletedOrders_ValidRequest_ReturnsOkResult()
    {
        // Arrange
        var completedOrders = new List<CompletedOrderDto>
        {
            new CompletedOrderDto
            {
                Id = 100,
                Description = "Test Order 1",
                StartDateUtc = DateTime.UtcNow.AddDays(-5),
                EndDateUtc = DateTime.UtcNow,
                Workers = new List<WorkerInfoDto>
                {
                    new WorkerInfoDto { Id = 10, Username = "Worker1" }
                },
                HasFeedback = false
            }
        };

        _orderServiceHttpClientMock
            .Setup(x => x.GetCompletedOrdersByCustomerIdAsync(1, It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(completedOrders);
        
        _feedbackServiceMock
            .Setup(x => x.OrderHasFeedbackAsync(100, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        // Act
        var result = await _controller.GetCompletedOrders(null, CancellationToken.None);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result);
        var returnedOrders = Assert.IsAssignableFrom<List<CompletedOrderDto>>(okResult.Value);
        Assert.Single(returnedOrders);
        Assert.Equal(100, returnedOrders[0].Id);
    }

    [Fact]
    public async Task GetCompletedOrders_NoUserId_ReturnsUnauthorized()
    {
        // Arrange
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.Role, "Customer")
        };
        var identity = new ClaimsIdentity(claims, "Test");
        var principal = new ClaimsPrincipal(identity);
        
        _controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = principal }
        };

        // Act
        var result = await _controller.GetCompletedOrders(null, CancellationToken.None);

        // Assert
        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task CreateFeedback_ValidRequest_ReturnsCreatedResult()
    {
        // Arrange
        var dto = new CreateFeedbackDto
        {
            OrderId = 100,
            Rating = 5,
            Comment = "Great service!",
            WorkerRatings = new List<WorkerRatingDto>
            {
                new WorkerRatingDto { WorkerId = 10, Rating = 5 }
            }
        };

        var order = new CompletedOrderDto
        {
            Id = 100,
            Description = "Test Order",
            Workers = new List<WorkerInfoDto>
            {
                new WorkerInfoDto { Id = 10, Username = "Worker1" }
            }
        };

        var feedbackDto = new FeedbackDto
        {
            Id = 1,
            OrderId = 100,
            CustomerId = 1,
            Rating = 5,
            Comment = "Great service!",
            CreatedAtUtc = DateTime.UtcNow,
            WorkerRatings = dto.WorkerRatings.Select(wr => new WorkerRatingDto
            {
                WorkerId = wr.WorkerId,
                Rating = wr.Rating
            }).ToList()
        };

        _orderServiceHttpClientMock
            .Setup(x => x.GetOrderWithWorkersAsync(100, It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(order);
        
        _feedbackServiceMock
            .Setup(x => x.CreateFeedbackAsync(1, dto, It.IsAny<CancellationToken>()))
            .ReturnsAsync(feedbackDto);

        // Act
        var result = await _controller.CreateFeedback(dto, null, CancellationToken.None);

        // Assert
        var createdResult = Assert.IsType<CreatedAtActionResult>(result);
        var returnedFeedback = Assert.IsType<FeedbackDto>(createdResult.Value);
        Assert.Equal(100, returnedFeedback.OrderId);
        Assert.Equal(5, returnedFeedback.Rating);
    }

    [Fact]
    public async Task CreateFeedback_OrderNotFound_ReturnsNotFound()
    {
        // Arrange
        var dto = new CreateFeedbackDto
        {
            OrderId = 999,
            Rating = 5
        };

        _orderServiceHttpClientMock
            .Setup(x => x.GetOrderWithWorkersAsync(999, It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((CompletedOrderDto?)null);

        // Act
        var result = await _controller.CreateFeedback(dto, null, CancellationToken.None);

        // Assert
        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task CreateFeedback_InvalidRating_ReturnsBadRequest()
    {
        // Arrange
        var dto = new CreateFeedbackDto
        {
            OrderId = 100,
            Rating = 6 // Invalid: should be 1-5
        };

        var order = new CompletedOrderDto
        {
            Id = 100,
            Description = "Test Order",
            Workers = new List<WorkerInfoDto>()
        };

        _orderServiceHttpClientMock
            .Setup(x => x.GetOrderWithWorkersAsync(100, It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(order);

        // Act
        var result = await _controller.CreateFeedback(dto, null, CancellationToken.None);

        // Assert
        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task CreateFeedback_DuplicateFeedback_ReturnsConflict()
    {
        // Arrange
        var dto = new CreateFeedbackDto
        {
            OrderId = 100,
            Rating = 5
        };

        var order = new CompletedOrderDto
        {
            Id = 100,
            Description = "Test Order",
            Workers = new List<WorkerInfoDto>()
        };

        _orderServiceHttpClientMock
            .Setup(x => x.GetOrderWithWorkersAsync(100, It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(order);
        
        _feedbackServiceMock
            .Setup(x => x.CreateFeedbackAsync(1, dto, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Feedback already exists for this order"));

        // Act
        var result = await _controller.CreateFeedback(dto, null, CancellationToken.None);

        // Assert
        Assert.IsType<ConflictObjectResult>(result);
    }

    [Fact]
    public async Task GetFeedbackForOrder_ExistingFeedback_ReturnsOkResult()
    {
        // Arrange
        var orderId = 100;
        var feedbackDto = new FeedbackDto
        {
            Id = 1,
            OrderId = orderId,
            CustomerId = 1,
            Rating = 5,
            Comment = "Great!",
            CreatedAtUtc = DateTime.UtcNow
        };

        _feedbackServiceMock
            .Setup(x => x.GetFeedbackByOrderIdAsync(orderId, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(feedbackDto);

        // Act
        var result = await _controller.GetFeedbackForOrder(orderId, CancellationToken.None);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result);
        var returnedFeedback = Assert.IsType<FeedbackDto>(okResult.Value);
        Assert.Equal(orderId, returnedFeedback.OrderId);
    }

    [Fact]
    public async Task GetFeedbackForOrder_NonExistentFeedback_ReturnsNotFound()
    {
        // Arrange
        var orderId = 999;

        _feedbackServiceMock
            .Setup(x => x.GetFeedbackByOrderIdAsync(orderId, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync((FeedbackDto?)null);

        // Act
        var result = await _controller.GetFeedbackForOrder(orderId, CancellationToken.None);

        // Assert
        Assert.IsType<NotFoundObjectResult>(result);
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

