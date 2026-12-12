using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using OrderManagement.Api.Common.Serialization;
using OrderManagement.Api.Orders.Contracts.Requests;
using OrderManagement.Api.Orders.Contracts.Responses;
using OrderManagement.Api.Orders.Mappings;
using OrderManagement.ApiContractValidation;
using OrderManagement.Application.Orders.Commands.AddOrderItem;
using OrderManagement.Application.Orders.Commands.ChangeOrderItemQuantity;
using OrderManagement.Application.Orders.Commands.CreateOrder;
using OrderManagement.Application.Orders.Commands.PayOrder;
using OrderManagement.Application.Orders.DTOs;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
{
    RespectNullableAnnotations = true,
    NumberHandling = JsonNumberHandling.Strict
};

var orderId = Guid.Parse("10000000-0000-4000-8000-000000000001");
var customerId = Guid.Parse("10000000-0000-4000-8000-000000000002");
var itemId = Guid.Parse("10000000-0000-4000-8000-000000000003");
var productId = Guid.Parse("10000000-0000-4000-8000-000000000004");
const decimal maximum = 999_999_999_999_999.9999m;

var originalCulture = CultureInfo.CurrentCulture;
var originalUiCulture = CultureInfo.CurrentUICulture;

try
{
    CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pt-BR");
    CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("pt-BR");

    var create = new CreateOrderRequest(customerId, " brl ");
    var add = new AddOrderItemRequest(productId, 2, 12.3456m, " brl ");
    var change = new ChangeOrderItemQuantityRequest(3);
    var pay = new PayOrderRequest(24.6912m, "BRL");

    Require(RoundTrip(create) == create, "Create request round trip.");
    Require(RoundTrip(add) == add, "Add-item request round trip.");
    Require(RoundTrip(change) == change, "Quantity request round trip.");
    Require(RoundTrip(pay) == pay, "Payment request round trip.");

    Require(create.ToCommand() == new CreateOrderCommand(customerId, " brl "),
        "Create mapping preserves input currency.");
    Require(add.ToCommand(orderId) == new AddOrderItemCommand(orderId, productId, 2, 12.3456m, " brl "),
        "Item mapping includes route order identifier.");
    Require(change.ToCommand(orderId, itemId) == new ChangeOrderItemQuantityCommand(orderId, itemId, 3),
        "Quantity mapping includes both route identifiers.");
    Require(pay.ToCommand(orderId) == new PayOrderCommand(orderId, 24.6912m, "BRL"),
        "Payment mapping preserves exact amount.");

    VerifyMissingProperties(create);
    VerifyMissingProperties(add);
    VerifyMissingProperties(change);
    VerifyMissingProperties(pay);

    Reject<CreateOrderRequest>($$"""{"customerId":"{{customerId}}","currency":null}""", "Explicit null currency.");
    Reject<CreateOrderRequest>("""{"customerId":"not-a-guid","currency":"BRL"}""", "Malformed identifier.");
    Reject<ChangeOrderItemQuantityRequest>("""{"quantity":"2"}""", "Quoted quantity.");
    Reject<ChangeOrderItemQuantityRequest>("""{"quantity":1.5}""", "Fractional quantity.");

    foreach (var (wire, expected) in new (string, decimal)[]
    {
        ("0", 0m), ("0.0001", 0.0001m), ("12.3456", 12.3456m),
        ("12.3456000000000000000000000000000000", 12.3456m),
        ("999999999999999.9999", maximum), ("-1.2500", -1.25m)
    })
    {
        var input = JsonSerializer.Deserialize<PayOrderRequest>(
            $$"""{"paidAmount":"{{wire}}","currency":"BRL"}""", options)!;
        Require(input.PaidAmount == expected, $"Exact parse: {wire}.");
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(input, options));
        Require(document.RootElement.GetProperty("paidAmount").GetString() ==
            expected.ToString("F4", CultureInfo.InvariantCulture),
            $"Invariant fixed-scale output: {wire}.");
    }

    foreach (var invalid in new[]
    {
        "null", "12.3456", "\"1.00001\"", "\"0.000000000000000000000000000001\"",
        "\"999999999999999.99991\"", "\"1000000000000000\"", "\"1e2\"",
        "\"1,25\"", "\" 1.25\"", "\"+1.25\"", "\"01\"", "\"\""
    })
    {
        Reject<PayOrderRequest>(
            $$"""{"paidAmount":{{invalid}},"currency":"BRL"}""",
            $"Invalid monetary token: {invalid}.");
    }

    ThrowsJson(() => JsonSerializer.Serialize(new PayOrderRequest(1.00001m, "BRL"), options),
        "Serialization rejects precision loss.");
    ThrowsJson(() => JsonSerializer.Serialize(new PayOrderRequest(maximum + 0.0001m, "BRL"), options),
        "Serialization rejects unsupported magnitude.");

    // Business-invalid, representable values deliberately reach Application.
    Require(RoundTrip(new ChangeOrderItemQuantityRequest(0)).Quantity == 0,
        "Business quantity validation remains outside JSON parsing.");
    Require(RoundTrip(new CreateOrderRequest(Guid.Empty, "INVALID")).CustomerId == Guid.Empty,
        "Business identifier and currency validation remains in Application.");

    var date = new DateTimeOffset(2026, 1, 1, 9, 0, 0, TimeSpan.FromHours(-3));
    var item = new OrderItemDto(itemId, productId, 2, 12.3456m, 24.6912m, "BRL");
    var dto = new OrderDto(orderId, customerId, "Pending", "BRL", 24.6912m, 1, date, date, [item]);
    var summary = new OrderSummaryDto(orderId, customerId, "Pending", "BRL", 24.6912m, 1, date, date);
    var response = dto.ToResponse();

    Require(response.Id == orderId && response.CustomerId == customerId &&
        response.Status == dto.Status && response.Currency == dto.Currency &&
        response.TotalAmount == dto.TotalAmount && response.ItemCount == 1 &&
        response.Items.Single() == item.ToResponse(), "Complete order response mapping.");
    Require(response.CreatedAtUtc.EqualsExact(date.ToUniversalTime()) &&
        response.UpdatedAtUtc.EqualsExact(date.ToUniversalTime()), "UTC response timestamps.");
    Require(summary.ToResponse() == new OrderSummaryResponse(orderId, customerId, "Pending", "BRL",
        24.6912m, 1, date.ToUniversalTime(), date.ToUniversalTime()), "Summary mapping.");
    Require(RoundTrip(new OrderCreatedResponse(orderId)).Id == orderId, "Created order identifier.");
    Require(RoundTrip(new OrderItemCreatedResponse(itemId)).Id == itemId, "Created item identifier.");
    Require((dto with { Items = [], ItemCount = 0, TotalAmount = 0m }).ToResponse().Items.IsEmpty,
        "Empty immutable item collection.");

    using (var document = JsonDocument.Parse(JsonSerializer.Serialize(response, options)))
    {
        var json = document.RootElement;
        Require(json.GetProperty("totalAmount").GetString() == "24.6912", "Total is a JSON string.");
        Require(json.GetProperty("items")[0].GetProperty("unitPrice").GetString() == "12.3456", "Unit price is a JSON string.");
        Require(json.GetProperty("items")[0].GetProperty("subtotal").GetString() == "24.6912", "Subtotal is a JSON string.");
        Require(json.GetProperty("items")[0].GetProperty("quantity").ValueKind == JsonValueKind.Number, "Quantity remains numeric.");
        Require(json.GetProperty("createdAtUtc").GetDateTimeOffset().EqualsExact(date.ToUniversalTime()), "Serialized UTC offset preserved.");
    }

    await VerifyOpenApiAsync(response, summary.ToResponse());

    await ResultMappingValidation.RunAsync();

    Console.WriteLine("API contract validation completed.");
    return 0;
}
catch (Exception exception)
{
    Console.Error.WriteLine(exception);
    return 1;
}
finally
{
    CultureInfo.CurrentCulture = originalCulture;
    CultureInfo.CurrentUICulture = originalUiCulture;
}

