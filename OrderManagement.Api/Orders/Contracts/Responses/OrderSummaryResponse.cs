using OrderManagement.Api.Common.Serialization;
using System.Text.Json.Serialization;

namespace OrderManagement.Api.Orders.Contracts.Responses;

public sealed record OrderSummaryResponse(
    Guid Id,
    Guid CustomerId,
    string Status,
    string Currency,
    [property: JsonConverter(typeof(MonetaryAmountJsonConverter))]
    decimal TotalAmount,
    int ItemCount,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);
