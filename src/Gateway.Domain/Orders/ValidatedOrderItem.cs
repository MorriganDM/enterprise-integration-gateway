namespace Gateway.Domain.Orders;

public sealed class ValidatedOrderItem
{
    private ValidatedOrderItem(
        byte lineNumber,
        string productCode,
        int quantity,
        decimal unitPrice)
    {
        LineNumber = lineNumber;
        ProductCode = productCode;
        Quantity = quantity;
        UnitPrice = unitPrice;
    }

    public byte LineNumber { get; }

    public string ProductCode { get; }

    public int Quantity { get; }

    public decimal UnitPrice { get; }

    public static ValidatedOrderItem Create(
        int lineNumber,
        string? productCode,
        int quantity,
        decimal unitPrice)
    {
        if (lineNumber is < 1 or > 100)
        {
            throw new OrderValidationException(
                OrderValidationCode.InvalidLineNumber,
                "Line number must be between 1 and 100.",
                nameof(lineNumber));
        }

        if (string.IsNullOrWhiteSpace(productCode) || productCode.Length > 50)
        {
            throw new OrderValidationException(
                OrderValidationCode.InvalidProductCode,
                "Product code must contain non-whitespace content and fit 50 UTF-16 code units.",
                nameof(productCode));
        }

        if (quantity <= 0)
        {
            throw new OrderValidationException(
                OrderValidationCode.InvalidQuantity,
                "Quantity must be a positive integer.",
                nameof(quantity));
        }

        var normalizedUnitPrice = OrderMoneyRules.Normalize(
            unitPrice,
            OrderValidationCode.InvalidUnitPrice,
            nameof(unitPrice));

        return new ValidatedOrderItem(
            (byte)lineNumber,
            productCode,
            quantity,
            normalizedUnitPrice);
    }
}
