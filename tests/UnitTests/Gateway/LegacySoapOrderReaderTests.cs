using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Gateway.Application;
using Gateway.Domain.Orders;
using Gateway.Infrastructure.LegacySoap;
using Xunit;

namespace Gateway.UnitTests;

public sealed class LegacySoapOrderReaderTests
{
    private static readonly ExternalOrderId OrderId = ExternalOrderId.Create("SO-1001");

    [Fact]
    public void Handler_factory_bypasses_proxy_only_for_loopback_endpoints()
    {
        using var loopbackHandler = LegacySoapHttpMessageHandlerFactory.Create(
            new Uri("http://127.0.0.1:5081/LegacyOrderService.svc"));
        using var remoteHandler = LegacySoapHttpMessageHandlerFactory.Create(
            new Uri("https://erp.example.test/LegacyOrderService.svc"));

        Assert.False(loopbackHandler.UseProxy);
        Assert.True(remoteHandler.UseProxy);
    }

    [Fact]
    public async Task Reader_deserializes_the_captured_success_and_preserves_source_line_order()
    {
        var handler = new StubHandler((_, _) => Task.FromResult(Response(
            HttpStatusCode.OK,
            Fixture("success-so-1001.xml"))));
        using var client = new HttpClient(handler);
        var reader = CreateReader(client);

        var order = await reader.GetByExternalIdAsync(OrderId, CancellationToken.None);

        Assert.NotNull(order);
        Assert.Equal("SO-1001", order.ExternalId);
        Assert.Equal("Example Retail Ltd", order.CustomerName);
        Assert.Equal(new DateTimeOffset(2026, 12, 23, 14, 0, 0, TimeSpan.Zero), order.OrderDate);
        Assert.Equal(125.50m, order.TotalAmount);
        Assert.Equal(new[] { "PROD-01", "PROD-02" }, order.Items!.Select(item => item!.ProductCode).ToArray());
        Assert.Equal(new[] { 2, 1 }, order.Items!.Select(item => item!.Quantity!.Value).ToArray());
    }

    [Fact]
    public async Task Reader_sends_soap_11_action_and_escaped_canonical_identifier()
    {
        HttpMethod? capturedMethod = null;
        string? capturedAction = null;
        string? capturedContentType = null;
        string? capturedBody = null;
        var handler = new StubHandler(async (request, _) =>
        {
            capturedMethod = request.Method;
            capturedAction = request.Headers.GetValues("SOAPAction").Single();
            capturedContentType = request.Content!.Headers.ContentType!.MediaType;
            capturedBody = await request.Content.ReadAsStringAsync();
            return Response(HttpStatusCode.OK, Fixture("success-so-1001.xml"));
        });
        using var client = new HttpClient(handler);
        var reader = CreateReader(client);

        await reader.GetByExternalIdAsync(ExternalOrderId.Create(" so-1001 "), CancellationToken.None);

        Assert.Equal(HttpMethod.Post, capturedMethod);
        Assert.Equal("\"urn:eig:legacy:orders:v1/GetOrderByExternalId\"", capturedAction);
        Assert.Equal("text/xml", capturedContentType);
        Assert.Contains("SO-1001", capturedBody);
    }

