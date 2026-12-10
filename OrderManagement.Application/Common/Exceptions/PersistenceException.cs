namespace OrderManagement.Application.Common.Exceptions;

public class PersistenceException(
    string message,
    Exception innerException) : Exception(message, innerException)
{
}
