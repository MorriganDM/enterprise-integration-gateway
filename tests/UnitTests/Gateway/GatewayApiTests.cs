using System.Net;
using System.Collections.Concurrent;
using System.Text.Json;
using Gateway.Application;
using Gateway.Api.Composition;
using Gateway.Api.Endpoints;
using Gateway.Api.Errors;
using Gateway.Application.Abstractions;
using Gateway.Application.Orders;
using Gateway.Domain.Orders;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Gateway.UnitTests;

public sealed class GatewayApiTests
{
    [Fact]
    public async Task Health_is_live_without_repository_registration()
    {
        await using var server = await CreateServer(registerRepository: false);
        var client = server.Client;

        using var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("ok", body.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Invalid_external_id_returns_400_before_repository_or_erp_access()
    {
        var repository = new FakeRepository();
        var legacy = new FakeLegacyReader();
        await using var server = await CreateServer(repository, legacy);
        var client = server.Client;

        using var response = await client.PostAsync("/api/orders/import/SO_1001", content: null);
        using var body = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_request", body.RootElement.GetProperty("code").GetString());
        Assert.Equal(0, repository.FindCallCount);
        Assert.Equal(0, legacy.CallCount);
    }

    [Fact]
    public async Task New_import_returns_201_location_and_full_order_with_utc_z_dates()
    {
        var snapshot = CreateSnapshot(42);
        var repository = new FakeRepository
        {
            StoreResult = StoreOrderResult.Created(snapshot)
        };
        var legacy = new FakeLegacyReader { Result = CreateUpstreamOrder() };
        await using var server = await CreateServer(repository, legacy);
        var client = server.Client;

        using var response = await client.PostAsync("/api/orders/import/so-1001", content: null);
        using var body = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("/api/orders/42", response.Headers.Location!.OriginalString);
        Assert.Equal("SO-1001", body.RootElement.GetProperty("externalId").GetString());
        Assert.Equal("2026-12-23T14:00:00Z", body.RootElement.GetProperty("orderDate").GetString());
        Assert.Equal("2026-12-24T12:00:00Z", body.RootElement.GetProperty("importedAt").GetString());
        Assert.Equal(2, body.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(1, repository.StoreCallCount);
    }

    [Fact]
    public async Task Existing_import_returns_200_without_calling_erp_or_writing()
    {
        var snapshot = CreateSnapshot(42);
        var repository = new FakeRepository { ExistingByExternalId = snapshot };
        var legacy = new FakeLegacyReader();
        await using var server = await CreateServer(repository, legacy);
        var client = server.Client;

        using var response = await client.PostAsync("/api/orders/import/SO-1001", content: null);
        using var body = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.Equal(42, body.RootElement.GetProperty("id").GetInt64());
        Assert.Equal("SO-1001", body.RootElement.GetProperty("externalId").GetString());
        Assert.Equal(2, body.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(0, legacy.CallCount);
        Assert.Equal(0, repository.StoreCallCount);
    }

    [Fact]
    public async Task Caller_cancellation_reaches_legacy_reader_and_stops_import()
    {
        var repository = new FakeRepository();
        var legacy = new FakeLegacyReader { WaitUntilCancelled = true };
        await using var server = await CreateServer(repository, legacy);
        using var cancellation = new CancellationTokenSource();
        var request = server.Client.PostAsync(
            "/api/orders/import/SO-1001",
            content: null,
            cancellation.Token);

        await legacy.CallStarted.Task.WaitAsync(TimeSpan.FromSeconds(3));
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        Assert.Equal(0, repository.StoreCallCount);
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("page=-1")]
    [InlineData("page=2147483648")]
    [InlineData("page=1&page=2")]
    [InlineData("pageSize=101")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=999999999999999999")]
    public async Task Invalid_pagination_returns_400(string query)
    {
        await using var server = await CreateServer(new FakeRepository(), new FakeLegacyReader());
        var client = server.Client;

        using var response = await client.GetAsync($"/api/orders?{query}");
        using var body = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_request", body.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task List_uses_defaults_and_returns_summaries_without_items()
    {
        var repository = new FakeRepository
        {
            PageFactory = query => new OrderPage(query, [CreateSummary()], totalCount: 3)
        };
        await using var server = await CreateServer(repository, new FakeLegacyReader());
        var client = server.Client;

        using var response = await client.GetAsync("/api/orders");
        using var body = await ReadJsonAsync(response);
        var root = body.RootElement;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, root.GetProperty("page").GetInt32());
        Assert.Equal(20, root.GetProperty("pageSize").GetInt32());
        Assert.Equal(3, root.GetProperty("totalCount").GetInt64());
        Assert.False(root.GetProperty("items")[0].TryGetProperty("items", out _));
        Assert.Equal(1, repository.LastQuery!.Page);
        Assert.Equal(20, repository.LastQuery.PageSize);
    }

    [Fact]
    public async Task Valid_past_end_page_returns_200_with_empty_items()
    {
        var repository = new FakeRepository
        {
            PageFactory = query => new OrderPage(query, [], totalCount: 1)
        };
        await using var server = await CreateServer(repository, new FakeLegacyReader());
        var client = server.Client;

        using var response = await client.GetAsync("/api/orders?page=5&pageSize=1");
        using var body = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(body.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal(5, body.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(1, body.RootElement.GetProperty("pageSize").GetInt32());
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("abc")]
    [InlineData("9223372036854775808")]
    public async Task Malformed_internal_id_returns_400(string id)
    {
        await using var server = await CreateServer(new FakeRepository(), new FakeLegacyReader());
        var client = server.Client;

        using var response = await client.GetAsync($"/api/orders/{id}");
        using var body = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_request", body.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Valid_absent_internal_id_returns_distinct_404_problem()
    {
        await using var server = await CreateServer(new FakeRepository(), new FakeLegacyReader());
        var client = server.Client;

        using var response = await client.GetAsync("/api/orders/42");
        using var body = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("order_not_found", body.RootElement.GetProperty("code").GetString());
        Assert.True(body.RootElement.TryGetProperty("correlationId", out _));
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task Legacy_not_found_fault_maps_to_its_distinct_404_problem()
    {
        var legacy = new FakeLegacyReader { Exception = new LegacyOrderNotFoundException() };
        await using var server = await CreateServer(new FakeRepository(), legacy);

        using var response = await server.Client.PostAsync("/api/orders/import/SO-9999", content: null);
        using var body = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("legacy_order_not_found", body.RootElement.GetProperty("code").GetString());
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task Detail_returns_items_in_ascending_line_number_order()
    {
        var snapshot = CreateSnapshot(42, reverseLines: true);
        var repository = new FakeRepository { Detail = snapshot };
        await using var server = await CreateServer(repository, new FakeLegacyReader());
        var client = server.Client;

        using var response = await client.GetAsync("/api/orders/42");
        using var body = await ReadJsonAsync(response);
        var itemCodes = body.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("productCode").GetString())
            .ToArray();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new[] { "PROD-01", "PROD-02" }, itemCodes);
    }

    [Theory]
    [InlineData(LegacyOrderFailureKind.InvalidResponse, 502, "legacy_response_invalid")]
    [InlineData(LegacyOrderFailureKind.UnexpectedFault, 502, "legacy_fault")]
    [InlineData(LegacyOrderFailureKind.Unavailable, 503, "legacy_unavailable")]
    [InlineData(LegacyOrderFailureKind.Timeout, 504, "legacy_timeout")]
    public async Task Import_maps_legacy_failures_to_approved_problem_codes(
        LegacyOrderFailureKind kind,
        int expectedStatus,
        string expectedCode)
    {
        var legacy = new FakeLegacyReader
        {
            Exception = new Gateway.Application.LegacyOrderReadException(kind, "safe test error")
        };
        await using var server = await CreateServer(new FakeRepository(), legacy);
        var client = server.Client;

        using var response = await client.PostAsync("/api/orders/import/SO-1001", content: null);
        using var body = await ReadJsonAsync(response);

        Assert.Equal((HttpStatusCode)expectedStatus, response.StatusCode);
        Assert.Equal(expectedCode, body.RootElement.GetProperty("code").GetString());
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        Assert.True(body.RootElement.TryGetProperty("correlationId", out _));
        Assert.False(body.RootElement.TryGetProperty("stackTrace", out _));
    }

    [Fact]
    public async Task Unknown_commit_maps_to_503_database_commit_uncertain()
    {
        var repository = new FakeRepository
        {
            StoreException = new Gateway.Application.OrderPersistenceException(
                Gateway.Application.OrderPersistenceFailureKind.CommitOutcomeUnknown,
                "test")
        };
        await using var server = await CreateServer(repository, new FakeLegacyReader { Result = CreateUpstreamOrder() });
        var client = server.Client;

        using var response = await client.PostAsync("/api/orders/import/SO-1001", content: null);
        using var body = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("database_commit_uncertain", body.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Unexpected_persistence_failure_maps_to_safe_internal_error()
    {
        var repository = new FakeRepository
        {
            StoreException = new Gateway.Application.OrderPersistenceException(
                Gateway.Application.OrderPersistenceFailureKind.IntegrityViolation,
                "internal persistence detail")
        };
        await using var server = await CreateServer(repository, new FakeLegacyReader { Result = CreateUpstreamOrder() });

        using var response = await server.Client.PostAsync("/api/orders/import/SO-1001", content: null);
        using var body = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("internal_error", body.RootElement.GetProperty("code").GetString());
        Assert.DoesNotContain("internal persistence detail", body.RootElement.GetRawText(), StringComparison.Ordinal);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task Error_logs_include_correlation_phase_status_duration_and_safe_code()
    {
        using var loggerProvider = new CapturingLoggerProvider();
        var repository = new FakeRepository
        {
            StoreException = new Gateway.Application.OrderPersistenceException(
                Gateway.Application.OrderPersistenceFailureKind.IntegrityViolation,
                "internal persistence detail")
        };
        await using var server = await CreateServer(
            repository,
            new FakeLegacyReader { Result = CreateUpstreamOrder() },
            loggerProvider);

        using var response = await server.Client.PostAsync("/api/orders/import/SO-1001", content: null);
        using var body = await ReadJsonAsync(response);
        var log = Assert.Single(loggerProvider.Entries, entry =>
            entry.Fields.TryGetValue("FailureCode", out var failureCode) &&
            Equals(failureCode, "internal_error"));

        Assert.Equal("database", log.Fields["Phase"]);
        Assert.Equal(StatusCodes.Status500InternalServerError, log.Fields["StatusCode"]);
        Assert.True((double)log.Fields["DurationMs"]! >= 0);
        Assert.Equal("internal_error", log.Fields["FailureCode"]);
        Assert.Equal(body.RootElement.GetProperty("correlationId").GetString(), log.Fields["CorrelationId"]);
        Assert.DoesNotContain("internal persistence detail", log.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Missing_repository_is_reported_as_database_unavailable_not_fake_success()
    {
        await using var server = await CreateServer(registerRepository: false);
        var client = server.Client;

        using var response = await client.GetAsync("/api/orders");
        using var body = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("database_unavailable", body.RootElement.GetProperty("code").GetString());
    }

    private static Task<ApiHost> CreateServer(
        FakeRepository repository,
        FakeLegacyReader legacy,
        ILoggerProvider? loggerProvider = null) => CreateServer(services =>
        {
            services.AddSingleton<IOrderRepository>(repository);
            services.AddSingleton<ILegacyOrderReader>(legacy);
        }, loggerProvider);

    private static Task<ApiHost> CreateServer(bool registerRepository)
    {
        var repository = new FakeRepository();
        var legacy = new FakeLegacyReader();
        return CreateServer(services =>
        {
            if (registerRepository)
            {
                services.AddSingleton<IOrderRepository>(repository);
            }

            services.AddSingleton<ILegacyOrderReader>(legacy);
        });
    }

    private static async Task<ApiHost> CreateServer(
        Action<IServiceCollection> addServices,
        ILoggerProvider? loggerProvider = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Logging.ClearProviders();
        builder.Logging.SetMinimumLevel(LogLevel.Trace);
        if (loggerProvider is not null)
        {
            builder.Logging.AddProvider(loggerProvider);
        }

        addServices(builder.Services);
        builder.Services.AddGatewayApi(new ConfigurationBuilder().Build());

        var app = builder.Build();
        app.UseMiddleware<GatewayProblemDetailsMiddleware>();
        app.MapGatewayEndpoints();
        await app.StartAsync();

        var server = app.Services.GetRequiredService<IServer>();
        var address = server.Features.Get<IServerAddressesFeature>()?.Addresses.SingleOrDefault()
            ?? throw new InvalidOperationException("The test server did not publish its loopback address.");
        return new ApiHost(app, new HttpClient { BaseAddress = new Uri(address) });
    }

    private static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync());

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

    private static OrderSnapshot CreateSnapshot(long id, bool reverseLines = false)
    {
        var items = new List<OrderItemSnapshot>
        {
            new(1, 1, "PROD-01", 2, 30.25m),
            new(2, 2, "PROD-02", 1, 65m)
        };
        if (reverseLines)
        {
            items.Reverse();
        }

        return new OrderSnapshot(
            id,
            ExternalOrderId.Create("SO-1001"),
            "Example Retail Ltd",
            new DateTimeOffset(2026, 12, 23, 14, 0, 0, TimeSpan.Zero),
            125.50m,
            new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero),
            items);
    }

    private static OrderSummary CreateSummary() =>
        new(
            42,
            ExternalOrderId.Create("SO-1001"),
            "Example Retail Ltd",
            new DateTimeOffset(2026, 12, 23, 14, 0, 0, TimeSpan.Zero),
            125.50m,
            new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero));

    private sealed class FakeLegacyReader : ILegacyOrderReader
    {
        public UpstreamOrder? Result { get; init; }

        public Exception? Exception { get; init; }

        public bool WaitUntilCancelled { get; init; }

        public TaskCompletionSource CallStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int CallCount { get; private set; }

        public async Task<UpstreamOrder?> GetByExternalIdAsync(
            ExternalOrderId id,
            CancellationToken cancellationToken)
        {
            CallCount++;
            cancellationToken.ThrowIfCancellationRequested();
            CallStarted.TrySetResult();
            if (Exception is not null)
            {
                throw Exception;
            }

            if (WaitUntilCancelled)
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }

            return Result;
        }
    }

    private sealed class ApiHost(WebApplication application, HttpClient client) : IAsyncDisposable
    {
        public HttpClient Client { get; } = client;

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await application.DisposeAsync();
        }
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        private readonly ConcurrentQueue<CapturedLog> entries = new();

        public IReadOnlyCollection<CapturedLog> Entries => entries.ToArray();

        public ILogger CreateLogger(string categoryName) => new CapturingLogger(entries);

        public void Dispose()
        {
        }
    }

    private sealed class CapturingLogger(ConcurrentQueue<CapturedLog> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var fields = state is IEnumerable<KeyValuePair<string, object?>> values
                ? values.ToDictionary(value => value.Key, value => value.Value)
                : new Dictionary<string, object?>();
            entries.Enqueue(new CapturedLog(logLevel, formatter(state, exception), fields));
        }
    }

    private sealed record CapturedLog(
        LogLevel Level,
        string Message,
        IReadOnlyDictionary<string, object?> Fields);

    private sealed class FakeRepository : IOrderRepository
    {
        public OrderSnapshot? ExistingByExternalId { get; init; }

        public OrderSnapshot? Detail { get; init; }

        public StoreOrderResult? StoreResult { get; init; }

        public Exception? StoreException { get; init; }

        public Func<OrderListQuery, OrderPage>? PageFactory { get; init; }

        public OrderListQuery? LastQuery { get; private set; }

        public int FindCallCount { get; private set; }

        public int StoreCallCount { get; private set; }

        public Task<OrderSnapshot?> FindByExternalIdAsync(
            ExternalOrderId id,
            CancellationToken cancellationToken)
        {
            FindCallCount++;
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(ExistingByExternalId);
        }

        public Task<OrderSnapshot?> GetByIdAsync(long id, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(Detail);
        }

        public Task<OrderPage> ListAsync(OrderListQuery query, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LastQuery = query;
            return Task.FromResult(PageFactory?.Invoke(query) ?? new OrderPage(query, [], 0));
        }

        public Task<StoreOrderResult> StoreIfAbsentAsync(
            ValidatedOrder order,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            StoreCallCount++;
            if (StoreException is not null)
            {
                throw StoreException;
            }

            return Task.FromResult(StoreResult ?? StoreOrderResult.Created(CreateSnapshot(42)));
        }
    }
}
