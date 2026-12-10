using Microsoft.Extensions.DependencyInjection;
using OrderManagement.Application.Common.Abstractions.Messaging;
using OrderManagement.Domain.Common;
using System.Collections.Concurrent;
using System.Reflection;

namespace OrderManagement.Infrastructure.Messaging;

public sealed class DomainEventDispatcher(
    IServiceProvider serviceProvider) : IDomainEventDispatcher
{
    private readonly IServiceProvider _serviceProvider = serviceProvider
        ?? throw new ArgumentNullException(nameof(serviceProvider));

    private delegate Task DispatchDelegate(
        IServiceProvider serviceProvider,
        IDomainEvent domainEvent,
        CancellationToken cancellationToken);

    private static readonly ConcurrentDictionary<Type, DispatchDelegate>
        DispatchCache = new();

    private static readonly MethodInfo DispatchMethod =
        typeof(DomainEventDispatcher).GetMethod(
            nameof(DispatchEventAsync),
            BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new InvalidOperationException(
            "The domain event dispatch method was not found.");

    public async Task DispatchAsync(
        IReadOnlyCollection<IDomainEvent> domainEvents,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(domainEvents);

        cancellationToken.ThrowIfCancellationRequested();

        var events = domainEvents.ToArray();

        if (Array.Exists(events, static domainEvent => domainEvent is null))
        {
            throw new ArgumentException(
                "The domain event collection cannot contain null elements.",
                nameof(domainEvents));
        }

        foreach (var domainEvent in events)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var dispatch = DispatchCache.GetOrAdd(
                domainEvent.GetType(),
                CreateDispatchDelegate);

            await dispatch(
                _serviceProvider,
                domainEvent,
                cancellationToken);
        }
    }

    private static DispatchDelegate CreateDispatchDelegate(
        Type domainEventType)
    {
        return DispatchMethod
            .MakeGenericMethod(domainEventType)
            .CreateDelegate<DispatchDelegate>();
    }

    private static async Task DispatchEventAsync<TDomainEvent>(
        IServiceProvider serviceProvider,
        IDomainEvent domainEvent,
        CancellationToken cancellationToken)
        where TDomainEvent : IDomainEvent
    {
        cancellationToken.ThrowIfCancellationRequested();

        var handlers = serviceProvider
            .GetServices<IDomainEventHandler<TDomainEvent>>();

        foreach (var handler in handlers)
        {
            cancellationToken.ThrowIfCancellationRequested();

            await handler.HandleAsync(
                (TDomainEvent)domainEvent,
                cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();
        }
    }
}
