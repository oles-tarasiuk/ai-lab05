using OrderService.DTOs;
using OrderService.Entities;

namespace OrderService.Mappers;

public static class OrderMapper
{
    public static OrderDto ToDto(this Order order) =>
        new OrderDto
        {
            Id = order.Id,
            Description = order.Description,
            StartDateUtc = order.StartDateUtc,
            EndDateUtc = order.EndDateUtc,
            Status = order.Status,
            Customer = order.Customer.ToDto(),
        };

    public static Order ToEntity(this CreateOrderDto order, int userId) =>
        new Order
        {
            Description = order.Description,
            StartDateUtc = order.StartDateUtc,
            EndDateUtc = order.EndDateUtc,
            Status = OrderStatus.Created,
            CustomerId = userId,
        };
}