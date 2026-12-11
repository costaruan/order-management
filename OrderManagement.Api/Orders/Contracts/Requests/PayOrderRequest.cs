using OrderManagement.Api.Common.Serialization;
using System.Text.Json.Serialization;

namespace OrderManagement.Api.Orders.Contracts.Requests;

public sealed record PayOrderRequest(
    [property: JsonRequired]
    [property: JsonConverter(typeof(MonetaryAmountJsonConverter))]
    decimal PaidAmount,
    [property: JsonRequired]
    string Currency);
