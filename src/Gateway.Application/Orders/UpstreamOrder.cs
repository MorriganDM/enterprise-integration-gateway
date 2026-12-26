namespace Gateway.Application.Orders;

/// <summary>
/// Typed source values before application and domain validation.
/// Nullable members preserve missing values detected during SOAP deserialization.
/// The order of Items is the source line order; Application assigns one-based line numbers.
/// </summary>
public sealed record UpstreamOrder(
    string? ExternalId,
    string? CustomerName,
    DateTimeOffset? OrderDate,
    decimal? TotalAmount,
    IReadOnlyList<UpstreamOrderItem?>? Items);

public sealed record UpstreamOrderItem(
    string? ProductCode,
    int? Quantity,
    decimal? UnitPrice);
