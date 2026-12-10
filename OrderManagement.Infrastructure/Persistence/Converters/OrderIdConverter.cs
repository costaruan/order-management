using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using OrderManagement.Domain.Orders.ValueObjects;

namespace OrderManagement.Infrastructure.Persistence.Converters;

public sealed class OrderIdConverter()
    : ValueConverter<OrderId, Guid>(
        id => id.Value,
        value => new OrderId(value))
{
}
