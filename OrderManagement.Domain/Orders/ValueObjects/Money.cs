using OrderManagement.Domain.Common;
using System.Globalization;

namespace OrderManagement.Domain.Orders.ValueObjects;

public sealed class Money : ValueObject
{
    public decimal Amount { get; }

    public string Currency { get; }

    public Money(decimal amount, string currency)
    {
        if (amount < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(amount),
                amount,
                "Monetary amount cannot be negative.");
        }

        Amount = amount;
        Currency = NormalizeCurrency(currency);
    }

    public static Money Zero(string currency)
        => new(0m, currency);

    public Money Add(Money other)
    {
        ArgumentNullException.ThrowIfNull(other);

        EnsureSameCurrency(other);

        return new Money(Amount + other.Amount, Currency);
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

        return new Money(Amount - other.Amount, Currency);
    }

    public Money Multiply(decimal multiplier)
    {
        if (multiplier < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(multiplier),
                multiplier,
                "Multiplier cannot be negative.");
        }

        return new Money(Amount * multiplier, Currency);
    }

    public Money Divide(decimal divisor)
    {
        if (divisor <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(divisor),
                divisor,
                "Divisor must be greater than zero.");
        }

        return new Money(Amount / divisor, Currency);
    }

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
