using OrderManagement.Application.Common.Abstractions.Services;

namespace OrderManagement.Infrastructure.Services;

public sealed class GuidGenerator : IGuidGenerator
{
    public Guid NewGuid()
        => Guid.NewGuid();
}
