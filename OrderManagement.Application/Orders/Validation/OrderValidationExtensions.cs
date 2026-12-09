using FluentValidation;
using OrderManagement.Application.Orders.Errors;
using OrderManagement.Domain.Orders.ValueObjects;

namespace OrderManagement.Application.Orders.Validation;

public static class OrderValidationExtensions
{
    public static IRuleBuilderOptions<T, string> ValidCurrency<T>(
        this IRuleBuilder<T, string> ruleBuilder)
    {
        return ruleBuilder
            .Must(Money.IsValidCurrency)
            .WithErrorCode(OrderErrors.InvalidCurrency.Code)
            .WithMessage(OrderErrors.InvalidCurrency.Description);
    }
}
