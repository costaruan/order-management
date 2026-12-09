using FluentValidation;
using OrderManagement.Application.Orders.Errors;

namespace OrderManagement.Application.Orders.Queries.GetOrderById;

public sealed class GetOrderByIdQueryValidator
    : AbstractValidator<GetOrderByIdQuery>
{
    public GetOrderByIdQueryValidator()
    {
        ClassLevelCascadeMode = CascadeMode.Stop;
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(query => query.OrderId)
            .NotEmpty()
            .WithErrorCode(OrderErrors.InvalidOrderId.Code)
            .WithMessage(OrderErrors.InvalidOrderId.Description);
    }
}
