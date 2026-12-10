using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using OrderManagement.Domain.Orders.ValueObjects;

namespace OrderManagement.Infrastructure.Persistence.Converters;

public sealed class CustomerIdConverter()
    : ValueConverter<CustomerId, Guid>(
        id => id.Value,
        value => new CustomerId(value))
{
}
