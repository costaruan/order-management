using FluentValidation;
using OrderManagement.Application.Orders.Errors;

namespace OrderManagement.Application.Orders.Queries.GetOrdersByCustomerId;

public sealed class GetOrdersByCustomerIdQueryValidator
    : AbstractValidator<GetOrdersByCustomerIdQuery>
{
    public GetOrdersByCustomerIdQueryValidator()
    {
        ClassLevelCascadeMode = CascadeMode.Stop;
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(query => query.CustomerId)
            .NotEmpty()
            .WithErrorCode(OrderErrors.InvalidCustomerId.Code)
            .WithMessage(OrderErrors.InvalidCustomerId.Description);
    }
}
