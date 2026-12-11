namespace OrderManagement.PersistenceSmokeTests.Fixtures;

internal sealed class DeterministicTimeProvider(
    DateTimeOffset initialUtcNow) : TimeProvider
{
    private readonly object _sync = new();

    private DateTimeOffset _utcNow =
        initialUtcNow.ToUniversalTime();

    public override DateTimeOffset GetUtcNow()
    {
        lock (_sync)
        {
            return _utcNow;
        }
    }

    public void Advance(TimeSpan interval)
    {
        if (interval < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(interval),
                "The test clock cannot move backward.");
        }

        lock (_sync)
        {
            _utcNow = _utcNow.Add(interval);
        }
    }
}
