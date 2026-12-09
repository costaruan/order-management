using FluentValidation;
using OrderManagement.Application.Orders.Errors;

namespace OrderManagement.Application.Orders.Commands.CancelOrder;

public sealed class CancelOrderCommandValidator
    : AbstractValidator<CancelOrderCommand>
{
    public CancelOrderCommandValidator()
    {
        ClassLevelCascadeMode = CascadeMode.Stop;
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(command => command.OrderId)
            .NotEmpty()
            .WithErrorCode(OrderErrors.InvalidOrderId.Code)
            .WithMessage(OrderErrors.InvalidOrderId.Description);
    }
}
