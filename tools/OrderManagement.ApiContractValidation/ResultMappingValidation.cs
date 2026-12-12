using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrderManagement.Api.Common.Results;
using OrderManagement.Api.Common.Serialization;
using OrderManagement.Api.Orders.Contracts.Responses;
using OrderManagement.Application.Common.Results;
using OrderManagement.Application.Orders.Errors;
using System.Diagnostics;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OrderManagement.ApiContractValidation;

internal static class ResultMappingValidation
{
    private const string AuthenticationScheme = "Diagnostic";
    private const string TraceHeader = "X-Diagnostic-TraceId";
    private const string AuthenticationHeader = "X-Diagnostic-Authentication";
    private const string SensitiveText = "diagnostic-secret-must-not-be-exposed";

    private static readonly Guid ItemId =
        Guid.Parse("70000000-0000-4000-8000-000000000001");

    private static readonly Guid ProductId =
        Guid.Parse("70000000-0000-4000-8000-000000000002");

    private static readonly (Error Error, int Status)[] Cases =
    [
        (OrderErrors.InvalidQuantity, StatusCodes.Status400BadRequest),
        (OrderErrors.NotFound(ItemId), StatusCodes.Status404NotFound),
        (OrderErrors.DuplicateProduct(ProductId), StatusCodes.Status409Conflict),
        (Error.Unauthorized("Diagnostic.Unauthorized", SensitiveText),
            StatusCodes.Status401Unauthorized),
        (Error.Forbidden("Diagnostic.Forbidden", SensitiveText),
            StatusCodes.Status403Forbidden),
        (Error.Failure(SensitiveText, SensitiveText),
            StatusCodes.Status500InternalServerError)
    ];

    public static async Task RunAsync()
    {
        Console.WriteLine("Result-to-HTTP mapping validation");

        VerifyGuards();
        VerifyTraceFallback();

        // Exercise both the current production fallback and compatibility
        // with the Problem Details service planned for Phase 03.
        await VerifyHostAsync(useProblemDetailsService: false);
        await VerifyHostAsync(useProblemDetailsService: true);

        Console.WriteLine("Result-to-HTTP mapping validation completed.");
    }

    private static void VerifyGuards()
    {
        var context = new DefaultHttpContext();

        Throws<ArgumentNullException>(
            () => ResultExtensions.ToHttpFailure(null!, context),
            "Null result rejected.");

        Throws<ArgumentNullException>(
            () => Result.Failure(OrderErrors.InvalidQuantity).ToHttpFailure(null!),
            "Null HTTP context rejected.");

        Throws<InvalidOperationException>(
            () => Result.Success().ToHttpFailure(context),
            "Non-generic success cannot be mapped as failure.");

        Throws<InvalidOperationException>(
            () => Result<Guid>.Success(ItemId).ToHttpFailure(context),
            "Generic success cannot be mapped as failure.");
    }

    private static void VerifyTraceFallback()
    {
        // Read the native result without executing it. This proves the
        // correlation policy even when no request Activity is available.
        var previous = Activity.Current;
        try
        {
            Activity.Current = null;
            var context = new DefaultHttpContext
            {
                TraceIdentifier = "diagnostic-context-trace"
            };

            var result = Result.Failure(OrderErrors.InvalidQuantity)
                .ToHttpFailure(context);

            Require(result is Microsoft.AspNetCore.Http.HttpResults.ProblemHttpResult problem &&
                Equals(problem.ProblemDetails.Extensions["traceId"], context.TraceIdentifier),
                "Trace identifier falls back to HttpContext.TraceIdentifier.");
        }
        finally
        {
            Activity.Current = previous;
        }
    }

