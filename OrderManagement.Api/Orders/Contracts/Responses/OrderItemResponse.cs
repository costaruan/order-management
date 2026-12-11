using OrderManagement.Api.Common.Serialization;
using System.Text.Json.Serialization;

namespace OrderManagement.Api.Orders.Contracts.Responses;

public sealed record OrderItemResponse(
    Guid Id,
    Guid ProductId,
    int Quantity,
    [property: JsonConverter(typeof(MonetaryAmountJsonConverter))]
    decimal UnitPrice,
    [property: JsonConverter(typeof(MonetaryAmountJsonConverter))]
    decimal Subtotal,
    string Currency);
