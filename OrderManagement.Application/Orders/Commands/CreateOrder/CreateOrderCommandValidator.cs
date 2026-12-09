using FluentValidation;
using OrderManagement.Application.Orders.Errors;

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
