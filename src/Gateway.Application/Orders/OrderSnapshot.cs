using Gateway.Domain.Orders;

namespace Gateway.Application.Orders;

public sealed record OrderItemSnapshot(
    long Id,
    byte LineNumber,
    string ProductCode,
    int Quantity,
    decimal UnitPrice);

public sealed record OrderSummary(
    long Id,
    ExternalOrderId ExternalId,
    string CustomerName,
    DateTimeOffset OrderDate,
    decimal TotalAmount,
    DateTimeOffset ImportedAt);

public sealed class OrderSnapshot
{
    public OrderSnapshot(
        long id,
        ExternalOrderId externalId,
        string customerName,
        DateTimeOffset orderDate,
        decimal totalAmount,
        DateTimeOffset importedAt,
        IEnumerable<OrderItemSnapshot> items)
    {
        ArgumentNullException.ThrowIfNull(externalId);
        ArgumentNullException.ThrowIfNull(customerName);
        ArgumentNullException.ThrowIfNull(items);

        Id = id;
        ExternalId = externalId;
        CustomerName = customerName;
        OrderDate = orderDate;
        TotalAmount = totalAmount;
        ImportedAt = importedAt;
        Items = Array.AsReadOnly(items.ToArray());
    }

    public long Id { get; }

    public ExternalOrderId ExternalId { get; }

    public string CustomerName { get; }

    public DateTimeOffset OrderDate { get; }

    public decimal TotalAmount { get; }

    public DateTimeOffset ImportedAt { get; }

    public IReadOnlyList<OrderItemSnapshot> Items { get; }
}
