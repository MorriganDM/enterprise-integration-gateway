namespace Gateway.Api.Contracts;

public sealed record OrderItemResponse(
    long Id,
    string ProductCode,
    int Quantity,
    decimal UnitPrice);

public sealed record OrderDetailResponse(
    long Id,
    string ExternalId,
    string CustomerName,
    DateTimeOffset OrderDate,
    decimal TotalAmount,
    DateTimeOffset ImportedAt,
    IReadOnlyList<OrderItemResponse> Items);

public sealed record OrderSummaryResponse(
    long Id,
    string ExternalId,
    string CustomerName,
    DateTimeOffset OrderDate,
    decimal TotalAmount,
    DateTimeOffset ImportedAt);

public sealed record OrderListResponse(
    IReadOnlyList<OrderSummaryResponse> Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record LivenessResponse(string Status);
