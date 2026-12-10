using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderManagement.Application;
using OrderManagement.Application.Common.Abstractions.Messaging;
using OrderManagement.Application.Common.Abstractions.Persistence;
using OrderManagement.Application.Common.Abstractions.Services;
using OrderManagement.Domain.Orders;
using OrderManagement.Domain.Orders.Entities;
using OrderManagement.Domain.Orders.Repositories;
using OrderManagement.Domain.Orders.ValueObjects;
using OrderManagement.Infrastructure;
using OrderManagement.Infrastructure.Persistence;

var configuration = new ConfigurationBuilder()
    .AddInMemoryCollection(
        new Dictionary<string, string?>
        {
            ["ConnectionStrings:OrderManagement"] =
                "Server=localhost;" +
                "Database=OrderManagement;" +
                "Integrated Security=True;"
        })
    .Build();

var services = new ServiceCollection();

services.AddApplication();
services.AddInfrastructure(configuration);

await using var serviceProvider = services.BuildServiceProvider(
    new ServiceProviderOptions
    {
        ValidateScopes = true,
        ValidateOnBuild = true
    });

await using var scope = serviceProvider.CreateAsyncScope();

var provider = scope.ServiceProvider;

var context = provider
    .GetRequiredService<OrderManagementDbContext>();

var unitOfWork = provider
    .GetRequiredService<IUnitOfWork>();

Require(
    ReferenceEquals(context, unitOfWork),
    "DbContext and Unit of Work share the same instance.");

_ = provider.GetRequiredService<IOrderRepository>();
_ = provider.GetRequiredService<IDomainEventDispatcher>();
_ = provider.GetRequiredService<IDateTimeProvider>();
_ = provider.GetRequiredService<IGuidGenerator>();

Require(
    context.Database.IsSqlServer(),
    "SQL Server provider configured.");

Require(
    !context.Database.CreateExecutionStrategy().RetriesOnFailure,
    "Automatic persistence retries disabled.");

// Construct and validate the runtime model.
var model = context.Model;

var order = model.FindEntityType(typeof(Order))
    ?? throw new InvalidOperationException(
        "Order entity mapping was not found.");

var orderItem = model.FindEntityType(typeof(OrderItem))
    ?? throw new InvalidOperationException(
        "OrderItem entity mapping was not found.");

Require(
    model.GetEntityTypes().Count() == 2,
    "Exactly two entity types are mapped.");

Require(
    order.GetTableName() == "Orders" &&
    order.GetSchema() == "dbo",
    "Order table mapping.");

Require(
    orderItem.GetTableName() == "OrderItems" &&
    orderItem.GetSchema() == "dbo",
    "OrderItem table mapping.");

// Strongly typed identifiers.
ValidateIdentifier(
    order,
    nameof(Order.Id),
    typeof(OrderId));

ValidateIdentifier(
    order,
    nameof(Order.CustomerId),
    typeof(CustomerId));

ValidateIdentifier(
    orderItem,
    nameof(OrderItem.Id),
    typeof(OrderItemId));

ValidateIdentifier(
    orderItem,
    nameof(OrderItem.ProductId),
    typeof(ProductId));

ValidateIdentifier(
    orderItem,
    "OrderId",
    typeof(OrderId));

// Application-generated keys.
Require(
    order.FindPrimaryKey()!.Properties.Single().Name ==
        nameof(Order.Id),
    "Order primary key.");

Require(
    orderItem.FindPrimaryKey()!.Properties.Single().Name ==
        nameof(OrderItem.Id),
    "OrderItem primary key.");

Require(
    order.FindProperty(nameof(Order.Id))!.ValueGenerated ==
        ValueGenerated.Never,
    "Application-generated Order identifier.");

Require(
    orderItem.FindProperty(nameof(OrderItem.Id))!.ValueGenerated ==
        ValueGenerated.Never,
    "Application-generated OrderItem identifier.");

// Aggregate relationship.
var foreignKey = orderItem.GetForeignKeys().Single();

Require(
    foreignKey.PrincipalEntityType.ClrType == typeof(Order) &&
    foreignKey.IsRequired &&
    foreignKey.DeleteBehavior == DeleteBehavior.Cascade,
    "Required aggregate relationship with cascade deletion.");

Require(
    foreignKey.Properties.Single().Name == "OrderId" &&
    foreignKey.Properties.Single().IsShadowProperty(),
    "Strongly typed shadow foreign key.");

var navigation = order.FindNavigation(nameof(Order.Items));

Require(
    navigation is not null &&
    navigation.IsCollection &&
    navigation.FieldInfo?.Name == "_items" &&
    navigation.GetPropertyAccessMode() == PropertyAccessMode.Field,
    "Aggregate collection backing-field access.");

