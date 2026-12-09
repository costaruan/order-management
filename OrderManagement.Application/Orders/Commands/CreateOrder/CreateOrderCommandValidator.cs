using FluentValidation;
using OrderManagement.Application.Orders.Errors;
using OrderManagement.Application.Orders.Validation;

namespace OrderManagement.Application.Orders.Commands.CreateOrder;

public sealed class CreateOrderCommandValidator
    : AbstractValidator<CreateOrderCommand>
{
    public CreateOrderCommandValidator()
    {
        ClassLevelCascadeMode = CascadeMode.Stop;
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(command => command.CustomerId)
            .NotEmpty()
            .WithErrorCode(OrderErrors.InvalidCustomerId.Code)
            .WithMessage(OrderErrors.InvalidCustomerId.Description);

        RuleFor(command => command.Currency)
            .ValidCurrency();
    }
}
