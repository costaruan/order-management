using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using OrderManagement.Application.Common.Abstractions.Messaging;
using OrderManagement.Application.Orders.Commands.AddOrderItem;
using OrderManagement.Application.Orders.Commands.CancelOrder;
using OrderManagement.Application.Orders.Commands.ChangeOrderItemQuantity;
using OrderManagement.Application.Orders.Commands.CreateOrder;
using OrderManagement.Application.Orders.Commands.DeliverOrder;
using OrderManagement.Application.Orders.Commands.PayOrder;
using OrderManagement.Application.Orders.Commands.RemoveOrderItem;
using OrderManagement.Application.Orders.Commands.ShipOrder;
using OrderManagement.Application.Orders.Commands.SubmitOrder;
using OrderManagement.Application.Orders.DTOs;
using OrderManagement.Application.Orders.Queries.GetOrderById;
using OrderManagement.Application.Orders.Queries.GetOrdersByCustomerId;

namespace OrderManagement.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(
        this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        AddCommandHandlers(services);
        AddQueryHandlers(services);
        AddValidators(services);

        return services;
    }

    private static void AddCommandHandlers(
        IServiceCollection services)
    {
        services.AddScoped<
            ICommandHandler<CreateOrderCommand, Guid>,
            CreateOrderCommandHandler>();

        services.AddScoped<
            ICommandHandler<AddOrderItemCommand, Guid>,
            AddOrderItemCommandHandler>();

        services.AddScoped<
            ICommandHandler<RemoveOrderItemCommand>,
            RemoveOrderItemCommandHandler>();

        services.AddScoped<
            ICommandHandler<ChangeOrderItemQuantityCommand>,
            ChangeOrderItemQuantityCommandHandler>();

        services.AddScoped<
            ICommandHandler<SubmitOrderCommand>,
            SubmitOrderCommandHandler>();

        services.AddScoped<
            ICommandHandler<PayOrderCommand>,
            PayOrderCommandHandler>();

        services.AddScoped<
            ICommandHandler<ShipOrderCommand>,
            ShipOrderCommandHandler>();

        services.AddScoped<
            ICommandHandler<DeliverOrderCommand>,
            DeliverOrderCommandHandler>();

        services.AddScoped<
            ICommandHandler<CancelOrderCommand>,
            CancelOrderCommandHandler>();
    }

    private static void AddQueryHandlers(
        IServiceCollection services)
    {
        services.AddScoped<
            IQueryHandler<GetOrderByIdQuery, OrderDto>,
            GetOrderByIdQueryHandler>();

        services.AddScoped<
            IQueryHandler<
                GetOrdersByCustomerIdQuery,
                IReadOnlyCollection<OrderSummaryDto>>,
            GetOrdersByCustomerIdQueryHandler>();
    }

    private static void AddValidators(
        IServiceCollection services)
    {
        // Command validators

        services.AddScoped<
            IValidator<CreateOrderCommand>,
            CreateOrderCommandValidator>();

        services.AddScoped<
            IValidator<AddOrderItemCommand>,
            AddOrderItemCommandValidator>();

        services.AddScoped<
            IValidator<RemoveOrderItemCommand>,
            RemoveOrderItemCommandValidator>();

        services.AddScoped<
            IValidator<ChangeOrderItemQuantityCommand>,
            ChangeOrderItemQuantityCommandValidator>();

        services.AddScoped<
            IValidator<SubmitOrderCommand>,
            SubmitOrderCommandValidator>();

        services.AddScoped<
            IValidator<PayOrderCommand>,
            PayOrderCommandValidator>();

        services.AddScoped<
            IValidator<ShipOrderCommand>,
            ShipOrderCommandValidator>();

        services.AddScoped<
            IValidator<DeliverOrderCommand>,
            DeliverOrderCommandValidator>();

        services.AddScoped<
            IValidator<CancelOrderCommand>,
            CancelOrderCommandValidator>();

        // Query validators

        services.AddScoped<
            IValidator<GetOrderByIdQuery>,
            GetOrderByIdQueryValidator>();

        services.AddScoped<
            IValidator<GetOrdersByCustomerIdQuery>,
            GetOrdersByCustomerIdQueryValidator>();
    }
}
