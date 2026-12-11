using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace OrderManagement.Api.Common.Serialization;

public sealed class MonetaryAmountSchemaTransformer : IOpenApiSchemaTransformer
{
    public Task TransformAsync(
        OpenApiSchema schema,
        OpenApiSchemaTransformerContext context,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (context.JsonPropertyInfo?.CustomConverter
            is MonetaryAmountJsonConverter)
        {
            schema.Type = JsonSchemaType.String;
            schema.Format = null;
            schema.Pattern = MonetaryAmountJsonConverter.Pattern;
            schema.Description =
                "Invariant decimal string with at most 15 integer digits " +
                "and four significant fractional digits. Responses use four fractional digits.";
        }

        return Task.CompletedTask;
    }
}
