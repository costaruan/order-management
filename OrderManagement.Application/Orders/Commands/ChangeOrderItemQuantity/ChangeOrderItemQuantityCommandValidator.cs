using FluentValidation;
using OrderManagement.Application.Orders.Errors;

namespace OrderManagement.Application.Orders.Commands.ChangeOrderItemQuantity;

public sealed class ChangeOrderItemQuantityCommandValidator
    : AbstractValidator<ChangeOrderItemQuantityCommand>
{
    public ChangeOrderItemQuantityCommandValidator()
    {
        ClassLevelCascadeMode = CascadeMode.Stop;
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(command => command.OrderId)
            .NotEmpty()
            .WithErrorCode(OrderErrors.InvalidOrderId.Code)
            .WithMessage(OrderErrors.InvalidOrderId.Description);

        RuleFor(command => command.OrderItemId)
            .NotEmpty()
            .WithErrorCode(OrderErrors.InvalidItemId.Code)
            .WithMessage(OrderErrors.InvalidItemId.Description);

        RuleFor(command => command.Quantity)
            .GreaterThan(0)
            .WithErrorCode(OrderErrors.InvalidQuantity.Code)
            .WithMessage(OrderErrors.InvalidQuantity.Description);
    }
}
