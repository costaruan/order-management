namespace OrderManagement.Application.Common.Abstractions.Messaging;

public interface ICommand
{
}

public interface ICommand<TResponse>
    where TResponse : notnull
{
}
