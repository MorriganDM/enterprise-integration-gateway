using Gateway.Application.Orders;
using Gateway.Domain.Orders;

namespace Gateway.Application.Abstractions;

public interface ILegacyOrderReader
{
    /// <summary>
    /// Returns null only when the ERP reports its declared typed not-found fault.
    /// Other ERP failures use <see cref="Gateway.Application.LegacyOrderReadException"/>.
    /// </summary>
    Task<UpstreamOrder?> GetByExternalIdAsync(
        ExternalOrderId id,
        CancellationToken cancellationToken);
}
