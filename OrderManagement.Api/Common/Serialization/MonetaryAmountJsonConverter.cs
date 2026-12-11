using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace OrderManagement.Api.Common.Serialization;

public sealed class MonetaryAmountJsonConverter : JsonConverter<decimal>
{
    // The wire representation supports decimal(19,4), with optional
    // trailing fractional zeros and no exponent or grouping separators.
    internal const string Pattern =
        @"^-?(0|[1-9][0-9]{0,14})(\.[0-9]{1,4}0*)?$";

    private const int Scale = 4;
    private const decimal MaximumMagnitude = 999_999_999_999_999.9999m;

    private static readonly Regex AmountPattern = new(
        Pattern[..^1] + @"\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    public override decimal Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException(
                "A monetary amount must be a JSON string.");
        }

        var text = reader.GetString();

        if (text is null || !AmountPattern.IsMatch(text))
        {
            throw new JsonException(
                "A monetary amount must use invariant decimal notation " +
                "with at most 15 integer digits and four significant fractional digits.");
        }

        // Remove only redundant fractional zeros before parsing. This
        // guarantees no rounding, even for an input with many trailing zeros.
        if (text.Contains('.'))
        {
            text = text.TrimEnd('0').TrimEnd('.');
        }

        if (!decimal.TryParse(
                text,
                NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out var amount))
        {
            throw new JsonException("The monetary amount cannot be represented exactly.");
        }

        return amount;
    }

    public override void Write(
        Utf8JsonWriter writer,
        decimal value,
        JsonSerializerOptions options)
    {
        if (value < -MaximumMagnitude ||
            value > MaximumMagnitude ||
            decimal.Round(value, Scale, MidpointRounding.ToEven) != value)
        {
            throw new JsonException(
                "The monetary amount cannot be serialized without loss of precision.");
        }

        writer.WriteStringValue(
            value.ToString("F4", CultureInfo.InvariantCulture));
    }
}
