using Gateway.Application;
using Gateway.Domain.Orders;

namespace Gateway.Application.Orders;

internal static class UpstreamOrderMapper
{
    public static ValidatedOrder Map(
        ExternalOrderId requestedId,
        UpstreamOrder upstreamOrder,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(upstreamOrder.ExternalId, requestedId.Value, StringComparison.Ordinal))
        {
            throw InvalidResponse("The legacy order identity did not match the requested identifier.");
        }

        if (upstreamOrder.CustomerName is null ||
            upstreamOrder.OrderDate is null ||
            upstreamOrder.TotalAmount is null ||
            upstreamOrder.Items is null)
        {
            throw InvalidResponse("The legacy order omitted one or more required values.");
        }

        if (upstreamOrder.Items.Count is < 1 or > 100)
        {
            throw InvalidResponse("The legacy order item count was outside the supported range.");
        }

        try
        {
            var items = new List<ValidatedOrderItem>(upstreamOrder.Items.Count);
            for (var index = 0; index < upstreamOrder.Items.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var item = upstreamOrder.Items[index];
                if (item?.ProductCode is null || item.Quantity is null || item.UnitPrice is null)
                {
                    throw InvalidResponse("The legacy order contained an incomplete item.");
                }

                items.Add(ValidatedOrderItem.Create(
                    index + 1,
                    item.ProductCode,
                    item.Quantity.Value,
                    item.UnitPrice.Value));
            }

            return ValidatedOrder.Create(
                requestedId,
                upstreamOrder.CustomerName,
                upstreamOrder.OrderDate.Value,
                upstreamOrder.TotalAmount.Value,
                items);
        }
        catch (OrderValidationException exception)
        {
            throw new LegacyOrderReadException(
                LegacyOrderFailureKind.InvalidResponse,
                "The legacy order did not satisfy the approved order rules.",
                exception);
        }
    }

    private static LegacyOrderReadException InvalidResponse(string message) =>
        new(LegacyOrderFailureKind.InvalidResponse, message);
}
