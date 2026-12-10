using OrderManagement.Application.Common.Abstractions.Services;

namespace OrderManagement.Infrastructure.Services;

public sealed class DateTimeProvider(
    TimeProvider timeProvider) : IDateTimeProvider
{
    private readonly TimeProvider _timeProvider = timeProvider
        ?? throw new ArgumentNullException(nameof(timeProvider));

    public DateTimeOffset UtcNow
        => _timeProvider.GetUtcNow().ToUniversalTime();
}
