using System.Net;
using Gateway.Domain.Orders;
using Gateway.Infrastructure.LegacySoap;
using Xunit;

namespace Gateway.IntegrationTests;

public sealed class RequiresLegacyEndpointAttribute : FactAttribute
{
    public RequiresLegacyEndpointAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("EIG_LEGACY_ENDPOINT")))
        {
            Skip = "Set EIG_LEGACY_ENDPOINT to a running, approved loopback WCF service.";
        }
    }
}

public sealed class LiveLegacySoapTests
{
    [RequiresLegacyEndpoint]
    public async Task Real_wcf_returns_SO_1001_with_the_approved_values_and_item_order()
    {
        var endpoint = GetEndpoint();
        using var client = CreateClient(endpoint);
        var reader = CreateReader(client, endpoint);

        var order = await reader.GetByExternalIdAsync(
            ExternalOrderId.Create("SO-1001"),
            CancellationToken.None);

        Assert.NotNull(order);
        Assert.Equal("SO-1001", order.ExternalId);
        Assert.Equal("Example Retail Ltd", order.CustomerName);
        Assert.Equal(new DateTimeOffset(2026, 12, 23, 14, 0, 0, TimeSpan.Zero), order.OrderDate);
        Assert.Equal(125.50m, order.TotalAmount);
        Assert.Equal(new[] { "PROD-01", "PROD-02" }, order.Items!.Select(item => item!.ProductCode));
    }

    [RequiresLegacyEndpoint]
    public async Task Real_wcf_returns_null_for_the_declared_SO_9999_fault()
    {
        var endpoint = GetEndpoint();
        using var client = CreateClient(endpoint);
        var reader = CreateReader(client, endpoint);

        var order = await reader.GetByExternalIdAsync(
            ExternalOrderId.Create("SO-9999"),
            CancellationToken.None);

        Assert.Null(order);
    }

    private static HttpClient CreateClient(Uri endpoint)
    {
        var client = new HttpClient(LegacySoapHttpMessageHandlerFactory.Create(endpoint));
        client.Timeout = Timeout.InfiniteTimeSpan;
        return client;
    }

    private static Uri GetEndpoint() =>
        new(Environment.GetEnvironmentVariable("EIG_LEGACY_ENDPOINT")!, UriKind.Absolute);

    private static LegacySoapOrderReader CreateReader(HttpClient client, Uri endpoint) =>
        new(client, new LegacySoapOptions(endpoint, TimeSpan.FromSeconds(10)));
}
