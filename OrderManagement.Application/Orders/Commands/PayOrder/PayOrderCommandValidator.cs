using FluentValidation;
using OrderManagement.Application.Orders.Errors;
using OrderManagement.Application.Orders.Validation;

namespace OrderManagement.Application.Orders.Commands.PayOrder;

public sealed class PayOrderCommandValidator
    : AbstractValidator<PayOrderCommand>
{
    public PayOrderCommandValidator()
    {
        ClassLevelCascadeMode = CascadeMode.Stop;
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(command => command.OrderId)
            .NotEmpty()
            .WithErrorCode(OrderErrors.InvalidOrderId.Code)
            .WithMessage(OrderErrors.InvalidOrderId.Description);

        RuleFor(command => command.PaidAmount)
            .GreaterThanOrEqualTo(0m)
            .WithErrorCode(OrderErrors.InvalidPaymentAmount.Code)
            .WithMessage(OrderErrors.InvalidPaymentAmount.Description);

        RuleFor(command => command.Currency)
            .ValidCurrency();
    }
}
