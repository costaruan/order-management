using FluentValidation;
using OrderManagement.Application.Orders.Errors;

namespace OrderManagement.Application.Orders.Commands.DeliverOrder;

public sealed class DeliverOrderCommandValidator
    : AbstractValidator<DeliverOrderCommand>
{
    public DeliverOrderCommandValidator()
    {
        ClassLevelCascadeMode = CascadeMode.Stop;
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(command => command.OrderId)
            .NotEmpty()
            .WithErrorCode(OrderErrors.InvalidOrderId.Code)
            .WithMessage(OrderErrors.InvalidOrderId.Description);
    }
}
