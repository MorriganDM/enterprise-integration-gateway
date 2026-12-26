using Gateway.Application.Orders;
using Gateway.Domain.Orders;

namespace Gateway.Application.Abstractions;

public interface IOrderRepository
{
    /// <summary>Returns the persisted snapshot for the canonical external ID, or null when absent.</summary>
    Task<OrderSnapshot?> FindByExternalIdAsync(
        ExternalOrderId id,
        CancellationToken cancellationToken);

    /// <summary>Returns the persisted snapshot for an internal ID, or null when absent.</summary>
    Task<OrderSnapshot?> GetByIdAsync(
        long id,
        CancellationToken cancellationToken);

    /// <summary>
    /// Returns one page ordered by ImportedAt descending and then ID descending.
    /// A page beyond the end is successful and contains no items.
    /// </summary>
    Task<OrderPage> ListAsync(
        OrderListQuery query,
        CancellationToken cancellationToken);

    /// <summary>
    /// Stores the order and all its items atomically when the external ID is absent.
    /// Created is returned only after commit is confirmed. AlreadyExists contains
    /// the complete persisted winner snapshot for an existing or competing import.
    /// </summary>
    Task<StoreOrderResult> StoreIfAbsentAsync(
        ValidatedOrder order,
        CancellationToken cancellationToken);
}