    private static async Task VerifyHostAsync(bool useProblemDetailsService)
    {
        Console.WriteLine($"Problem Details service registered: {useProblemDetailsService}");

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.RespectNullableAnnotations = true;
            options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
        });
        builder.Services.AddOpenApi(options =>
            options.AddSchemaTransformer<MonetaryAmountSchemaTransformer>());
        builder.Services.AddAuthentication(AuthenticationScheme)
            .AddScheme<AuthenticationSchemeOptions, DiagnosticAuthenticationHandler>(
                AuthenticationScheme, _ => { });

        if (useProblemDetailsService)
        {
            builder.Services.AddProblemDetails();
        }

        await using var app = builder.Build();

        app.Use(async (context, next) =>
        {
            context.Response.Headers[TraceHeader] = Activity.Current?.Id
                ?? context.TraceIdentifier;
            await next(context);
        });

        app.UseAuthentication();
        app.MapOpenApi();

        // All routes are diagnostic-only, with no persistence dependencies.
        app.MapGet("/diagnostics/failures/{kind}/{classification}",
            (string kind, string classification, HttpContext context) =>
            {
                var error = Cases.Single(test =>
                    string.Equals(test.Error.Type.ToString(), classification,
                        StringComparison.Ordinal)).Error;

                Result result = kind switch
                {
                    "generic" => Result<Guid>.Failure(error),
                    "non-generic" => Result.Failure(error),
                    _ => throw new InvalidOperationException("Unknown diagnostic result kind.")
                };

                return result.ToHttpFailure(context);
            })
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status500InternalServerError)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        app.MapGet("/diagnostics/items/{itemId:guid}",
            IResult (Guid itemId, HttpContext context) =>
            {
                Result<OrderItemResponse> result = itemId == ItemId
                    ? Result<OrderItemResponse>.Success(new OrderItemResponse(
                        itemId, ProductId, 2, 12.3456m, 24.6912m, "BRL"))
                    : Result<OrderItemResponse>.Failure(OrderErrors.ItemNotFound(itemId));

                return result.IsSuccess
                    ? TypedResults.Ok(result.Value)
                    : result.ToHttpFailure(context);
            })
            .Produces<OrderItemResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapPost("/diagnostics/items",
            IResult (HttpContext context) =>
            {
                var result = Result<Guid>.Success(ItemId);
                return result.IsSuccess
                    ? TypedResults.Created(
                        $"/diagnostics/items/{result.Value:D}",
                        new OrderItemCreatedResponse(result.Value))
                    : result.ToHttpFailure(context);
            })
            .Produces<OrderItemCreatedResponse>(StatusCodes.Status201Created);

        app.MapPut("/diagnostics/items/{itemId:guid}/quantity",
            IResult (Guid itemId, HttpContext context) =>
            {
                var result = itemId == ItemId
                    ? Result.Success()
                    : Result.Failure(OrderErrors.ItemNotFound(itemId));

                return result.IsSuccess
                    ? TypedResults.NoContent()
                    : result.ToHttpFailure(context);
            })
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        await app.StartAsync();
        try
        {
            using var handler = new HttpClientHandler { AllowAutoRedirect = false };
            using var client = new HttpClient(handler)
            {
                BaseAddress = new Uri(app.Urls.Single()),
                Timeout = TimeSpan.FromSeconds(30)
            };

            foreach (var kind in new[] { "generic", "non-generic" })
            {
                foreach (var (error, status) in Cases)
                {
                    using var response = await client.GetAsync(
                        $"/diagnostics/failures/{kind}/{error.Type}");

                    Require((int)response.StatusCode == status,
                        $"{kind}: {error.Type} maps to {status}.");

                    if (error.Type is ErrorType.Unauthorized or ErrorType.Forbidden)
                    {
                        await VerifyAuthenticationAsync(response, error.Type);
                    }
                    else
                    {
                        await VerifyProblemAsync(response, error, status);
                    }
                }
            }

            await VerifySuccessAsync(client);
            await VerifyOpenApiAsync(client);
        }
        finally
        {
            await app.StopAsync();
        }
    }

    private static async Task VerifyProblemAsync(
        HttpResponseMessage response,
        Error error,
        int status)
    {
        Require(response.Content.Headers.ContentType?.MediaType == "application/problem+json",
            "Problem Details content type.");

        var body = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(body);
        var problem = document.RootElement;

        Require(problem.GetProperty("type").GetString() == "about:blank",
            "Standard problem type.");
        Require(problem.GetProperty("title").GetString() == ReasonPhrases.GetReasonPhrase(status),
            "Standard status title.");
        Require(problem.GetProperty("status").GetInt32() == status,
            "Problem status agrees with HTTP status.");
        Require(problem.GetProperty("traceId").GetString() ==
            response.Headers.GetValues(TraceHeader).Single(),
            "Problem Details contains the request correlation identifier.");
        Require(!problem.TryGetProperty("extensions", out _),
            "Extension members are serialized at the top level.");
        Require(!problem.TryGetProperty("stackTrace", out _),
            "No stack trace exposed.");

        if (error.Type == ErrorType.Failure)
        {
            Require(problem.GetProperty("code").GetString() == "General.Failure",
                "Internal failure uses a stable public error code.");
            Require(problem.GetProperty("detail").GetString() ==
                "An unexpected error occurred while processing the request.",
                "Internal failure uses a safe public description.");
            Require(!body.Contains(SensitiveText, StringComparison.Ordinal),
                "Internal error code and description are not exposed.");
        }
        else
        {
            Require(problem.GetProperty("code").GetString() == error.Code,
                "Public Application error code preserved.");
            Require(problem.GetProperty("detail").GetString() == error.Description,
                "Public Application error description preserved.");
        }
    }

    private static async Task VerifyAuthenticationAsync(
        HttpResponseMessage response,
        ErrorType type)
    {
        var expected = type == ErrorType.Unauthorized ? "challenge" : "forbid";
        Require(response.Headers.GetValues(AuthenticationHeader).Single() == expected,
            "Configured authentication handler executed.");
        Require(response.Headers.Location is null, "No login redirect in diagnostic scheme.");
        Require(response.Headers.WwwAuthenticate.Any() == (type == ErrorType.Unauthorized),
            "Authentication challenge is present only for unauthorized result.");

        if (type == ErrorType.Unauthorized)
        {
            Require(response.Headers.WwwAuthenticate.Any(value => value.Scheme == AuthenticationScheme),
                "401 contains the configured WWW-Authenticate challenge.");
        }

        var body = await response.Content.ReadAsStringAsync();
        Require(body.Length == 0, "Diagnostic authentication scheme emits no response body.");
    }

    private static async Task VerifySuccessAsync(HttpClient client)
    {
        using var created = await client.PostAsync("/diagnostics/items", null);
        Require((int)created.StatusCode == 201, "Creation selects 201 explicitly.");
        Require(created.Headers.Location?.OriginalString == $"/diagnostics/items/{ItemId:D}",
            "201 includes the created resource Location.");
        using (var document = JsonDocument.Parse(await created.Content.ReadAsStringAsync()))
        {
            Require(document.RootElement.GetProperty("id").GetGuid() == ItemId,
                "Creation response contains the identifier contract.");
            Require(!document.RootElement.TryGetProperty("isSuccess", out _),
                "Application Result wrapper is not serialized.");
        }

        using var retrieved = await client.GetAsync(created.Headers.Location!);
        Require((int)retrieved.StatusCode == 200, "Created resource is retrievable through Location.");
        using (var document = JsonDocument.Parse(await retrieved.Content.ReadAsStringAsync()))
        {
            Require(document.RootElement.GetProperty("unitPrice").GetString() == "12.3456" &&
                document.RootElement.GetProperty("subtotal").GetString() == "24.6912",
                "Success response preserves monetary JSON strings.");
        }

        using var updated = await client.PutAsync($"/diagnostics/items/{ItemId:D}/quantity", null);
        Require((int)updated.StatusCode == 204, "Mutation selects 204 explicitly.");
        Require((await updated.Content.ReadAsByteArrayAsync()).Length == 0,
            "204 response contains no body.");
    }

    private static async Task VerifyOpenApiAsync(HttpClient client)
    {
        using var document = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));
        var paths = document.RootElement.GetProperty("paths");
        var failures = paths.GetProperty("/diagnostics/failures/{kind}/{classification}")
            .GetProperty("get").GetProperty("responses");

        foreach (var status in new[] { "400", "404", "409", "500" })
        {
            Require(failures.GetProperty(status).GetProperty("content")
                .TryGetProperty("application/problem+json", out _),
                $"OpenAPI documents {status} Problem Details.");
        }

        foreach (var status in new[] { "401", "403" })
        {
            var response = failures.GetProperty(status);
            Require(!response.TryGetProperty("content", out var content) ||
                !content.EnumerateObject().Any(),
                $"OpenAPI documents {status} without promising a response body.");
        }

        Require(paths.GetProperty("/diagnostics/items").GetProperty("post")
            .GetProperty("responses").GetProperty("201").GetProperty("content")
            .TryGetProperty("application/json", out _), "OpenAPI documents creation response.");
        Require(paths.GetProperty("/diagnostics/items/{itemId}").GetProperty("get")
            .GetProperty("responses").GetProperty("200").GetProperty("content")
            .TryGetProperty("application/json", out _), "OpenAPI documents retrieval response.");
        var noContent = paths.GetProperty("/diagnostics/items/{itemId}/quantity")
            .GetProperty("put").GetProperty("responses").GetProperty("204");
        Require(!noContent.TryGetProperty("content", out var noContentBody) ||
            !noContentBody.EnumerateObject().Any(), "OpenAPI documents bodyless 204 response.");
    }

    private static void Throws<TException>(Action action, string description)
        where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException)
        {
            Console.WriteLine($"[PASS] {description}");
            return;
        }

        throw new InvalidOperationException($"Validation failed: {description}");
    }

    private static void Require(bool condition, string description)
    {
        if (!condition)
        {
            throw new InvalidOperationException($"Validation failed: {description}");
        }

        Console.WriteLine($"[PASS] {description}");
    }

    public sealed class DiagnosticAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
            => Task.FromResult(AuthenticateResult.NoResult());

        protected override Task HandleChallengeAsync(AuthenticationProperties properties)
        {
            Response.StatusCode = StatusCodes.Status401Unauthorized;
            Response.Headers["WWW-Authenticate"] = "Diagnostic realm=\"result-validation\"";
            Response.Headers[AuthenticationHeader] = "challenge";
            return Task.CompletedTask;
        }

        protected override Task HandleForbiddenAsync(AuthenticationProperties properties)
        {
            Response.StatusCode = StatusCodes.Status403Forbidden;
            Response.Headers[AuthenticationHeader] = "forbid";
            return Task.CompletedTask;
        }
    }
}