    [Fact]
    public async Task Reader_returns_null_only_for_the_exact_typed_not_found_fault()
    {
        var handler = new StubHandler((_, _) => Task.FromResult(Response(
            HttpStatusCode.InternalServerError,
            Fixture("fault-so-9999.xml"))));
        using var client = new HttpClient(handler);
        var reader = CreateReader(client);

        var result = await reader.GetByExternalIdAsync(
            ExternalOrderId.Create("SO-9999"),
            CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task Reader_classifies_an_unexpected_soap_fault_separately()
    {
        var fault = Fixture("fault-so-9999.xml").Replace("OrderNotFound", "UnexpectedFault", StringComparison.Ordinal);
        var handler = new StubHandler((_, _) => Task.FromResult(Response(HttpStatusCode.InternalServerError, fault)));
        using var client = new HttpClient(handler);
        var reader = CreateReader(client);

        var exception = await Assert.ThrowsAsync<LegacyOrderReadException>(() =>
            reader.GetByExternalIdAsync(ExternalOrderId.Create("SO-9999"), CancellationToken.None));

        Assert.Equal(LegacyOrderFailureKind.UnexpectedFault, exception.Kind);
    }

    [Fact]
    public async Task Reader_rejects_a_fault_with_a_non_client_soap_code()
    {
        var fault = Fixture("fault-so-9999.xml")
            .Replace("<faultcode>s:Client</faultcode>", "<faultcode>s:Server</faultcode>", StringComparison.Ordinal);
        var handler = new StubHandler((_, _) => Task.FromResult(Response(HttpStatusCode.InternalServerError, fault)));
        using var client = new HttpClient(handler);
        var reader = CreateReader(client);

        var exception = await Assert.ThrowsAsync<LegacyOrderReadException>(() =>
            reader.GetByExternalIdAsync(ExternalOrderId.Create("SO-9999"), CancellationToken.None));

        Assert.Equal(LegacyOrderFailureKind.UnexpectedFault, exception.Kind);
    }

    [Fact]
    public async Task Reader_rejects_duplicate_or_reordered_fault_elements()
    {
        var fault = Fixture("fault-so-9999.xml")
            .Replace(
                "<faultstring xml:lang=\"pt-BR\">",
                "<faultcode>s:Client</faultcode><faultstring xml:lang=\"pt-BR\">",
                StringComparison.Ordinal);
        var handler = new StubHandler((_, _) => Task.FromResult(Response(HttpStatusCode.InternalServerError, fault)));
        using var client = new HttpClient(handler);
        var reader = CreateReader(client);

        var exception = await Assert.ThrowsAsync<LegacyOrderReadException>(() =>
            reader.GetByExternalIdAsync(ExternalOrderId.Create("SO-9999"), CancellationToken.None));

        Assert.Equal(LegacyOrderFailureKind.UnexpectedFault, exception.Kind);
    }

    [Fact]
    public async Task Reader_does_not_infer_not_found_from_fault_text_without_the_typed_detail()
    {
        var fault = Fixture("fault-so-9999.xml")
            .Replace("<OrderNotFound xmlns=", "<OrderMissing xmlns=", StringComparison.Ordinal)
            .Replace("</OrderNotFound>", "</OrderMissing>", StringComparison.Ordinal);
        var handler = new StubHandler((_, _) => Task.FromResult(Response(HttpStatusCode.InternalServerError, fault)));
        using var client = new HttpClient(handler);
        var reader = CreateReader(client);

        var exception = await Assert.ThrowsAsync<LegacyOrderReadException>(() =>
            reader.GetByExternalIdAsync(ExternalOrderId.Create("SO-9999"), CancellationToken.None));

        Assert.Equal(LegacyOrderFailureKind.UnexpectedFault, exception.Kind);
    }

    [Fact]
    public async Task Reader_rejects_typed_fault_for_a_different_identifier()
    {
        var handler = new StubHandler((_, _) => Task.FromResult(Response(
            HttpStatusCode.InternalServerError,
            Fixture("fault-so-9999.xml"))));
        using var client = new HttpClient(handler);
        var reader = CreateReader(client);

        var exception = await Assert.ThrowsAsync<LegacyOrderReadException>(() =>
            reader.GetByExternalIdAsync(ExternalOrderId.Create("SO-1001"), CancellationToken.None));

        Assert.Equal(LegacyOrderFailureKind.InvalidResponse, exception.Kind);
    }

    [Theory]
    [InlineData("<not-xml")]
    [InlineData("<s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\"><s:Body /></s:Envelope>")]
    public async Task Reader_rejects_malformed_or_empty_soap_body(string xml)
    {
        var handler = new StubHandler((_, _) => Task.FromResult(Response(HttpStatusCode.OK, xml)));
        using var client = new HttpClient(handler);
        var reader = CreateReader(client);

        var exception = await Assert.ThrowsAsync<LegacyOrderReadException>(() =>
            reader.GetByExternalIdAsync(OrderId, CancellationToken.None));

        Assert.Equal(LegacyOrderFailureKind.InvalidResponse, exception.Kind);
    }

    [Fact]
    public async Task Reader_rejects_wrong_namespace()
    {
        var wrongNamespace = Fixture("success-so-1001.xml")
            .Replace(LegacySoapOrderReader.OrdersNamespace, "urn:eig:legacy:orders:v2", StringComparison.Ordinal);
        var handler = new StubHandler((_, _) => Task.FromResult(Response(HttpStatusCode.OK, wrongNamespace)));
        using var client = new HttpClient(handler);
        var reader = CreateReader(client);

        var exception = await Assert.ThrowsAsync<LegacyOrderReadException>(() =>
            reader.GetByExternalIdAsync(OrderId, CancellationToken.None));
        Assert.Equal(LegacyOrderFailureKind.InvalidResponse, exception.Kind);
    }

    [Fact]
    public async Task Reader_rejects_nonzero_decimal_precision_beyond_brl_scale()
    {
        var xml = Fixture("success-so-1001.xml")
            .Replace("<UnitPrice>30.25</UnitPrice>", "<UnitPrice>30.2500000000000000000000000000001</UnitPrice>", StringComparison.Ordinal);
        var handler = new StubHandler((_, _) => Task.FromResult(Response(HttpStatusCode.OK, xml)));
        using var client = new HttpClient(handler);
        var reader = CreateReader(client);

        var exception = await Assert.ThrowsAsync<LegacyOrderReadException>(() =>
            reader.GetByExternalIdAsync(OrderId, CancellationToken.None));

        Assert.Equal(LegacyOrderFailureKind.InvalidResponse, exception.Kind);
    }

    [Fact]
    public async Task Reader_accepts_only_zero_decimal_digits_beyond_brl_scale()
    {
        var xml = Fixture("success-so-1001.xml")
            .Replace("<TotalAmount>125.50</TotalAmount>", "<TotalAmount>125.5000000000000000000000000000000</TotalAmount>", StringComparison.Ordinal);
        var handler = new StubHandler((_, _) => Task.FromResult(Response(HttpStatusCode.OK, xml)));
        using var client = new HttpClient(handler);
        var reader = CreateReader(client);

        var order = await reader.GetByExternalIdAsync(OrderId, CancellationToken.None);

        Assert.NotNull(order);
        Assert.Equal(125.50m, order.TotalAmount);
    }

    [Fact]
    public async Task Reader_rejects_nonzero_submillisecond_timestamp_precision()
    {
        var xml = Fixture("success-so-1001.xml")
            .Replace("2026-12-23T14:00:00Z", "2026-12-23T14:00:00.000000001Z", StringComparison.Ordinal);
        var handler = new StubHandler((_, _) => Task.FromResult(Response(HttpStatusCode.OK, xml)));
        using var client = new HttpClient(handler);
        var reader = CreateReader(client);

        var exception = await Assert.ThrowsAsync<LegacyOrderReadException>(() =>
            reader.GetByExternalIdAsync(OrderId, CancellationToken.None));

        Assert.Equal(LegacyOrderFailureKind.InvalidResponse, exception.Kind);
    }

    [Fact]
    public async Task Reader_accepts_only_zero_timestamp_digits_beyond_milliseconds()
    {
        var xml = Fixture("success-so-1001.xml")
            .Replace("2026-12-23T14:00:00Z", "2026-12-23T14:00:00.000000000Z", StringComparison.Ordinal);
        var handler = new StubHandler((_, _) => Task.FromResult(Response(HttpStatusCode.OK, xml)));
        using var client = new HttpClient(handler);
        var reader = CreateReader(client);

        var order = await reader.GetByExternalIdAsync(OrderId, CancellationToken.None);

        Assert.NotNull(order);
        Assert.Equal(new DateTimeOffset(2026, 12, 23, 14, 0, 0, TimeSpan.Zero), order.OrderDate);
    }

    [Fact]
    public async Task Application_rejects_a_success_response_with_a_different_order_identifier()
    {
        var wrongIdentity = Fixture("success-so-1001.xml")
            .Replace("<ExternalId>SO-1001</ExternalId>", "<ExternalId>SO-1002</ExternalId>", StringComparison.Ordinal);
        var handler = new StubHandler((_, _) => Task.FromResult(Response(HttpStatusCode.OK, wrongIdentity)));
        using var client = new HttpClient(handler);
        var reader = CreateReader(client);
        var upstreamOrder = await reader.GetByExternalIdAsync(OrderId, CancellationToken.None);
        Assert.NotNull(upstreamOrder);

        var application = new Gateway.Application.Orders.OrderApplicationService(
            new NoopRepository(),
            new NoopLegacyReader(upstreamOrder));
        var exception = await Assert.ThrowsAsync<LegacyOrderReadException>(() =>
            application.ImportAsync(OrderId, CancellationToken.None));
        Assert.Equal(LegacyOrderFailureKind.InvalidResponse, exception.Kind);
    }

    [Fact]
    public async Task Reader_prohibits_dtd_and_external_entity_processing()
    {
        var xml = "<!DOCTYPE s:Envelope [<!ENTITY xxe SYSTEM 'file:///does-not-exist'>]>" +
                  "<s:Envelope xmlns:s='http://schemas.xmlsoap.org/soap/envelope/'><s:Body>" +
                  "<GetOrderByExternalIdResponse xmlns='urn:eig:legacy:orders:v1'><Order>" +
                  "<ExternalId>&xxe;</ExternalId></Order></GetOrderByExternalIdResponse>" +
                  "</s:Body></s:Envelope>";
        var handler = new StubHandler((_, _) => Task.FromResult(Response(HttpStatusCode.OK, xml)));
        using var client = new HttpClient(handler);
        var reader = CreateReader(client);

        var exception = await Assert.ThrowsAsync<LegacyOrderReadException>(() =>
            reader.GetByExternalIdAsync(OrderId, CancellationToken.None));

        Assert.Equal(LegacyOrderFailureKind.InvalidResponse, exception.Kind);
    }

    [Fact]
    public async Task Reader_rejects_response_over_256_kib_even_without_content_length()
    {
        var prefix = "<!--";
        var suffix = "-->";
        var fillerLength = LegacySoapOrderReader.MaximumResponseBytes + 1 - prefix.Length - suffix.Length;
        var xml = prefix + new string('x', fillerLength) + suffix + Fixture("success-so-1001.xml");
        var content = new StreamContent(new NonSeekableMemoryStream(Encoding.UTF8.GetBytes(xml)));
        Assert.Null(content.Headers.ContentLength);
        var handler = new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = content
        }));
        using var client = new HttpClient(handler);
        var reader = CreateReader(client);

