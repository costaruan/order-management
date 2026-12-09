namespace OrderManagement.Application.Common.Results;

public sealed record Error
{
    public static readonly Error None = new(
        string.Empty,
        string.Empty,
        ErrorType.None);

    public string Code { get; }

    public string Description { get; }

    public ErrorType Type { get; }

    private Error(
        string code,
        string description,
        ErrorType type)
    {
        if (!Enum.IsDefined(type))
        {
            throw new ArgumentOutOfRangeException(
                nameof(type),
                type,
                "Invalid error type.");
        }

        if (type == ErrorType.None)
        {
            if (code != string.Empty ||
                description != string.Empty)
            {
                throw new ArgumentException(
                    "An empty error cannot contain a code or description.");
            }
        }
        else
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(code);
            ArgumentException.ThrowIfNullOrWhiteSpace(description);
        }

        Code = code;
        Description = description;
        Type = type;
    }

    public static Error Failure(
        string code,
        string description)
        => new(code, description, ErrorType.Failure);

    public static Error Validation(
        string code,
        string description)
        => new(code, description, ErrorType.Validation);

    public static Error NotFound(
        string code,
        string description)
        => new(code, description, ErrorType.NotFound);

    public static Error Conflict(
        string code,
        string description)
        => new(code, description, ErrorType.Conflict);

    public static Error Unauthorized(
        string code,
        string description)
        => new(code, description, ErrorType.Unauthorized);

    public static Error Forbidden(
        string code,
        string description)
        => new(code, description, ErrorType.Forbidden);
}
