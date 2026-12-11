using Microsoft.Extensions.DependencyInjection;
using OrderManagement.Application.Common.Abstractions.Messaging;
using OrderManagement.Application.Common.Abstractions.Persistence;
using OrderManagement.Application.Common.Abstractions.Services;
using OrderManagement.Domain.Common;
using OrderManagement.Domain.Orders.Events;
using OrderManagement.Domain.Orders.Repositories;
using OrderManagement.Infrastructure.Persistence;

namespace OrderManagement.PersistenceSmokeTests.Messaging;

internal sealed class DomainEventProbe(
    OrderManagementDbContext context,
    IUnitOfWork unitOfWork,
    IOrderRepository repository,
    IGuidGenerator guidGenerator,
    IDateTimeProvider clock)
{
    public OrderManagementDbContext Context { get; } = context;

    public IUnitOfWork UnitOfWork { get; } = unitOfWork;

    public IOrderRepository Repository { get; } = repository;

    public IGuidGenerator GuidGenerator { get; } = guidGenerator;

    public IDateTimeProvider Clock { get; } = clock;

    public bool Enabled { get; private set; }

    public CancellationToken ExpectedToken { get; private set; }

    public List<string> Trace { get; } = [];

    public List<IDomainEvent> ReceivedEvents { get; } = [];

    public Func<
        DomainEventProbe,
        OrderCreatedDomainEvent,
        CancellationToken,
        Task>? OnCreated
    { get; set; }

    public Func<
        DomainEventProbe,
        OrderSubmittedDomainEvent,
        CancellationToken,
        Task>? OnSubmitted
    { get; set; }

    public void Enable(CancellationToken cancellationToken)
    {
        Enabled = true;
        ExpectedToken = cancellationToken;
    }
}

internal static class DiagnosticDomainEventHandlers
{
    public static void Register(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<DomainEventProbe>();

        RegisterHandler<OrderCreatedDomainEvent>(
            services,
            "created:first",
            static (probe, domainEvent, cancellationToken) =>
                probe.OnCreated?.Invoke(
                    probe,
                    domainEvent,
                    cancellationToken)
                ?? Task.CompletedTask);

        RegisterHandler<OrderCreatedDomainEvent>(
            services,
            "created:second");

        RegisterHandler<OrderSubmittedDomainEvent>(
            services,
            "submitted",
            static (probe, domainEvent, cancellationToken) =>
                probe.OnSubmitted?.Invoke(
                    probe,
                    domainEvent,
                    cancellationToken)
                ?? Task.CompletedTask);
    }

    private static void RegisterHandler<TDomainEvent>(
        IServiceCollection services,
        string name,
        Func<
            DomainEventProbe,
            TDomainEvent,
            CancellationToken,
            Task>? reaction = null)
        where TDomainEvent : IDomainEvent
    {
        services.AddScoped<IDomainEventHandler<TDomainEvent>>(
            provider => new RecordingHandler<TDomainEvent>(
                provider.GetRequiredService<DomainEventProbe>(),
                provider.GetRequiredService<OrderManagementDbContext>(),
                provider.GetRequiredService<IUnitOfWork>(),
                name,
                reaction));
    }

    private sealed class RecordingHandler<TDomainEvent>(
        DomainEventProbe probe,
        OrderManagementDbContext context,
        IUnitOfWork unitOfWork,
        string name,
        Func<
            DomainEventProbe,
            TDomainEvent,
            CancellationToken,
            Task>? reaction)
        : IDomainEventHandler<TDomainEvent>
        where TDomainEvent : IDomainEvent
    {
        public async Task HandleAsync(
            TDomainEvent domainEvent,
            CancellationToken cancellationToken = default)
        {
            if (!probe.Enabled)
            {
                return;
            }

            cancellationToken.ThrowIfCancellationRequested();

            if (!ReferenceEquals(context, probe.Context) ||
                !ReferenceEquals(unitOfWork, probe.UnitOfWork) ||
                !ReferenceEquals(context, unitOfWork))
            {
                throw new InvalidOperationException(
                    "The diagnostic handler did not resolve " +
                    "the current scoped persistence context.");
            }

            if (cancellationToken != probe.ExpectedToken)
            {
                throw new InvalidOperationException(
                    "The original cancellation token was not propagated.");
            }

            probe.Trace.Add($"{name}:start");
            probe.ReceivedEvents.Add(domainEvent);

            // Establish a genuine asynchronous execution boundary.
            await Task.Yield();

            cancellationToken.ThrowIfCancellationRequested();

            if (reaction is not null)
            {
                await reaction(
                    probe,
                    domainEvent,
                    cancellationToken);
            }

            probe.Trace.Add($"{name}:end");
        }
    }
}