// Monetary complex type.
var unitPrice = orderItem.FindComplexProperty(
    nameof(OrderItem.UnitPrice))
    ?? throw new InvalidOperationException(
        "Money complex property was not found.");

Require(
    !unitPrice.IsNullable &&
    unitPrice.ComplexType.ClrType == typeof(Money),
    "Required Money complex type.");

var amount = unitPrice.ComplexType
    .FindProperty(nameof(Money.Amount))!;

Require(
    amount.ClrType == typeof(decimal) &&
    !amount.IsNullable &&
    amount.GetPrecision() == Money.Precision &&
    amount.GetScale() == Money.Scale,
    "Domain-defined monetary precision and scale.");

var currency = unitPrice.ComplexType
    .FindProperty(nameof(Money.Currency))!;

Require(
    currency.ClrType == typeof(string) &&
    !currency.IsNullable &&
    currency.GetMaxLength() == 3 &&
    currency.IsUnicode() == false,
    "Required monetary currency mapping.");

// Optimistic concurrency.
var rowVersion = order.FindProperty("RowVersion")
    ?? throw new InvalidOperationException(
        "RowVersion property was not found.");

Require(
    rowVersion.ClrType == typeof(byte[]) &&
    rowVersion.IsShadowProperty() &&
    rowVersion.IsConcurrencyToken &&
    rowVersion.ValueGenerated == ValueGenerated.OnAddOrUpdate,
    "Database-generated shadow concurrency token.");

// Computed property and event exclusions.
Require(
    order.FindProperty(nameof(Order.TotalAmount)) is null &&
    order.FindComplexProperty(nameof(Order.TotalAmount)) is null,
    "Computed order total excluded.");

Require(
    orderItem.FindProperty(nameof(OrderItem.Subtotal)) is null &&
    orderItem.FindComplexProperty(nameof(OrderItem.Subtotal)) is null,
    "Computed item subtotal excluded.");

Require(
    order.FindProperty(nameof(Order.DomainEvents)) is null &&
    order.FindNavigation(nameof(Order.DomainEvents)) is null,
    "Domain events excluded.");

// Retrieve the complete design-time model for relational metadata.
var designModel = context.GetService<IDesignTimeModel>().Model;

var designOrder = designModel.FindEntityType(typeof(Order))!;
var designOrderItem = designModel.FindEntityType(typeof(OrderItem))!;

Require(
    designOrder.GetCheckConstraints().Count() == 6,
    "Six order check constraints.");

Require(
    designOrderItem.GetCheckConstraints().Count() == 7,
    "Seven order item check constraints.");

Require(
    designOrder.GetIndexes().Any(index =>
        index.Properties.Select(property => property.Name)
            .SequenceEqual([nameof(Order.CustomerId)])),
    "Customer identifier index.");

Require(
    designOrderItem.GetIndexes().Any(index =>
        index.IsUnique &&
        index.Properties.Select(property => property.Name)
            .SequenceEqual(["OrderId", nameof(OrderItem.ProductId)])),
    "Composite unique order-product index.");

// Compile representative repository query shapes.
var orderId = new OrderId(Guid.NewGuid());
var customerId = new CustomerId(Guid.NewGuid());

var orderQuery = context.Orders
    .AsTracking()
    .Include(entity => entity.Items)
    .AsSingleQuery()
    .Where(entity => entity.Id == orderId);

var customerQuery = context.Orders
    .AsTracking()
    .Include(entity => entity.Items)
    .AsSingleQuery()
    .Where(entity => entity.CustomerId == customerId);

Console.WriteLine(orderQuery.ToQueryString());
Console.WriteLine(customerQuery.ToQueryString());

Require(
    true,
    "Strongly typed aggregate queries compiled.");

// Generate SQL without executing it.
Console.WriteLine(
    context.Database.GenerateCreateScript());

Console.WriteLine();
Console.WriteLine(
    "Persistence metadata and query validation completed.");

static void ValidateIdentifier(
    IEntityType entityType,
    string propertyName,
    Type expectedType)
{
    var property = entityType.FindProperty(propertyName)
        ?? throw new InvalidOperationException(
            $"Property '{propertyName}' was not found.");

    var converter = property.GetTypeMapping().Converter;

    Require(
        property.ClrType == expectedType &&
        converter is not null &&
        converter.ProviderClrType == typeof(Guid) &&
        property.GetColumnType() == "uniqueidentifier",
        $"{entityType.ClrType.Name}.{propertyName} identifier mapping.");
}

static void Require(bool condition, string description)
{
    if (!condition)
    {
        throw new InvalidOperationException(
            $"Validation failed: {description}");
    }

    Console.WriteLine($"[PASS] {description}");
}
