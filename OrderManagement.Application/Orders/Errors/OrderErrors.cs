using OrderManagement.Application.Common.Results;
using OrderManagement.Domain.Orders.Enums;
using OrderManagement.Domain.Orders.ValueObjects;
using System.Globalization;

namespace OrderManagement.Application.Orders.Errors;

public static class OrderErrors
{
    // Order identification

    public static Error NotFound(Guid orderId)
        => Error.NotFound(
            "Order.NotFound",
            $"Order '{orderId}' was not found.");

    public static readonly Error InvalidOrderId
        = Error.Validation(
            "Order.InvalidOrderId",
            "Order identifier cannot be empty.");

    public static readonly Error InvalidCustomerId
        = Error.Validation(
            "Order.InvalidCustomerId",
            "Customer identifier cannot be empty.");

    // Currency and monetary values

    public static readonly Error InvalidCurrency
        = Error.Validation(
            "Order.InvalidCurrency",
            "Currency must be represented by a three-letter code.");

    public static Error CurrencyMismatch(
        string expectedCurrency,
        string actualCurrency)
        => Error.Validation(
            "Order.CurrencyMismatch",
            $"Currency '{actualCurrency}' does not match " +
            $"order currency '{expectedCurrency}'.");

    public static readonly Error AmountOverflow
        = Error.Validation(
            "Order.AmountOverflow",
            "The resulting monetary amount exceeds the supported range.");

    // Order lifecycle

    public static Error InvalidStatus(
        OrderStatus currentStatus,
        OrderStatus expectedStatus)
        => Error.Conflict(
            "Order.InvalidStatus",
            $"Operation requires order status '{expectedStatus}', " +
            $"but the current status is '{currentStatus}'.");

    public static readonly Error EmptyOrder
        = Error.Conflict(
            "Order.EmptyOrder",
            "An order must contain at least one item before submission.");

    public static Error CannotCancel(OrderStatus currentStatus)
        => Error.Conflict(
            "Order.CannotCancel",
            $"An order with status '{currentStatus}' cannot be cancelled.");

    // Payment

    public static readonly Error InvalidPaymentAmount
        = Error.Validation(
            "Order.InvalidPaymentAmount",
            "Payment amount must be between zero and " +
            $"{Money.MaxAmount.ToString(CultureInfo.InvariantCulture)}, " +
            $"with no more than {Money.Scale} significant fractional digits.");

    public static readonly Error PaymentAmountMismatch
        = Error.Validation(
            "Order.PaymentAmountMismatch",
            "Paid amount must match the total order amount.");

    // Order items

    public static Error ItemNotFound(Guid itemId)
        => Error.NotFound(
            "OrderItem.NotFound",
            $"Order item '{itemId}' was not found.");

    public static readonly Error InvalidItemId
        = Error.Validation(
            "OrderItem.InvalidItemId",
            "Order item identifier cannot be empty.");

    public static readonly Error InvalidProductId
        = Error.Validation(
            "OrderItem.InvalidProductId",
            "Product identifier cannot be empty.");

    public static readonly Error InvalidQuantity
        = Error.Validation(
            "OrderItem.InvalidQuantity",
            "Order item quantity must be greater than zero.");

    public static readonly Error InvalidUnitPrice
        = Error.Validation(
            "OrderItem.InvalidUnitPrice",
            "Unit price must be between zero and " +
            $"{Money.MaxAmount.ToString(CultureInfo.InvariantCulture)}, " +
            $"with no more than {Money.Scale} significant fractional digits.");

    public static Error DuplicateItemId(Guid itemId)
        => Error.Conflict(
            "Order.DuplicateItemId",
            $"Order item '{itemId}' already exists in the order.");

    public static Error DuplicateProduct(Guid productId)
        => Error.Conflict(
            "Order.DuplicateProduct",
            $"Product '{productId}' already exists in the order.");
}
