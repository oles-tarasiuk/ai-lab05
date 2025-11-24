using OrderService.Database;
using OrderService.DTOs;
using OrderService.Entities;
using OrderService.Mappers;

namespace OrderService.Services;

public class OperationsService
{
    private readonly OrderDbContext _context;
    private readonly HttpClient _warehouseClient;

    public OperationsService(OrderDbContext context, IHttpClientFactory httpClientFactory, IConfiguration config)
    {
        _context = context;
        _warehouseClient = httpClientFactory.CreateClient();
        var warehouseUrl = config["WarehouseUrl"] ?? "http://warehouse-service:8080";
        _warehouseClient.BaseAddress = new Uri(warehouseUrl);
    }

    public async Task<OperationDto> AddOperationAsync(CreateOperationDto dto, CancellationToken cancellationToken)
    {
        var response = await _warehouseClient.GetAsync($"/api/details/{dto.Detailid}", cancellationToken);
        
        if (!response.IsSuccessStatusCode)
        {
            throw new Exception($"Detail (DetailId: {dto.Detailid}) is not found in warehouse or service is unavailable.");
        }

        var order = await _context.Orders.FindAsync(new object[] { dto.OrderId }, cancellationToken);
        if (order == null) throw new Exception("Order not found");

        var operation = new Operation
        {
            Description = dto.Description,
            OrderId = dto.OrderId,
            EmployeeId = dto.EmployeeId,
            DetailId = dto.Detailid,
            TimeSpent = dto.TimeSpent,
            StartDateUtc = DateTime.UtcNow
        };

        _context.Operations.Add(operation);
        await _context.SaveChangesAsync(cancellationToken);

        return operation.ToDto();
    }
}