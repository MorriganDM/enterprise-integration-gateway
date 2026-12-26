namespace Gateway.Domain.Orders;

internal static class OrderMoneyRules
{
    internal const decimal MaximumAmount = 999999999999999.9999m;
    private const int MaximumScale = 4;

    internal static decimal Normalize(
        decimal amount,
        OrderValidationCode errorCode,
        string fieldName)
    {
        if (amount < 0 || amount > MaximumAmount)
        {
            throw new OrderValidationException(
                errorCode,
                $"{fieldName} must fit a nonnegative DECIMAL(19,4) amount.",
                fieldName);
        }

        var normalized = decimal.Round(amount, MaximumScale, MidpointRounding.ToEven);
        if (normalized != amount)
        {
            throw new OrderValidationException(
                errorCode,
                $"{fieldName} cannot have nonzero precision beyond four decimal places.",
                fieldName);
        }

        return normalized;
    }
}
