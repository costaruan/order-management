using OrderManagement.Domain.Common;

namespace OrderManagement.Application.Common.Abstractions.Messaging;

public interface IDomainEventDispatcher
{
    Task DispatchAsync(
        IReadOnlyCollection<IDomainEvent> domainEvents,
        CancellationToken cancellationToken = default);
}
