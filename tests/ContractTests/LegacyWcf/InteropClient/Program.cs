using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;

internal static class Program
{
    private const string SoapNamespace = "http://schemas.xmlsoap.org/soap/envelope/";
    private const string ContractNamespace = "urn:eig:legacy:orders:v1";
    private const string GetOrderAction = ContractNamespace + "/GetOrderByExternalId";
    private const int MaximumResponseBytes = 256 * 1024;

    private static async Task<int> Main(string[] args)
    {
        try
        {
            (Uri endpoint, TimeSpan timeout) = ParseArguments(args);
            using var handler = new HttpClientHandler
            {
                AllowAutoRedirect = false,
                UseProxy = false
            };
            using var client = new HttpClient(handler)
            {
                Timeout = timeout
            };

            Console.WriteLine($"Runtime: {RuntimeInformation.FrameworkDescription}");
            Console.WriteLine($"Endpoint: {endpoint}");

            SoapResponse successResponse = await SendSoapAsync(client, endpoint, "SO-1001", timeout);
            if (successResponse.StatusCode != HttpStatusCode.OK)
            {
                throw new InvalidOperationException(
                    $"SO-1001 expected HTTP 200 but received {(int)successResponse.StatusCode}.");
            }

            XDocument successDocument = ParseBoundedXml(successResponse.Body);
            AssertOrder(successDocument, "SO-1001", "Example Retail Ltd", "2026-12-23T14:00:00Z", 125.50m,
                new[]
                {
                    new ExpectedItem("PROD-01", 2, 30.25m),
                    new ExpectedItem("PROD-02", 1, 65.00m)
                });
            Console.WriteLine($"PASS SO-1001 HTTP 200, canonical fields, decimals and items ({successResponse.Body.Length} bytes)");

            SoapResponse faultResponse = await SendSoapAsync(client, endpoint, "so-9999", timeout);
            if (faultResponse.StatusCode != HttpStatusCode.InternalServerError)
            {
                throw new InvalidOperationException(
                    $"SO-9999 expected HTTP 500 but received {(int)faultResponse.StatusCode}.");
            }

            XDocument faultDocument = ParseBoundedXml(faultResponse.Body);
            AssertOrderNotFoundFault(faultDocument, "SO-9999");
            Console.WriteLine($"PASS SO-9999 HTTP 500, SOAP Fault and typed detail ({faultResponse.Body.Length} bytes)");
            Console.WriteLine("PASS all .NET 10 interoperability checks");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"FAIL: {exception.Message}");
            return 1;
        }
    }

    private static (Uri Endpoint, TimeSpan Timeout) ParseArguments(string[] args)
    {
        string? endpointValue = null;
        int timeoutSeconds = 10;

        for (int index = 0; index < args.Length; index++)
        {
            if (args[index] == "--endpoint" && index + 1 < args.Length)
            {
                endpointValue = args[++index];
            }
            else if (args[index] == "--timeout-seconds" && index + 1 < args.Length &&
                     int.TryParse(args[++index], NumberStyles.None, CultureInfo.InvariantCulture, out int value))
            {
                timeoutSeconds = value;
            }
            else
            {
                throw new ArgumentException($"Unsupported or incomplete argument '{args[index]}'.");
            }
        }

        if (!Uri.TryCreate(endpointValue, UriKind.Absolute, out Uri? endpoint) ||
            endpoint.Scheme != Uri.UriSchemeHttp ||
            !IsLoopbackHost(endpoint.Host))
        {
            throw new ArgumentException("--endpoint must be an absolute HTTP URI on localhost or a loopback address.");
        }

        if (timeoutSeconds < 1 || timeoutSeconds > 60)
        {
            throw new ArgumentOutOfRangeException(nameof(timeoutSeconds), "Timeout must be from 1 through 60 seconds.");
        }

        return (endpoint, TimeSpan.FromSeconds(timeoutSeconds));
    }

    private static bool IsLoopbackHost(string host)
    {
        if (String.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return IPAddress.TryParse(host, out IPAddress? address) && IPAddress.IsLoopback(address);
    }

    private static async Task<SoapResponse> SendSoapAsync(
        HttpClient client,
        Uri endpoint,
        string externalId,
        TimeSpan timeout)
    {
        byte[] requestBody = CreateRequestBody(externalId);
        if (requestBody.Length > 16 * 1024)
        {
            throw new InvalidOperationException("The generated SOAP request exceeds 16 KiB.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Headers.TryAddWithoutValidation("SOAPAction", $"\"{GetOrderAction}\"");
        request.Content = new ByteArrayContent(requestBody);
        request.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/xml")
        {
            CharSet = "utf-8"
        };

        using var cancellation = new CancellationTokenSource(timeout);
        using System.Net.Http.HttpResponseMessage response = await client.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellation.Token);
        byte[] body = await ReadBoundedAsync(response.Content, cancellation.Token);
        return new SoapResponse(response.StatusCode, body);
    }

    private static byte[] CreateRequestBody(string externalId)
    {
        using var stream = new MemoryStream();
        var settings = new XmlWriterSettings
        {
            Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            OmitXmlDeclaration = true,
            CloseOutput = false
        };

        using (XmlWriter writer = XmlWriter.Create(stream, settings))
        {
            writer.WriteStartElement("soap", "Envelope", SoapNamespace);
            writer.WriteStartElement("soap", "Body", SoapNamespace);
            writer.WriteStartElement("GetOrderByExternalId", ContractNamespace);
            writer.WriteElementString("ExternalId", ContractNamespace, externalId);
            writer.WriteEndElement();
            writer.WriteEndElement();
            writer.WriteEndElement();
        }

        return stream.ToArray();
    }

    private static async Task<byte[]> ReadBoundedAsync(HttpContent content, CancellationToken cancellationToken)
    {
        if (content.Headers.ContentLength is long contentLength && contentLength > MaximumResponseBytes)
        {
            throw new InvalidDataException($"Response Content-Length exceeds {MaximumResponseBytes} bytes.");
        }

        await using Stream source = await content.ReadAsStreamAsync(cancellationToken);
        using var destination = new MemoryStream();
        byte[] buffer = new byte[8192];

        while (true)
        {
            int remainingWithProbe = MaximumResponseBytes + 1 - checked((int)destination.Length);
            if (remainingWithProbe <= 0)
            {
                throw new InvalidDataException($"Response body exceeded {MaximumResponseBytes} bytes.");
            }

            int read = await source.ReadAsync(
                buffer.AsMemory(0, Math.Min(buffer.Length, remainingWithProbe)),
                cancellationToken);
            if (read == 0)
            {
                break;
            }

            await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            if (destination.Length > MaximumResponseBytes)
            {
                throw new InvalidDataException($"Response body exceeded {MaximumResponseBytes} bytes.");
            }
        }

        return destination.ToArray();
    }

    private static XDocument ParseBoundedXml(byte[] body)
    {
        if (body.Length > MaximumResponseBytes)
        {
            throw new InvalidDataException($"Response body exceeded {MaximumResponseBytes} bytes before XML parsing.");
        }

        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = MaximumResponseBytes,
            MaxCharactersFromEntities = 0,
            IgnoreComments = true
        };

        using var stream = new MemoryStream(body, writable: false);
        using XmlReader reader = XmlReader.Create(stream, settings);
        return XDocument.Load(reader, LoadOptions.None);
    }

    private static void AssertOrder(
        XDocument document,
        string externalId,
        string customerName,
        string orderDate,
        decimal totalAmount,
        IReadOnlyList<ExpectedItem> expectedItems)
    {
        XElement body = RequireElement(document.Root, XName.Get("Body", SoapNamespace));
        XElement response = RequireElement(body, XName.Get("GetOrderByExternalIdResponse", ContractNamespace));
        XElement order = RequireElement(response, XName.Get("Order", ContractNamespace));

        string actualId = RequireElement(order, XName.Get("ExternalId", ContractNamespace)).Value;
        string actualCustomer = RequireElement(order, XName.Get("CustomerName", ContractNamespace)).Value;
        string actualDate = RequireElement(order, XName.Get("OrderDate", ContractNamespace)).Value;
        decimal actualTotal = ParseDecimal(RequireElement(order, XName.Get("TotalAmount", ContractNamespace)).Value);

        if (!String.Equals(actualId, externalId, StringComparison.Ordinal) ||
            !String.Equals(actualCustomer, customerName, StringComparison.Ordinal) ||
            !String.Equals(actualDate, orderDate, StringComparison.Ordinal) ||
            actualTotal != totalAmount)
        {
            throw new InvalidDataException("SO-1001 response fields did not match the approved fixture.");
        }

        XElement itemsElement = RequireElement(order, XName.Get("Items", ContractNamespace));
        List<XElement> actualItems = itemsElement.Elements(XName.Get("OrderItem", ContractNamespace)).ToList();
        if (actualItems.Count != expectedItems.Count)
        {
            throw new InvalidDataException("Order item count did not match the approved fixture.");
        }

        for (int index = 0; index < actualItems.Count; index++)
        {
            XElement item = actualItems[index];
            ExpectedItem expected = expectedItems[index];
            string productCode = RequireElement(item, XName.Get("ProductCode", ContractNamespace)).Value;
            int quantity = int.Parse(
                RequireElement(item, XName.Get("Quantity", ContractNamespace)).Value,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture);
            decimal unitPrice = ParseDecimal(RequireElement(item, XName.Get("UnitPrice", ContractNamespace)).Value);

            if (!String.Equals(productCode, expected.ProductCode, StringComparison.Ordinal) ||
                quantity != expected.Quantity || unitPrice != expected.UnitPrice)
            {
                throw new InvalidDataException($"Order item {index} did not match the approved fixture.");
            }
        }
    }

    private static void AssertOrderNotFoundFault(XDocument document, string externalId)
    {
        XElement body = RequireElement(document.Root, XName.Get("Body", SoapNamespace));
        XElement fault = RequireElement(body, XName.Get("Fault", SoapNamespace));
        XElement detail = RequireElement(fault, XName.Get("detail"));
        XElement typedFault = RequireElement(detail, XName.Get("OrderNotFound", ContractNamespace));
        string actualId = RequireElement(typedFault, XName.Get("ExternalId", ContractNamespace)).Value;

        if (!String.Equals(actualId, externalId, StringComparison.Ordinal))
        {
            throw new InvalidDataException("OrderNotFound fault did not contain the canonical ExternalId.");
        }
    }

    private static XElement RequireElement(XElement? parent, XName name)
    {
        XElement? element = parent?.Element(name);
        return element ?? throw new InvalidDataException($"Required XML element '{name}' is missing.");
    }

    private static decimal ParseDecimal(string value)
    {
        return decimal.Parse(value, NumberStyles.Number, CultureInfo.InvariantCulture);
    }

    private sealed record ExpectedItem(string ProductCode, int Quantity, decimal UnitPrice);

    private sealed record SoapResponse(HttpStatusCode StatusCode, byte[] Body);
}
