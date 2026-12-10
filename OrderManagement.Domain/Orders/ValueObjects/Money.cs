using OrderManagement.Domain.Common;
using System.Globalization;

namespace OrderManagement.Domain.Orders.ValueObjects;

public sealed class Money : ValueObject
{
    public const int Precision = 19;
    public const int Scale = 4;

    public const decimal MaxAmount = 999_999_999_999_999.9999m;

    public decimal Amount { get; }
    public string Currency { get; }

    public Money(decimal amount, string currency)
    {
        if (amount < 0m || amount > MaxAmount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(amount),
                amount,
                "Monetary amount is outside the supported range.");
        }

        if (!HasSupportedScale(amount))
        {
            throw new ArgumentException(
                $"Monetary amount cannot contain more than " +
                $"{Scale} significant fractional digits.",
                nameof(amount));
        }

        Amount = RoundAmount(amount);
        Currency = NormalizeCurrency(currency);
    }

    public static Money Zero(string currency)
        => new(0m, currency);

    public static bool IsValidAmount(decimal amount)
        => amount >= 0m &&
            amount <= MaxAmount &&
            HasSupportedScale(amount);

    public Money Add(Money other)
    {
        ArgumentNullException.ThrowIfNull(other);

        EnsureSameCurrency(other);

        return CreateArithmeticResult(Amount + other.Amount);
    }

    public Money Subtract(Money other)
    {
        ArgumentNullException.ThrowIfNull(other);

        EnsureSameCurrency(other);

        if (other.Amount > Amount)
        {
            throw new InvalidOperationException(
                "Subtraction cannot result in a negative monetary amount.");
        }

        return CreateArithmeticResult(Amount - other.Amount);
    }

    public Money Multiply(decimal multiplier)
    {
        if (multiplier < 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(multiplier),
                multiplier,
                "Multiplier cannot be negative.");
        }

        return CreateArithmeticResult(Amount * multiplier);
    }

    public Money Divide(decimal divisor)
    {
        if (divisor <= 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(divisor),
                divisor,
                "Divisor must be greater than zero.");
        }

        return CreateArithmeticResult(Amount / divisor);
    }

    private Money CreateArithmeticResult(decimal amount)
    {
        if (amount > MaxAmount)
        {
            throw new OverflowException(
                "The resulting monetary amount exceeds the supported range.");
        }

        return new Money(RoundAmount(amount), Currency);
    }

    private static decimal RoundAmount(decimal amount)
        => decimal.Round(
            amount,
            Scale,
            MidpointRounding.ToEven);

    private static bool HasSupportedScale(decimal amount)
        => amount == RoundAmount(amount);

    private void EnsureSameCurrency(Money other)
    {
        if (!string.Equals(
                Currency,
                other.Currency,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Arithmetic operations require matching currencies.");
        }
    }

    public static bool IsValidCurrency(string? currency)
    {
        if (string.IsNullOrWhiteSpace(currency))
        {
            return false;
        }

        var normalized = currency.Trim().ToUpperInvariant();

        return IsValidNormalizedCurrency(normalized);
    }

    private static string NormalizeCurrency(string currency)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(currency);

        var normalized = currency.Trim().ToUpperInvariant();

        if (!IsValidNormalizedCurrency(normalized))
        {
            throw new ArgumentException(
                "Currency must be represented by a three-letter code.",
                nameof(currency));
        }

        return normalized;
    }

    private static bool IsValidNormalizedCurrency(string currency)
        => currency.Length == 3 &&
            currency.All(character => character is >= 'A' and <= 'Z');

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Amount;
        yield return Currency;
    }

    public override string ToString()
        => $"{Amount.ToString(CultureInfo.InvariantCulture)} {Currency}";

    public static Money operator +(Money left, Money right)
    {
        ArgumentNullException.ThrowIfNull(left);

        return left.Add(right);
    }

    public static Money operator -(Money left, Money right)
    {
        ArgumentNullException.ThrowIfNull(left);

        return left.Subtract(right);
    }

    public static Money operator *(Money money, decimal multiplier)
    {
        ArgumentNullException.ThrowIfNull(money);

        return money.Multiply(multiplier);
    }

    public static Money operator *(decimal multiplier, Money money)
        => money * multiplier;

    public static Money operator /(Money money, decimal divisor)
    {
        ArgumentNullException.ThrowIfNull(money);

        return money.Divide(divisor);
    }
}
