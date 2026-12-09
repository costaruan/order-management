using FluentValidation;
using OrderManagement.Application.Orders.Errors;

namespace OrderManagement.Application.Orders.Commands.AddOrderItem;

public sealed class AddOrderItemCommandValidator
    : AbstractValidator<AddOrderItemCommand>
{
    public AddOrderItemCommandValidator()
    {
        ClassLevelCascadeMode = CascadeMode.Stop;
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(command => command.OrderId)
            .NotEmpty()
            .WithErrorCode(OrderErrors.InvalidOrderId.Code)
            .WithMessage(OrderErrors.InvalidOrderId.Description);

        RuleFor(command => command.ProductId)
            .NotEmpty()
            .WithErrorCode(OrderErrors.InvalidProductId.Code)
            .WithMessage(OrderErrors.InvalidProductId.Description);

        RuleFor(command => command.Quantity)
            .GreaterThan(0)
            .WithErrorCode(OrderErrors.InvalidQuantity.Code)
            .WithMessage(OrderErrors.InvalidQuantity.Description);

        RuleFor(command => command.UnitPrice)
            .GreaterThanOrEqualTo(0m)
            .WithErrorCode(OrderErrors.InvalidUnitPrice.Code)
            .WithMessage(OrderErrors.InvalidUnitPrice.Description);

        RuleFor(command => command.Currency)
            .Must(IsValidCurrency)
            .WithErrorCode(OrderErrors.InvalidCurrency.Code)
            .WithMessage(OrderErrors.InvalidCurrency.Description);
    }

    private static bool IsValidCurrency(string? currency)
    {
        if (string.IsNullOrWhiteSpace(currency))
        {
            return false;
        }

        var normalized = currency.Trim().ToUpperInvariant();

        return normalized.Length == 3 &&
            normalized.All(character => character is >= 'A' and <= 'Z');
    }
}
