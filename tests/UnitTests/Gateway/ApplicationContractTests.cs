using Gateway.Application.Orders;
using Xunit;
using Gateway.Domain.Orders;

namespace Gateway.UnitTests;

public sealed class ApplicationContractTests
{
    [Fact]
    public void Order_list_query_uses_approved_defaults_and_page_size_limit()
    {
        var query = OrderListQuery.Create();

        Assert.Equal(1, query.Page);
        Assert.Equal(20, query.PageSize);
        Assert.Equal(0, query.Offset);
        Assert.Equal(100, OrderListQuery.Create(pageSize: 100).PageSize);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public void Order_list_query_rejects_invalid_page_and_size(int page, int pageSize)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => OrderListQuery.Create(page, pageSize));
    }

    [Fact]
    public void Order_list_query_computes_offset_with_int64_arithmetic()
    {
        var query = OrderListQuery.Create(int.MaxValue, 100);

        Assert.Equal(214748364600L, query.Offset);
    }

    [Fact]
    public void Order_list_query_handles_the_largest_page_and_page_size()
    {
        var query = OrderListQuery.Create(int.MaxValue, OrderListQuery.MaximumPageSize);

        Assert.Equal(214748364600L, query.Offset);
    }

    [Fact]
    public void Order_page_copies_items_and_allows_a_valid_past_end_page()
    {
        var query = OrderListQuery.Create(page: 3, pageSize: 20);
        var items = new List<OrderSummary>();
        var page = new OrderPage(query, items, totalCount: 21);

        items.Add(new OrderSummary(
            1,
            ExternalOrderId.Create("SO-1001"),
            "Example Retail Ltd",
            new DateTimeOffset(2026, 12, 23, 14, 0, 0, TimeSpan.Zero),
            10m,
            new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero)));

        Assert.Empty(page.Items);
        Assert.Equal(3, page.Page);
        Assert.Equal(20, page.PageSize);
        Assert.Equal(21L, page.TotalCount);
    }

    [Fact]
    public void Persistence_result_pairs_status_with_persisted_snapshot()
    {
        var snapshot = CreateSnapshot();

        var created = StoreOrderResult.Created(snapshot);
        var existing = StoreOrderResult.AlreadyExists(snapshot);

        Assert.Equal(StoreOrderStatus.Created, created.Status);
        Assert.Same(snapshot, created.Snapshot);
        Assert.Equal(StoreOrderStatus.AlreadyExists, existing.Status);
        Assert.Same(snapshot, existing.Snapshot);
    }

    private static OrderSnapshot CreateSnapshot() =>
        new(
            1,
            ExternalOrderId.Create("SO-1001"),
            "Example Retail Ltd",
            new DateTimeOffset(2026, 12, 23, 14, 0, 0, TimeSpan.Zero),
            10m,
            new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero),
            [new OrderItemSnapshot(1, 1, "PROD-01", 1, 10m)]);
}
