using Gateway.Application;
using Gateway.Application.Abstractions;
using Gateway.Application.Orders;
using Gateway.Domain.Orders;
using Xunit;

namespace Gateway.UnitTests;

public sealed class OrderApplicationServiceTests
{
    private static readonly ExternalOrderId RequestedId = ExternalOrderId.Create("SO-1001");

    [Fact]
    public async Task Import_returns_persisted_snapshot_without_calling_erp_when_order_exists()
    {
        var snapshot = CreateSnapshot();
        var repository = new FakeOrderRepository { ExistingByExternalId = snapshot };
        var legacy = new FakeLegacyOrderReader();
        var service = new OrderApplicationService(repository, legacy);

        var result = await service.ImportAsync(RequestedId, CancellationToken.None);

        Assert.Equal(StoreOrderStatus.AlreadyExists, result.Status);
        Assert.Same(snapshot, result.Snapshot);
        Assert.Equal(0, legacy.CallCount);
        Assert.Equal(0, repository.StoreCallCount);
    }

    [Fact]
    public async Task Import_maps_source_order_to_one_based_lines_before_persistence()
    {
        var source = CreateUpstreamOrder();
        var repository = new FakeOrderRepository();
        var service = new OrderApplicationService(
            repository,
            new FakeLegacyOrderReader { Result = source });

        await service.ImportAsync(RequestedId, CancellationToken.None);

        Assert.Equal(1, repository.StoreCallCount);
        Assert.Equal(new byte[] { 1, 2 }, repository.StoredOrder!.Items.Select(item => item.LineNumber));
        Assert.Equal(new[] { "PROD-01", "PROD-02" }, repository.StoredOrder.Items.Select(item => item.ProductCode));
        Assert.Equal(125.50m, repository.StoredOrder.TotalAmount);
    }

    [Fact]
    public async Task Import_returns_created_result_from_repository()
    {
        var snapshot = CreateSnapshot();
        var repository = new FakeOrderRepository
        {
            StoreResult = StoreOrderResult.Created(snapshot)
        };
        var service = new OrderApplicationService(
            repository,
            new FakeLegacyOrderReader { Result = CreateUpstreamOrder() });

        var result = await service.ImportAsync(RequestedId, CancellationToken.None);

        Assert.Equal(StoreOrderStatus.Created, result.Status);
        Assert.Same(snapshot, result.Snapshot);
    }

    [Fact]
    public async Task Import_propagates_legacy_not_found_without_store()
    {
        var repository = new FakeOrderRepository();
        var service = new OrderApplicationService(repository, new FakeLegacyOrderReader());

        await Assert.ThrowsAsync<LegacyOrderNotFoundException>(() =>
            service.ImportAsync(RequestedId, CancellationToken.None));

        Assert.Equal(0, repository.StoreCallCount);
    }

    [Theory]
    [MemberData(nameof(InvalidUpstreamOrders))]
    public async Task Import_rejects_invalid_upstream_data_before_store(UpstreamOrder upstreamOrder)
    {
        var repository = new FakeOrderRepository();
        var service = new OrderApplicationService(
            repository,
            new FakeLegacyOrderReader { Result = upstreamOrder });

        var exception = await Assert.ThrowsAsync<LegacyOrderReadException>(() =>
            service.ImportAsync(RequestedId, CancellationToken.None));

        Assert.Equal(LegacyOrderFailureKind.InvalidResponse, exception.Kind);
        Assert.Equal(0, repository.StoreCallCount);
    }

    public static IEnumerable<object[]> InvalidUpstreamOrders()
    {
        var valid = CreateUpstreamOrder();
        yield return new object[]
        {
            valid with { ExternalId = "SO-1002" }
        };
        yield return new object[]
        {
            valid with { CustomerName = null }
        };
        yield return new object[]
        {
            valid with { Items = null }
        };
        yield return new object[]
        {
            valid with { Items = new UpstreamOrderItem?[] { null } }
        };
        yield return new object[]
        {
            valid with
            {
                Items = new UpstreamOrderItem?[]
                {
                    new("PROD-01", 1, 10.00001m)
                },
                TotalAmount = 10m
            }
        };
    }

    [Fact]
    public async Task Import_passes_cancellation_to_first_repository_lookup()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var repository = new FakeOrderRepository { ThrowOnLookupCancellation = true };
        var legacy = new FakeLegacyOrderReader { Result = CreateUpstreamOrder() };
        var service = new OrderApplicationService(repository, legacy);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.ImportAsync(RequestedId, cancellation.Token));

        Assert.Equal(0, legacy.CallCount);
        Assert.Equal(0, repository.StoreCallCount);
    }

    private static UpstreamOrder CreateUpstreamOrder() =>
        new(
            "SO-1001",
            "Example Retail Ltd",
            new DateTimeOffset(2026, 12, 23, 14, 0, 0, TimeSpan.Zero),
            125.50m,
            new UpstreamOrderItem?[]
            {
                new("PROD-01", 2, 30.25m),
                new("PROD-02", 1, 65m)
            });

    private static OrderSnapshot CreateSnapshot() =>
        new(
            12,
            RequestedId,
            "Example Retail Ltd",
            new DateTimeOffset(2026, 12, 23, 14, 0, 0, TimeSpan.Zero),
            125.50m,
            new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero),
            [
                new OrderItemSnapshot(1, 1, "PROD-01", 2, 30.25m),
                new OrderItemSnapshot(2, 2, "PROD-02", 1, 65m)
            ]);

    private sealed class FakeLegacyOrderReader : ILegacyOrderReader
    {
        public UpstreamOrder? Result { get; init; }

        public int CallCount { get; private set; }

        public Task<UpstreamOrder?> GetByExternalIdAsync(
            ExternalOrderId id,
            CancellationToken cancellationToken)
        {
            CallCount++;
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(Result);
        }
    }

    private sealed class FakeOrderRepository : IOrderRepository
    {
        public OrderSnapshot? ExistingByExternalId { get; init; }

        public StoreOrderResult? StoreResult { get; init; }

        public bool ThrowOnLookupCancellation { get; init; }

        public int StoreCallCount { get; private set; }

        public ValidatedOrder? StoredOrder { get; private set; }

        public Task<OrderSnapshot?> FindByExternalIdAsync(
            ExternalOrderId id,
            CancellationToken cancellationToken)
        {
            if (ThrowOnLookupCancellation)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            return Task.FromResult(ExistingByExternalId);
        }

        public Task<OrderSnapshot?> GetByIdAsync(long id, CancellationToken cancellationToken) =>
            Task.FromResult<OrderSnapshot?>(null);

        public Task<OrderPage> ListAsync(OrderListQuery query, CancellationToken cancellationToken) =>
            Task.FromResult(new OrderPage(query, [], 0));

        public Task<StoreOrderResult> StoreIfAbsentAsync(
            ValidatedOrder order,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            StoreCallCount++;
            StoredOrder = order;
            return Task.FromResult(StoreResult ?? StoreOrderResult.Created(CreateSnapshot()));
        }
    }
}
