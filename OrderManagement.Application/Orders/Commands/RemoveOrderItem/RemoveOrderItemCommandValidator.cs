using FluentValidation;
using OrderManagement.Application.Orders.Errors;

namespace OrderManagement.Application.Orders.Commands.RemoveOrderItem;

public sealed class RemoveOrderItemCommandValidator
    : AbstractValidator<RemoveOrderItemCommand>
{
    public RemoveOrderItemCommandValidator()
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
    }
}
