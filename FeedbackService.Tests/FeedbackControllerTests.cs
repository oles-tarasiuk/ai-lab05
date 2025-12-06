using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using FeedbackService.Clients;
using FeedbackService.Controllers;
using FeedbackService.Database;
using FeedbackService.DTOs;
using FeedbackService.Entities;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace FeedbackService.Tests;

public class FeedbackControllerTests
{
    private static FeedbackDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<FeedbackDbContext>()
            .UseInMemoryDatabase($"feedback_db_{Guid.NewGuid()}")
            .Options;
        return new FeedbackDbContext(options);
    }

    private static FeedbackController CreateController(
        FeedbackDbContext db,
        IOrderClient orderClient,
        int userId,
        string role = "Customer",
        string bearer = "token")
    {
        var logger = Mock.Of<ILogger<FeedbackController>>();
        var controller = new FeedbackController(db, orderClient, logger);

        var user = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Role, role),
            new Claim(ClaimTypes.Name, "testuser"),
            new Claim(ClaimTypes.Email, "test@example.com")
        }, "mock"));

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = user
            }
        };

        controller.HttpContext.Request.Headers.Authorization = $"Bearer {bearer}";
        return controller;
    }

    [Fact]
    public async Task GetCompletedOrders_returns_only_completed()
    {
        using var db = CreateDbContext();
        var orderClient = new Mock<IOrderClient>();
        orderClient.Setup(c => c.GetOrdersAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<OrderSummary>
            {
                new() { Id = 1, Status = OrderStatus.Completed },
                new() { Id = 2, Status = OrderStatus.InProgress }
            });

        var controller = CreateController(db, orderClient.Object, userId: 123, role: "Customer");

        var result = await controller.GetCompletedOrders(CancellationToken.None);

        result.Should().BeOfType<OkObjectResult>();
        var ok = (OkObjectResult)result;
        var list = ok.Value as List<OrderSummary>;
        list.Should().NotBeNull();
        list!.Should().HaveCount(1);
        list[0].Id.Should().Be(1);
    }

    [Fact]
    public async Task Submit_returns_BadRequest_for_invalid_rating()
    {
        using var db = CreateDbContext();
        var orderClient = new Mock<IOrderClient>(MockBehavior.Strict); // should not be called
        var controller = CreateController(db, orderClient.Object, 1);

        var result = await controller.Submit(new SubmitFeedbackRequest { OrderId = 1, Rating = 0, Comment = "x" }, CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>();
        orderClient.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Submit_returns_NotFound_when_order_not_accessible()
    {
        using var db = CreateDbContext();
        var orderClient = new Mock<IOrderClient>();
        orderClient.Setup(c => c.GetOrdersAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<OrderSummary>());

        var controller = CreateController(db, orderClient.Object, 1);
        var result = await controller.Submit(new SubmitFeedbackRequest { OrderId = 42, Rating = 5, Comment = "ok" }, CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>();
    }

    [Fact]
    public async Task Submit_returns_BadRequest_when_order_not_completed()
    {
        using var db = CreateDbContext();
        var orderClient = new Mock<IOrderClient>();
        orderClient.Setup(c => c.GetOrdersAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<OrderSummary> { new() { Id = 5, Status = OrderStatus.InProgress } });

        var controller = CreateController(db, orderClient.Object, 1);
        var result = await controller.Submit(new SubmitFeedbackRequest { OrderId = 5, Rating = 4, Comment = "ok" }, CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task Submit_creates_feedback_and_worker_ratings_and_returns_Created()
    {
        using var db = CreateDbContext();
        var orderClient = new Mock<IOrderClient>();
        orderClient.Setup(c => c.GetOrdersAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<OrderSummary> { new() { Id = 10, Status = OrderStatus.Completed } });
        orderClient.Setup(c => c.GetOrderOperationsAsync(10, It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new OrderOperations
            {
                Order = new OrderSummary { Id = 10, Status = OrderStatus.Completed },
                Operations = new List<OperationDto>
                {
                    new() { Id = 1, Employee = new UserDto { Id = 7, Username = "w1" }, Order = new OrderSummary{ Id=10 } },
                    new() { Id = 2, Employee = new UserDto { Id = 8, Username = "w2" }, Order = new OrderSummary{ Id=10 } },
                    new() { Id = 3, Employee = new UserDto { Id = 7, Username = "w1" }, Order = new OrderSummary{ Id=10 } }
                }
            });

        var controller = CreateController(db, orderClient.Object, 100, role: "Customer");
        var req = new SubmitFeedbackRequest { OrderId = 10, Rating = 5, Comment = "great" };

        var result = await controller.Submit(req, CancellationToken.None);

        result.Should().BeOfType<CreatedAtActionResult>();

        db.Feedbacks.Count().Should().Be(1);
        var fb = db.Feedbacks.Single();
        fb.OrderId.Should().Be(10);
        fb.CustomerId.Should().Be(100);
        fb.Rating.Should().Be(5);
        db.WorkerRatings.Count().Should().Be(2); // distinct workers 7 and 8
        db.WorkerRatings.All(w => w.Rating == 5).Should().BeTrue();
    }

    [Fact]
    public async Task Submit_returns_Conflict_on_duplicate_feedback()
    {
        using var db = CreateDbContext();
        db.Feedbacks.Add(new Feedback { OrderId = 55, CustomerId = 2, Rating = 4 });
        await db.SaveChangesAsync();

        var orderClient = new Mock<IOrderClient>();
        orderClient.Setup(c => c.GetOrdersAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<OrderSummary> { new() { Id = 55, Status = OrderStatus.Completed } });

        var controller = CreateController(db, orderClient.Object, userId: 2);
        var result = await controller.Submit(new SubmitFeedbackRequest { OrderId = 55, Rating = 5 }, CancellationToken.None);

        result.Should().BeOfType<ConflictObjectResult>();
    }

    [Fact]
    public async Task GetByOrder_NotFound_when_absent_and_Ok_when_exists()
    {
        using var db = CreateDbContext();
        var controller = CreateController(db, Mock.Of<IOrderClient>(), userId: 1, role: "Admin");

        var notFound = await controller.GetByOrder(777, CancellationToken.None);
        notFound.Should().BeOfType<NotFoundResult>();

        db.Feedbacks.Add(new Feedback { OrderId = 777, CustomerId = 1, Rating = 3 });
        await db.SaveChangesAsync();

        var ok = await controller.GetByOrder(777, CancellationToken.None);
        ok.Should().BeOfType<OkObjectResult>();
        var payload = ((OkObjectResult)ok).Value as Feedback;
        payload.Should().NotBeNull();
        payload!.OrderId.Should().Be(777);
    }

    [Fact]
    public async Task GetWorkerAverage_returns_zero_when_no_ratings_and_correct_average_when_present()
    {
        using var db = CreateDbContext();
        var controller = CreateController(db, Mock.Of<IOrderClient>(), 1, role: "Admin");

        var zero = await controller.GetWorkerAverage(10, CancellationToken.None);
        zero.Should().BeOfType<OkObjectResult>();
        var zeroObj = (OkObjectResult)zero;
        var zProps = zeroObj.Value!.GetType().GetProperties().ToDictionary(p => p.Name, p => p.GetValue(zeroObj.Value));
        zProps["count"].Should().Be(0);
        zProps["average"].Should().Be(0.0);

        db.WorkerRatings.AddRange(
            new WorkerRating { WorkerId = 10, Rating = 5 },
            new WorkerRating { WorkerId = 10, Rating = 3 },
            new WorkerRating { WorkerId = 10, Rating = 4 });
        await db.SaveChangesAsync();

        var avgRes = await controller.GetWorkerAverage(10, CancellationToken.None);
        avgRes.Should().BeOfType<OkObjectResult>();
        var avgObj = (OkObjectResult)avgRes;
        var aProps = avgObj.Value!.GetType().GetProperties().ToDictionary(p => p.Name, p => p.GetValue(avgObj.Value));
        aProps["count"].Should().Be(3);
        aProps["average"].Should().Be(4.0);
    }

    [Fact]
    public async Task GetWorkerFeedbacks_returns_joined_results()
    {
        using var db = CreateDbContext();
        var controller = CreateController(db, Mock.Of<IOrderClient>(), 1, role: "Admin");

        var fb = new Feedback { OrderId = 1, CustomerId = 2, Rating = 5, Comment = "nice" };
        db.Feedbacks.Add(fb);
        await db.SaveChangesAsync();
        db.WorkerRatings.Add(new WorkerRating { FeedbackId = fb.Id, WorkerId = 9, Rating = 5 });
        await db.SaveChangesAsync();

        var res = await controller.GetWorkerFeedbacks(9, CancellationToken.None);
        res.Should().BeOfType<OkObjectResult>();
        var ok = (OkObjectResult)res;
        var list = ok.Value as IEnumerable<object>;
        list.Should().NotBeNull();
        list!.Count().Should().Be(1);
    }
}