T RoundTrip<T>(T value) where T : notnull
    => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, options), options)!;

void VerifyMissingProperties<T>(T value) where T : notnull
{
    var json = JsonSerializer.SerializeToNode(value, options)!.AsObject();
    foreach (var property in json.Select(entry => entry.Key).ToArray())
    {
        var omitted = json.DeepClone().AsObject();
        omitted.Remove(property);
        Reject<T>(omitted.ToJsonString(), $"Missing {typeof(T).Name}.{property}.");
    }
}

void Reject<T>(string json, string description)
    => ThrowsJson(() => JsonSerializer.Deserialize<T>(json, options), description);

static void ThrowsJson(Action action, string description)
{
    try
    {
        action();
    }
    catch (JsonException)
    {
        Console.WriteLine($"[PASS] {description}");
        return;
    }

    throw new InvalidOperationException($"Validation failed: {description}");
}

static void Require(bool condition, string description)
{
    if (!condition)
    {
        throw new InvalidOperationException($"Validation failed: {description}");
    }

    Console.WriteLine($"[PASS] {description}");
}

static async Task VerifyOpenApiAsync(OrderResponse order, OrderSummaryResponse summary)
{
    // Diagnostic-only host. Does not start the production API or register
    // Application/Infrastructure services. No database connection is needed.
    var builder = WebApplication.CreateBuilder();
    builder.WebHost.UseUrls("http://127.0.0.1:0");
    builder.Services.ConfigureHttpJsonOptions(options =>
    {
        options.SerializerOptions.RespectNullableAnnotations = true;
        options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
    });
    builder.Services.AddOpenApi(options =>
        options.AddSchemaTransformer<MonetaryAmountSchemaTransformer>());

    await using var app = builder.Build();
    app.MapOpenApi();
    app.MapPost("/diagnostics/create", (CreateOrderRequest request) => TypedResults.Ok(new OrderCreatedResponse(order.Id)));
    app.MapPost("/diagnostics/add", (AddOrderItemRequest request) => TypedResults.Ok(order.Items[0]));
    app.MapPost("/diagnostics/change", (ChangeOrderItemQuantityRequest request) => TypedResults.Ok(order));
    app.MapPost("/diagnostics/pay", (PayOrderRequest request) => TypedResults.Ok(summary));

    await app.StartAsync();
    try
    {
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        using var document = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));
        var root = document.RootElement;
        var monetaryNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "unitPrice", "paidAmount", "subtotal", "totalAmount"
        };
        var seen = new HashSet<string>(StringComparer.Ordinal);
        Walk(root);
        Require(seen.SetEquals(monetaryNames), "All monetary property names appear in OpenAPI.");

        void Walk(JsonElement element)
        {
            if (element.ValueKind == JsonValueKind.Object)
            {
                foreach (var property in element.EnumerateObject())
                {
                    if (property.Name == "properties" && property.Value.ValueKind == JsonValueKind.Object)
                    {
                        foreach (var field in property.Value.EnumerateObject())
                        {
                            if (!monetaryNames.Contains(field.Name)) continue;
                            var schema = Resolve(field.Value);
                            Require(schema.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.String &&
                                type.GetString() == "string" && schema.TryGetProperty("pattern", out _),
                                $"OpenAPI {field.Name} is a patterned string.");
                            seen.Add(field.Name);
                        }
                    }
                    Walk(property.Value);
                }
            }
            else if (element.ValueKind == JsonValueKind.Array)
            {
                foreach (var child in element.EnumerateArray()) Walk(child);
            }
        }

        JsonElement Resolve(JsonElement schema)
        {
            if (!schema.TryGetProperty("$ref", out var reference)) return schema;
            var pointer = reference.GetString()!;
            if (!pointer.StartsWith("#/", StringComparison.Ordinal))
                throw new InvalidOperationException("Unexpected external schema reference.");
            var target = root;
            foreach (var segment in pointer[2..].Split('/'))
                target = target.GetProperty(segment.Replace("~1", "/").Replace("~0", "~"));
            return target;
        }
    }
    finally
    {
        await app.StopAsync();
    }
}
