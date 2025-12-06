using Microsoft.EntityFrameworkCore;
using FeedbackService.Database;
using FeedbackService.DTOs;
using FeedbackService.Entities;

namespace FeedbackService.Services;

public interface IFeedbackService
{
    Task<FeedbackDto> CreateFeedbackAsync(int customerId, CreateFeedbackDto dto, CancellationToken cancellationToken = default);
    Task<FeedbackDto?> GetFeedbackByOrderIdAsync(int orderId, int customerId, CancellationToken cancellationToken = default);
    Task<List<FeedbackDto>> GetAllFeedbacksAsync(CancellationToken cancellationToken = default);
    Task<List<WorkerAverageRatingDto>> GetWorkerAverageRatingsAsync(CancellationToken cancellationToken = default);
    Task<bool> OrderHasFeedbackAsync(int orderId, int customerId, CancellationToken cancellationToken = default);
}

public class FeedbackService : IFeedbackService
{
    private readonly FeedbackDbContext _context;
    private readonly ILogger<FeedbackService> _logger;

    public FeedbackService(FeedbackDbContext context, ILogger<FeedbackService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<FeedbackDto> CreateFeedbackAsync(int customerId, CreateFeedbackDto dto, CancellationToken cancellationToken = default)
    {
        // Validate rating
        if (dto.Rating < 1 || dto.Rating > 5)
        {
            throw new ArgumentException("Rating must be between 1 and 5");
        }

        // Check if feedback already exists for this order and customer
        var existingFeedback = await _context.Feedbacks
            .FirstOrDefaultAsync(f => f.OrderId == dto.OrderId && f.CustomerId == customerId, cancellationToken);

        if (existingFeedback != null)
        {
            throw new InvalidOperationException("Feedback already exists for this order");
        }

        var feedback = new Feedback
        {
            OrderId = dto.OrderId,
            CustomerId = customerId,
            Rating = dto.Rating,
            Comment = dto.Comment,
            CreatedAtUtc = DateTime.UtcNow
        };

        // Validate and add worker ratings
        foreach (var workerRatingDto in dto.WorkerRatings)
        {
            if (workerRatingDto.Rating < 1 || workerRatingDto.Rating > 5)
            {
                throw new ArgumentException($"Worker rating for worker {workerRatingDto.WorkerId} must be between 1 and 5");
            }

            feedback.WorkerRatings.Add(new WorkerRating
            {
                WorkerId = workerRatingDto.WorkerId,
                Rating = workerRatingDto.Rating
            });
        }

        _context.Feedbacks.Add(feedback);
        await _context.SaveChangesAsync(cancellationToken);

        return await GetFeedbackDtoAsync(feedback.Id, cancellationToken);
    }

    public async Task<FeedbackDto?> GetFeedbackByOrderIdAsync(int orderId, int customerId, CancellationToken cancellationToken = default)
    {
        var feedback = await _context.Feedbacks
            .Include(f => f.WorkerRatings)
            .FirstOrDefaultAsync(f => f.OrderId == orderId && f.CustomerId == customerId, cancellationToken);

        return feedback == null ? null : ToDto(feedback);
    }

    public async Task<List<FeedbackDto>> GetAllFeedbacksAsync(CancellationToken cancellationToken = default)
    {
        var feedbacks = await _context.Feedbacks
            .Include(f => f.WorkerRatings)
            .OrderByDescending(f => f.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        return feedbacks.Select(ToDto).ToList();
    }

    public async Task<List<WorkerAverageRatingDto>> GetWorkerAverageRatingsAsync(CancellationToken cancellationToken = default)
    {
        var workerRatings = await _context.WorkerRatings
            .GroupBy(wr => wr.WorkerId)
            .Select(g => new WorkerAverageRatingDto
            {
                WorkerId = g.Key,
                WorkerUsername = $"Worker {g.Key}", // In real scenario, would fetch from IdentityService
                AverageRating = g.Average(wr => (double)wr.Rating),
                TotalRatings = g.Count()
            })
            .OrderByDescending(w => w.AverageRating)
            .ToListAsync(cancellationToken);

        return workerRatings;
    }

    public async Task<bool> OrderHasFeedbackAsync(int orderId, int customerId, CancellationToken cancellationToken = default)
    {
        return await _context.Feedbacks
            .AnyAsync(f => f.OrderId == orderId && f.CustomerId == customerId, cancellationToken);
    }

    private async Task<FeedbackDto> GetFeedbackDtoAsync(int feedbackId, CancellationToken cancellationToken)
    {
        var feedback = await _context.Feedbacks
            .Include(f => f.WorkerRatings)
            .FirstOrDefaultAsync(f => f.Id == feedbackId, cancellationToken);

        if (feedback == null)
        {
            throw new InvalidOperationException($"Feedback with id {feedbackId} not found");
        }

        return ToDto(feedback);
    }

    private static FeedbackDto ToDto(Feedback feedback)
    {
        return new FeedbackDto
        {
            Id = feedback.Id,
            OrderId = feedback.OrderId,
            CustomerId = feedback.CustomerId,
            Rating = feedback.Rating,
            Comment = feedback.Comment,
            CreatedAtUtc = feedback.CreatedAtUtc,
            WorkerRatings = feedback.WorkerRatings.Select(wr => new WorkerRatingDto
            {
                WorkerId = wr.WorkerId,
                Rating = wr.Rating
            }).ToList()
        };
    }
}

