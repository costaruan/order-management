using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using OrderManagement.Domain.Orders.ValueObjects;

namespace OrderManagement.Infrastructure.Persistence.Converters;

public sealed class OrderItemIdConverter()
    : ValueConverter<OrderItemId, Guid>(
        id => id.Value,
        value => new OrderItemId(value))
{
}
