namespace OrderManagement.PersistenceSmokeTests.Common;

internal static class SmokeTestAssert
{
    public static void Require(
        bool condition,
        string description)
    {
        if (!condition)
        {
            throw new InvalidOperationException(
                $"Smoke test failed: {description}");
        }

        Console.WriteLine($"[PASS] {description}");
    }

    public static void Equal<T>(
        T expected,
        T actual,
        string description)
    {
        if (!EqualityComparer<T>.Default.Equals(
                expected,
                actual))
        {
            throw new InvalidOperationException(
                $"Smoke test failed: {description}. " +
                $"Expected: {expected}. Actual: {actual}.");
        }

        Console.WriteLine($"[PASS] {description}");
    }

    public static async Task<TException> ThrowsAsync<TException>(
        Func<Task> action,
        string description)
        where TException : Exception
    {
        ArgumentNullException.ThrowIfNull(action);

        try
        {
            await action();
        }
        catch (TException exception)
        {
            Console.WriteLine($"[PASS] {description}");

            return exception;
        }

        throw new InvalidOperationException(
            $"Smoke test failed: {description}. " +
            $"Expected exception: {typeof(TException).Name}.");
    }
}
