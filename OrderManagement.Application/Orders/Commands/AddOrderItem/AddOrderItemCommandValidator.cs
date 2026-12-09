using FluentValidation;
using OrderManagement.Application.Orders.Errors;
using OrderManagement.Application.Orders.Validation;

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
            .ValidCurrency();
    }
}
