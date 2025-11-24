using OrderService.DTOs;
using OrderService.Entities;
using Microsoft.EntityFrameworkCore;
using OrderService.Database;
using OrderService.Mappers;

namespace OrderService.Services;

public class WorkOrderService(OrderDbContext context, IRabbitMqProducer producer)
{
    public async Task<OrderDto> CreateOrderAsync(CreateOrderDto dto, CancellationToken cancellationToken = default)
    {
        var order = dto.ToEntity(dto.CustomerId);

        context.Orders.Add(order);
        await context.SaveChangesAsync(cancellationToken);

        producer.Publish("notification.email.order.created", order.ToDto());

        return order.ToDto();
    }

    public async Task<OrderDto> UpdateOrderStatusAsync(
        int orderId,
        OrderStatus orderStatus,
        CancellationToken cancellationToken = default)
    {
        var order = await context.Orders
            .Include(o => o.Operations)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);

        if (order is null) throw new Exception("Order not found");

        order.Status = orderStatus;
        await context.SaveChangesAsync(cancellationToken);

        if (orderStatus == OrderStatus.Completed)
        {
            var usedParts = order.Operations.Select(op => op.DetailId).ToList();

            var completedEvent = new
            {
                OrderId = order.Id,
                Status = "Completed",
                UsedParts = usedParts
            };

            producer.Publish("order.completed", completedEvent);
        }
        else
        {
            producer.Publish("notification.email.order.updated", order.ToDto());
        }

        return order.ToDto();
    }

    public async Task<List<OrderDto>> GetOrdersAsync(CancellationToken cancellationToken = default)
    {
        var orders = await context.Orders.ToListAsync(cancellationToken);
        return orders.Select(o => o.ToDto()).ToList();
    }
}