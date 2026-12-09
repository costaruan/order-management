namespace OrderManagement.Application.Common.Results;

public sealed class Result<T> : Result
    where T : notnull
{
    private readonly T? _value;

    public T Value
        => IsSuccess
            ? _value!
            : throw new InvalidOperationException(
                "The value of a failed result cannot be accessed.");

    private Result(T value)
        : base(true, Error.None)
    {
        ArgumentNullException.ThrowIfNull(value);

        _value = value;
    }

    private Result(Error error)
        : base(false, error)
    {
        _value = default;
    }

    public static Result<T> Success(T value)
        => new(value);

    public new static Result<T> Failure(Error error)
        => new(error);
}
