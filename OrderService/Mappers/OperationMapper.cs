using OrderService.DTOs;
using OrderService.Entities;

namespace OrderService.Mappers;

public static class OperationMapper
{
    public static OperationDto ToDto(this Operation operation) =>
        new OperationDto
        {
            Id = operation.Id,
            Description = operation.Description,
            StartDateUtc = operation.StartDateUtc,
            TimeSpent = operation.TimeSpent,
            Employee = operation.Employee.ToDto(),
            Order = operation.Order.ToDto()
        };

    public static Operation ToEntity(this CreateOperationDto operation, int userId, int orderId) =>
        new Operation
        {
            Description = operation.Description,
            StartDateUtc = operation.StartDateUtc,
            TimeSpent = operation.TimeSpent,
            EmployeeId = userId,
            OrderId = orderId,
            DetailId = operation.DetailId
        };
}