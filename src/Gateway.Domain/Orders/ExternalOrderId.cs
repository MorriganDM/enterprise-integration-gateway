using System.Diagnostics.CodeAnalysis;

namespace Gateway.Domain.Orders;

public sealed record ExternalOrderId : IComparable<ExternalOrderId>
{
    public const int MaximumLength = 50;

    private ExternalOrderId(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static bool TryCreate(
        string? value,
        [NotNullWhen(true)] out ExternalOrderId? externalOrderId)
    {
        externalOrderId = null;
        var candidate = value?.Trim();

        if (string.IsNullOrEmpty(candidate) || candidate.Length > MaximumLength)
        {
            return false;
        }

        foreach (var character in candidate)
        {
            var isAsciiLetter =
                character is >= 'A' and <= 'Z' or >= 'a' and <= 'z';
            var isAsciiDigit = character is >= '0' and <= '9';

            if (!isAsciiLetter && !isAsciiDigit && character != '-')
            {
                return false;
            }
        }

        externalOrderId = new ExternalOrderId(candidate.ToUpperInvariant());
        return true;
    }

    public static ExternalOrderId Create(string? value)
    {
        if (!TryCreate(value, out var externalOrderId))
        {
            throw new ArgumentException(
                "External order ID must contain 1 to 50 ASCII letters, digits, or hyphens.",
                nameof(value));
        }

        return externalOrderId;
    }

    public int CompareTo(ExternalOrderId? other) =>
        other is null ? 1 : StringComparer.Ordinal.Compare(Value, other.Value);

    public override string ToString() => Value;
}
