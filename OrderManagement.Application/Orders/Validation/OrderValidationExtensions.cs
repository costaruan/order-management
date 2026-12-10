using FluentValidation;
using OrderManagement.Application.Common.Results;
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

    public static IRuleBuilderOptions<T, decimal> ValidMonetaryAmount<T>(
        this IRuleBuilder<T, decimal> ruleBuilder,
        Error error)
    {
        ArgumentNullException.ThrowIfNull(error);

        return ruleBuilder
            .Must(Money.IsValidAmount)
            .WithErrorCode(error.Code)
            .WithMessage(error.Description);
    }
}
