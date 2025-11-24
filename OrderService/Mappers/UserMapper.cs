using BusinessLogic.DTOs;
using OrderService.Entities;

namespace OrderService.Mappers;

public static class UserMapper
{
    public static UserDto ToDto(this User user) =>
        new UserDto
        {
            Id = user.Id,
            Email = user.Email,
            Telephone = user.Telephone,
            Username = user.Username,
        };
}