using Microsoft.EntityFrameworkCore;
using OrderService.Database;
using OrderService.DTOs;
using OrderService.Mappers;

namespace OrderService.Services;

public class OperationsService
{
    private readonly OrderDbContext _context;
    private readonly HttpClient _warehouseClient;
    private readonly IRabbitMqProducer _producer;

    public OperationsService(OrderDbContext context, IRabbitMqProducer producer, IHttpClientFactory httpClientFactory, IConfiguration config)
    {
        _context = context;
        _warehouseClient = httpClientFactory.CreateClient();
        var warehouseUrl = config["WarehouseUrl"] ?? "http://warehouse-service:8080";
        _warehouseClient.BaseAddress = new Uri(warehouseUrl);
        _producer = producer;
    }

    public async Task<OperationDto> AddOperationAsync(CreateOperationDto dto, string username, string email, CancellationToken cancellationToken)
    {
        // Use internal endpoint for service-to-service calls (no auth required)
        var response = await _warehouseClient.GetAsync($"/api/details/internal/{dto.DetailId}", cancellationToken);
        
        if (!response.IsSuccessStatusCode)
        {
            throw new Exception($"Detail (DetailId: {dto.DetailId}) is not found in warehouse or service is unavailable.");
        }

        var order = await _context.Orders.FindAsync(new object[] { dto.OrderId }, cancellationToken);
        if (order == null) throw new Exception("Order not found");

        // Ensure the employee user exists in OrderService's Users table
        var employee = await _context.Users.FindAsync(new object[] { dto.EmployeeId }, cancellationToken);
        if (employee == null)
        {
            // User doesn't exist, create it with information from JWT claims
            employee = new OrderService.Entities.User
            {
                Id = dto.EmployeeId,
                Username = username,
                Email = email,
                Telephone = ""
            };
            _context.Users.Add(employee);
            await _context.SaveChangesAsync(cancellationToken);
        }

        var operation = dto.ToEntity(dto.EmployeeId, order.Id);

        _context.Operations.Add(operation);
        await _context.SaveChangesAsync(cancellationToken);
        
        operation = await _context.Operations
            .Include(o => o.Employee)
            .Include(o => o.Order)
            .ThenInclude(o => o.Customer)
            .SingleAsync(o => o.Id == operation.Id, cancellationToken);
        
        _producer.Publish("notification.email.operation.created", operation.ToDto());

        return operation.ToDto();
    }
}