using System.Text.Json.Serialization;

namespace OrderManagement.Api.Orders.Contracts.Requests;

public sealed record CreateOrderRequest(
    [property: JsonRequired]
    Guid CustomerId,
    [property: JsonRequired]
    string Currency);
