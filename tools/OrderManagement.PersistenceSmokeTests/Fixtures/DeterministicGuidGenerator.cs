using OrderManagement.Application.Common.Abstractions.Services;

namespace OrderManagement.PersistenceSmokeTests.Fixtures;

internal sealed class DeterministicGuidGenerator
    : IGuidGenerator
{
    private long _sequence;

    public Guid NewGuid()
    {
        var sequence = Interlocked.Increment(
            ref _sequence);

        if (sequence <= 0 ||
            sequence > 0xFFFFFFFFFFFFL)
        {
            throw new OverflowException(
                "The deterministic GUID sequence was exhausted.");
        }

        return Guid.ParseExact(
            $"00000000-0000-4000-8000-{sequence:x12}",
            "D");
    }
}
