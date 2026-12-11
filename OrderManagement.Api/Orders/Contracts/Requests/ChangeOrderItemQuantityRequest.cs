using System.Text.Json.Serialization;

namespace OrderManagement.Api.Orders.Contracts.Requests;

public sealed record ChangeOrderItemQuantityRequest(
    [property: JsonRequired]
    int Quantity);
