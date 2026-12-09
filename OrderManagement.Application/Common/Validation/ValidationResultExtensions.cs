using FluentValidation.Results;
using OrderManagement.Application.Common.Results;

namespace OrderManagement.Application.Common.Validation;

public static class ValidationResultExtensions
{
    public static Result ToFailureResult(
        this ValidationResult validationResult)
        => Result.Failure(
            ToValidationError(validationResult));

    public static Result<T> ToFailureResult<T>(
        this ValidationResult validationResult)
        where T : notnull
        => Result<T>.Failure(
            ToValidationError(validationResult));

    private static Error ToValidationError(
        ValidationResult validationResult)
    {
        ArgumentNullException.ThrowIfNull(validationResult);

        if (validationResult.IsValid)
        {
            throw new InvalidOperationException(
                "A successful validation result cannot be converted " +
                "into a failure result.");
        }

        var failure = validationResult.Errors[0];

        return Error.Validation(
            failure.ErrorCode,
            failure.ErrorMessage);
    }
}
