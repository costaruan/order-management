using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using OrderManagement.Domain.Orders.ValueObjects;

namespace OrderManagement.Infrastructure.Persistence.Converters;

public sealed class ProductIdConverter()
    : ValueConverter<ProductId, Guid>(
        id => id.Value,
        value => new ProductId(value))
{
}
