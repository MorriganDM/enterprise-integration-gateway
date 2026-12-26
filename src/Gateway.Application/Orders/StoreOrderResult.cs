namespace Gateway.Application.Orders;

public enum StoreOrderStatus
{
    Created,
    AlreadyExists
}

public sealed class StoreOrderResult
{
    private StoreOrderResult(StoreOrderStatus status, OrderSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        Status = status;
        Snapshot = snapshot;
    }

    public StoreOrderStatus Status { get; }

    public OrderSnapshot Snapshot { get; }

    public static StoreOrderResult Created(OrderSnapshot snapshot) =>
        new(StoreOrderStatus.Created, snapshot);

    public static StoreOrderResult AlreadyExists(OrderSnapshot snapshot) =>
        new(StoreOrderStatus.AlreadyExists, snapshot);
}
