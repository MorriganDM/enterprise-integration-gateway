using System.Globalization;
using Gateway.Api.Contracts;
using Gateway.Api.Errors;
using Gateway.Application.Abstractions;
using Gateway.Application.Orders;
using Gateway.Domain.Orders;
using Microsoft.Extensions.DependencyInjection;

namespace Gateway.Api.Endpoints;

public static class GatewayEndpoints
{
    public static IEndpointRouteBuilder MapGatewayEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/orders/import/{externalId}", ImportOrderAsync)
            .WithName("ImportOrder")
            .WithSummary("Import an order from the legacy ERP or return its persisted snapshot.");
        endpoints.MapGet("/api/orders", (Delegate)ListOrdersAsync)
            .WithName("ListOrders")
            .WithSummary("List imported order summaries in stable newest-first order.");
        endpoints.MapGet("/api/orders/{id}", GetOrderAsync)
            .WithName("GetOrder")
            .WithSummary("Get an imported order and its items by internal ID.");
        endpoints.MapGet("/health", (Delegate)(() => Results.Ok(new LivenessResponse("ok"))))
            .WithName("Health")
            .WithSummary("Report process liveness without probing external dependencies.");
        return endpoints;
    }

    private static async Task<IResult> ImportOrderAsync(string externalId, HttpContext context)
    {
        if (!ExternalOrderId.TryCreate(externalId, out var canonicalId))
        {
            return GatewayProblemDetails.Result(
                context,
                StatusCodes.Status400BadRequest,
                "invalid_request",
                "Invalid external order identifier",
                "The external identifier must contain 1 to 50 ASCII letters, digits, or hyphens.");
        }

        if (!HasRepository(context.RequestServices))
        {
            return DatabaseUnavailable(context);
        }

        var service = context.RequestServices.GetRequiredService<OrderApplicationService>();
        var result = await service.ImportAsync(canonicalId!, context.RequestAborted);
        var response = ToDetail(result.Snapshot);

        return result.Status switch
        {
            StoreOrderStatus.Created => Results.Created($"/api/orders/{result.Snapshot.Id}", response),
            StoreOrderStatus.AlreadyExists => Results.Ok(response),
            _ => throw new InvalidOperationException("Unsupported persistence result.")
        };
    }

    private static async Task<IResult> ListOrdersAsync(HttpContext context)
    {
        if (!TryReadPage(context, "page", OrderListQuery.DefaultPage, out var page) ||
            !TryReadPage(context, "pageSize", OrderListQuery.DefaultPageSize, out var pageSize) ||
            pageSize > OrderListQuery.MaximumPageSize)
        {
            return InvalidRequest(context, "Page must be a positive integer and pageSize must be between 1 and 100.");
        }

        if (!HasRepository(context.RequestServices))
        {
            return DatabaseUnavailable(context);
        }

        var query = OrderListQuery.Create(page, pageSize);
        var result = await context.RequestServices
            .GetRequiredService<OrderApplicationService>()
            .ListAsync(query, context.RequestAborted);

        var response = new OrderListResponse(
            result.Items.Select(ToSummary).ToArray(),
            result.Page,
            result.PageSize,
            result.TotalCount);
        return Results.Ok(response);
    }

    private static async Task<IResult> GetOrderAsync(string id, HttpContext context)
    {
        if (!TryParseInternalId(id, out var internalId))
        {
            return InvalidRequest(context, "The internal order identifier must be a positive Int64 value.");
        }

        if (!HasRepository(context.RequestServices))
        {
            return DatabaseUnavailable(context);
        }

        var snapshot = await context.RequestServices
            .GetRequiredService<OrderApplicationService>()
            .GetByIdAsync(internalId, context.RequestAborted);
        return snapshot is null
            ? GatewayProblemDetails.Result(
                context,
                StatusCodes.Status404NotFound,
                "order_not_found",
                "Order not found",
                "No imported order exists with the requested identifier.")
            : Results.Ok(ToDetail(snapshot));
    }

    private static bool HasRepository(IServiceProvider serviceProvider) =>
        serviceProvider.GetRequiredService<IServiceProviderIsService>()
            .IsService(typeof(IOrderRepository));

    private static IResult DatabaseUnavailable(HttpContext context) =>
        GatewayProblemDetails.Result(
            context,
            StatusCodes.Status503ServiceUnavailable,
            "database_unavailable",
            "Database unavailable",
            "The order persistence service is not configured or is temporarily unavailable.");

    private static IResult InvalidRequest(HttpContext context, string detail) =>
        GatewayProblemDetails.Result(
            context,
            StatusCodes.Status400BadRequest,
            "invalid_request",
            "Invalid request",
            detail);

    private static bool TryReadPage(HttpContext context, string name, int defaultValue, out int value)
    {
        value = defaultValue;
        if (!context.Request.Query.TryGetValue(name, out var raw))
        {
            return true;
        }

        if (raw.Count != 1 || !TryParsePositiveInt(raw[0], out value))
        {
            return false;
        }

        return true;
    }

    private static bool TryParseInternalId(string value, out long id)
    {
        id = 0;
        if (value.Length == 0 || value.Any(character => character is < '0' or > '9'))
        {
            return false;
        }

        return long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out id) && id > 0;
    }

    private static bool TryParsePositiveInt(string? value, out int result)
    {
        result = 0;
        if (string.IsNullOrEmpty(value) || value.Any(character => character is < '0' or > '9'))
        {
            return false;
        }

        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out result) && result > 0;
    }

    private static OrderDetailResponse ToDetail(OrderSnapshot snapshot) =>
        new(
            snapshot.Id,
            snapshot.ExternalId.Value,
            snapshot.CustomerName,
            snapshot.OrderDate,
            snapshot.TotalAmount,
            snapshot.ImportedAt,
            snapshot.Items
                .OrderBy(item => item.LineNumber)
                .Select(item => new OrderItemResponse(item.Id, item.ProductCode, item.Quantity, item.UnitPrice))
                .ToArray());

    private static OrderSummaryResponse ToSummary(OrderSummary summary) =>
        new(
            summary.Id,
            summary.ExternalId.Value,
            summary.CustomerName,
            summary.OrderDate,
            summary.TotalAmount,
            summary.ImportedAt);
}
