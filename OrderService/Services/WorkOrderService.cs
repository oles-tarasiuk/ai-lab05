using OrderService.DTOs;
using OrderService.Entities;
using Microsoft.EntityFrameworkCore;
using OrderService.Database;
using OrderService.Mappers;

namespace OrderService.Services;

public class WorkOrderService(OrderDbContext context, IRabbitMqProducer producer, ILogger<WorkOrderService> logger)
{
    public async Task<OrderDto> CreateOrderAsync(CreateOrderDto dto, string username, string email, CancellationToken cancellationToken = default)
    {
        // Ensure the customer user exists in OrderService's Users table
        var customer = await context.Users.FindAsync(dto.CustomerId);
        if (customer == null)
        {
            // User doesn't exist, create it with information from JWT claims
            customer = new User
            {
                Id = dto.CustomerId,
                Username = username,
                Email = email,
                Telephone = ""
            };
            context.Users.Add(customer);
            await context.SaveChangesAsync(cancellationToken);
        }

        var order = dto.ToEntity(dto.CustomerId);

        context.Orders.Add(order);
        await context.SaveChangesAsync(cancellationToken);
        
        order = context.Orders
            .Include(o => o.Customer)
            .Single(x => x.Id == order.Id);

        producer.Publish("notification.email.order.created", order.ToDto());

        return order.ToDto();
    }

    public async Task<OrderDto> UpdateOrderStatusAsync(
        int orderId,
        OrderStatus orderStatus,
        CancellationToken cancellationToken = default)
    {
        var order = await context.Orders
            .Include(o => o.Customer)
            .Include(o => o.Operations)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);

        if (order is null) throw new Exception("Order not found");

        order.Status = orderStatus;
        await context.SaveChangesAsync(cancellationToken);

        producer.Publish("notification.email.order.updated", order.ToDto());

        return order.ToDto();
    }

    public async Task<List<OrderDto>> GetOrdersAsync(CancellationToken cancellationToken = default)
    {
        var orders = await context.Orders.Include(o => o.Customer).ToListAsync(cancellationToken);
        return orders.Select(o => o.ToDto()).ToList();
    }

    public async Task<List<OrderDto>> GetOrdersByCustomerIdAsync(int customerId, CancellationToken cancellationToken = default)
    {
        var orders = await context.Orders
            .Where(o => o.CustomerId == customerId)
            .Include(o => o.Customer)
            .ToListAsync(cancellationToken);
        return orders.Select(o => o.ToDto()).ToList();
    }

    public async Task<List<OrderDto>> GetOrdersByWorkerIdAsync(int workerId, CancellationToken cancellationToken = default)
    {
        var orders = await context.Orders
            .Where(o => o.Operations.Any(op => op.EmployeeId == workerId))
            .Include(o => o.Customer)
            .ToListAsync(cancellationToken);
        return orders.Select(o => o.ToDto()).ToList();
    }
}