        var exception = await Assert.ThrowsAsync<LegacyOrderReadException>(() =>
            reader.GetByExternalIdAsync(OrderId, CancellationToken.None));

        Assert.Equal(LegacyOrderFailureKind.InvalidResponse, exception.Kind);
    }

    [Fact]
    public async Task Reader_classifies_http_unavailability()
    {
        var handler = new StubHandler((_, _) => Task.FromResult(Response(HttpStatusCode.ServiceUnavailable, "")));
        using var client = new HttpClient(handler);
        var reader = CreateReader(client);

        var exception = await Assert.ThrowsAsync<LegacyOrderReadException>(() =>
            reader.GetByExternalIdAsync(OrderId, CancellationToken.None));

        Assert.Equal(LegacyOrderFailureKind.Unavailable, exception.Kind);
    }

    [Fact]
    public async Task Reader_distinguishes_its_deadline_from_caller_cancellation()
    {
        var deadlineHandler = new StubHandler(async (_, cancellationToken) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return Response(HttpStatusCode.OK, "");
        });
        using var deadlineClient = new HttpClient(deadlineHandler);
        var deadlineReader = new LegacySoapOrderReader(
            deadlineClient,
            new LegacySoapOptions(LegacySoapOptions.DefaultEndpoint, TimeSpan.FromMilliseconds(50)));

        var timeout = await Assert.ThrowsAsync<LegacyOrderReadException>(() =>
            deadlineReader.GetByExternalIdAsync(OrderId, CancellationToken.None));
        Assert.Equal(LegacyOrderFailureKind.Timeout, timeout.Kind);

        var callerHandler = new StubHandler(async (_, cancellationToken) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return Response(HttpStatusCode.OK, "");
        });
        using var callerClient = new HttpClient(callerHandler);
        var callerReader = new LegacySoapOrderReader(
            callerClient,
            new LegacySoapOptions(LegacySoapOptions.DefaultEndpoint, TimeSpan.FromSeconds(2)));
        using var callerCancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            callerReader.GetByExternalIdAsync(OrderId, callerCancellation.Token));
    }

    private static LegacySoapOrderReader CreateReader(HttpClient client) =>
        new(client, LegacySoapOptions.Default);

    private static HttpResponseMessage Response(HttpStatusCode statusCode, string xml)
    {
        var content = new StringContent(xml, Encoding.UTF8, "text/xml");
        content.Headers.ContentType!.CharSet = "utf-8";
        return new HttpResponseMessage(statusCode) { Content = content };
    }

    private static string Fixture(string name)
    {
        var assembly = typeof(LegacySoapOrderReaderTests).Assembly;
        var resourceName = $"Gateway.UnitTests.Fixtures.{name}";
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Missing embedded fixture {resourceName}.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> callback)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => callback(request, cancellationToken);
    }

    private sealed class NonSeekableMemoryStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override bool CanSeek => false;
    }

    private sealed class NoopRepository : Gateway.Application.Abstractions.IOrderRepository
    {
        public Task<Gateway.Application.Orders.OrderSnapshot?> FindByExternalIdAsync(
            ExternalOrderId id, CancellationToken cancellationToken) => Task.FromResult<Gateway.Application.Orders.OrderSnapshot?>(null);
        public Task<Gateway.Application.Orders.OrderSnapshot?> GetByIdAsync(long id, CancellationToken cancellationToken) => Task.FromResult<Gateway.Application.Orders.OrderSnapshot?>(null);
        public Task<Gateway.Application.Orders.OrderPage> ListAsync(Gateway.Application.Orders.OrderListQuery query, CancellationToken cancellationToken) => Task.FromResult(new Gateway.Application.Orders.OrderPage(query, [], 0));
        public Task<Gateway.Application.Orders.StoreOrderResult> StoreIfAbsentAsync(Gateway.Domain.Orders.ValidatedOrder order, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class NoopLegacyReader(Gateway.Application.Orders.UpstreamOrder? result)
        : Gateway.Application.Abstractions.ILegacyOrderReader
    {
        public Task<Gateway.Application.Orders.UpstreamOrder?> GetByExternalIdAsync(
            ExternalOrderId id, CancellationToken cancellationToken) => Task.FromResult(result);
    }
}
