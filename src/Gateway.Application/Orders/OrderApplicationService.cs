using Gateway.Application.Abstractions;
using Gateway.Domain.Orders;

namespace Gateway.Application.Orders;

public sealed class OrderApplicationService(
    IOrderRepository orderRepository,
    ILegacyOrderReader legacyOrderReader)
{
    public async Task<StoreOrderResult> ImportAsync(
        ExternalOrderId externalId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(externalId);

        var existing = await orderRepository.FindByExternalIdAsync(externalId, cancellationToken);
        if (existing is not null)
        {
            return StoreOrderResult.AlreadyExists(existing);
        }

        var upstreamOrder = await legacyOrderReader.GetByExternalIdAsync(externalId, cancellationToken);
        if (upstreamOrder is null)
        {
            throw new LegacyOrderNotFoundException();
        }

        var order = UpstreamOrderMapper.Map(externalId, upstreamOrder, cancellationToken);
        return await orderRepository.StoreIfAbsentAsync(order, cancellationToken);
    }

    public Task<OrderSnapshot?> GetByIdAsync(long id, CancellationToken cancellationToken)
    {
        if (id <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(id));
        }

        return orderRepository.GetByIdAsync(id, cancellationToken);
    }

    public Task<OrderPage> ListAsync(
        OrderListQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return orderRepository.ListAsync(query, cancellationToken);
    }
}
