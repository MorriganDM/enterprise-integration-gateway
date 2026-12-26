namespace Gateway.Domain.Orders;

public sealed class ValidatedOrder
{
    private const int MaximumLineCount = 100;

    private ValidatedOrder(
        ExternalOrderId externalId,
        string customerName,
        DateTimeOffset orderDate,
        decimal totalAmount,
        IReadOnlyList<ValidatedOrderItem> items)
    {
        ExternalId = externalId;
        CustomerName = customerName;
        OrderDate = orderDate;
        TotalAmount = totalAmount;
        Items = items;
    }

    public ExternalOrderId ExternalId { get; }

    public string CustomerName { get; }

    public DateTimeOffset OrderDate { get; }

    public decimal TotalAmount { get; }

    public IReadOnlyList<ValidatedOrderItem> Items { get; }

    public static ValidatedOrder Create(
        ExternalOrderId externalId,
        string? customerName,
        DateTimeOffset orderDate,
        decimal totalAmount,
        IEnumerable<ValidatedOrderItem>? items)
    {
        ArgumentNullException.ThrowIfNull(externalId);

        if (string.IsNullOrWhiteSpace(customerName) || customerName.Length > 200)
        {
            throw new OrderValidationException(
                OrderValidationCode.InvalidCustomerName,
                "Customer name must contain non-whitespace content and fit 200 UTF-16 code units.",
                nameof(customerName));
        }

        if (orderDate.Offset != TimeSpan.Zero ||
            orderDate.Ticks % TimeSpan.TicksPerMillisecond != 0)
        {
            throw new OrderValidationException(
                OrderValidationCode.InvalidOrderDate,
                "Order date must have a zero UTC offset and millisecond precision.",
                nameof(orderDate));
        }

        var normalizedTotalAmount = OrderMoneyRules.Normalize(
            totalAmount,
            OrderValidationCode.InvalidTotalAmount,
            nameof(totalAmount));

        if (items is null)
        {
            throw new OrderValidationException(
                OrderValidationCode.MissingItems,
                "An order must contain between 1 and 100 items.",
                nameof(items));
        }

        var validatedItems = new List<ValidatedOrderItem>();
        var calculatedTotal = 0m;

        foreach (var item in items)
        {
            if (validatedItems.Count == MaximumLineCount)
            {
                throw new OrderValidationException(
                    OrderValidationCode.InvalidLineNumber,
                    "An order cannot contain more than 100 items.",
                    nameof(items));
            }

            if (item is null || item.LineNumber != validatedItems.Count + 1)
            {
                throw new OrderValidationException(
                    OrderValidationCode.InvalidLineNumber,
                    "Order item line numbers must be contiguous and start at 1.",
                    nameof(items));
            }

            try
            {
                calculatedTotal = checked(
                    calculatedTotal + checked(item.UnitPrice * item.Quantity));
            }
            catch (OverflowException)
            {
                throw new OrderValidationException(
                    OrderValidationCode.MonetaryOverflow,
                    "The calculated order total exceeds the supported decimal range.",
                    nameof(items));
            }

            if (calculatedTotal > OrderMoneyRules.MaximumAmount)
            {
                throw new OrderValidationException(
                    OrderValidationCode.MonetaryOverflow,
                    "The calculated order total does not fit DECIMAL(19,4).",
                    nameof(items));
            }

            validatedItems.Add(item);
        }

        if (validatedItems.Count == 0)
        {
            throw new OrderValidationException(
                OrderValidationCode.MissingItems,
                "An order must contain between 1 and 100 items.",
                nameof(items));
        }

        if (calculatedTotal != normalizedTotalAmount)
        {
            throw new OrderValidationException(
                OrderValidationCode.TotalAmountMismatch,
                "Order total must equal the sum of its item quantities and unit prices.",
                nameof(totalAmount));
        }

        return new ValidatedOrder(
            externalId,
            customerName,
            orderDate,
            normalizedTotalAmount,
            Array.AsReadOnly(validatedItems.ToArray()));
    }
}
