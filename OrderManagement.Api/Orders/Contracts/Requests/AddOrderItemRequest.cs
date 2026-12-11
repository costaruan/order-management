using OrderManagement.Api.Common.Serialization;
using System.Text.Json.Serialization;

namespace OrderManagement.Api.Orders.Contracts.Requests;

public sealed record AddOrderItemRequest(
    [property: JsonRequired]
    Guid ProductId,
    [property: JsonRequired]
    int Quantity,
    [property: JsonRequired]
    [property: JsonConverter(typeof(MonetaryAmountJsonConverter))]
    decimal UnitPrice,
    [property: JsonRequired]
    string Currency);
