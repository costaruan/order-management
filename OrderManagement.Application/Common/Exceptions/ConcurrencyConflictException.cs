namespace OrderManagement.Application.Common.Exceptions;

public sealed class ConcurrencyConflictException(
    string message,
    Exception innerException)
        : PersistenceException(message, innerException)
{
}
