using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Gateway.Application;
using Gateway.Application.Abstractions;
using Gateway.Application.Orders;
using Gateway.Domain.Orders;

namespace Gateway.Infrastructure.LegacySoap;

public sealed class LegacySoapOrderReader : ILegacyOrderReader
{
    public const string SoapNamespace = "http://schemas.xmlsoap.org/soap/envelope/";
    public const string OrdersNamespace = "urn:eig:legacy:orders:v1";
    public const string RequestAction = OrdersNamespace + "/GetOrderByExternalId";
    public const int MaximumRequestBytes = 16 * 1024;
    public const int MaximumResponseBytes = 256 * 1024;

    private const int MaximumXmlDepth = 16;
    private const int MaximumXmlNodes = 2048;
    private const int ReadBufferSize = 8192;
    private static readonly UTF8Encoding Utf8WithoutBom = new(false, true);

    private readonly HttpClient _httpClient;
    private readonly LegacySoapOptions _options;

    public LegacySoapOrderReader(HttpClient httpClient, LegacySoapOptions options)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();

        _httpClient = httpClient;
        _options = options;
    }

    public async Task<UpstreamOrder?> GetByExternalIdAsync(
        ExternalOrderId id,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(id);
        cancellationToken.ThrowIfCancellationRequested();

        using var deadline = new CancellationTokenSource(_options.Timeout);
        using var linkedCancellation = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            deadline.Token);

        try
        {
            using var request = CreateRequest(id);
            using var response = await _httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                linkedCancellation.Token);

            if (response.StatusCode is not HttpStatusCode.OK and not HttpStatusCode.InternalServerError)
            {
                if (IsUnavailableStatus(response.StatusCode))
                {
                    throw Unavailable("The legacy SOAP service did not accept the request.");
                }

                throw InvalidResponse("The legacy SOAP service returned an unexpected HTTP status.");
            }

            ValidateContentType(response.Content.Headers.ContentType);
            var responseBytes = await ReadBoundedResponseAsync(
                response.Content,
                linkedCancellation.Token);
            var parsed = LegacySoapResponseParser.Parse(responseBytes, id);

            if (parsed.IsOrderNotFound)
            {
                if (response.StatusCode != HttpStatusCode.InternalServerError)
                {
                    throw InvalidResponse("The typed legacy not-found fault used an unexpected HTTP status.");
                }

                return null;
            }

            if (response.StatusCode != HttpStatusCode.OK || parsed.Order is null)
            {
                throw InvalidResponse("The legacy SOAP response did not match the expected success contract.");
            }

            return parsed.Order;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException exception) when (deadline.IsCancellationRequested)
        {
            throw new LegacyOrderReadException(
                LegacyOrderFailureKind.Timeout,
                "The legacy SOAP operation exceeded its deadline.",
                exception);
        }
        catch (LegacyOrderReadException)
        {
            throw;
        }
        catch (HttpRequestException exception)
        {
            throw new LegacyOrderReadException(
                LegacyOrderFailureKind.Unavailable,
                "The legacy SOAP service could not be reached.",
                exception);
        }
        catch (IOException exception)
        {
            throw new LegacyOrderReadException(
                LegacyOrderFailureKind.Unavailable,
                "The legacy SOAP response could not be read.",
                exception);
        }
        catch (Exception exception) when (exception is XmlException or FormatException or OverflowException)
        {
            throw new LegacyOrderReadException(
                LegacyOrderFailureKind.InvalidResponse,
                "The legacy SOAP response was malformed or outside the supported limits.",
                exception);
        }
    }

    private HttpRequestMessage CreateRequest(ExternalOrderId id)
    {
        var body = CreateRequestBody(id);
        if (body.Length > MaximumRequestBytes)
        {
            throw new LegacyOrderReadException(
                LegacyOrderFailureKind.InvalidResponse,
                "The SOAP request exceeded the approved size limit.");
        }

        var request = new HttpRequestMessage(HttpMethod.Post, _options.Endpoint)
        {
            Content = new ByteArrayContent(body)
        };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("text/xml")
        {
            CharSet = "utf-8"
        };
        request.Headers.TryAddWithoutValidation("SOAPAction", $"\"{RequestAction}\"");
        return request;
    }

    private static byte[] CreateRequestBody(ExternalOrderId id)
    {
        using var buffer = new MemoryStream();
        using (var writer = XmlWriter.Create(buffer, new XmlWriterSettings
        {
            Encoding = Utf8WithoutBom,
            OmitXmlDeclaration = false,
            CloseOutput = false,
            CheckCharacters = true
        }))
        {
            writer.WriteStartDocument();
            writer.WriteStartElement("s", "Envelope", SoapNamespace);
            writer.WriteStartElement("s", "Body", SoapNamespace);
            writer.WriteStartElement("eig", "GetOrderByExternalId", OrdersNamespace);
            writer.WriteElementString("eig", "ExternalId", OrdersNamespace, id.Value);
            writer.WriteEndElement();
            writer.WriteEndElement();
            writer.WriteEndElement();
            writer.WriteEndDocument();
        }

        return buffer.ToArray();
    }

    private static async Task<byte[]> ReadBoundedResponseAsync(
        HttpContent content,
        CancellationToken cancellationToken)
    {
        await using var source = await content.ReadAsStreamAsync(cancellationToken);
        using var destination = new MemoryStream();
        var buffer = new byte[ReadBufferSize];

        while (true)
        {
            var remainingIncludingOverflowProbe = MaximumResponseBytes - (int)destination.Length + 1;
            var readSize = Math.Min(buffer.Length, remainingIncludingOverflowProbe);
            var bytesRead = await source.ReadAsync(buffer.AsMemory(0, readSize), cancellationToken);
            if (bytesRead == 0)
            {
                return destination.ToArray();
            }

            if (destination.Length + bytesRead > MaximumResponseBytes)
            {
                throw InvalidResponse("The legacy SOAP response exceeded the approved size limit.");
            }

            destination.Write(buffer, 0, bytesRead);
        }
    }

    private static void ValidateContentType(MediaTypeHeaderValue? contentType)
    {
        if (contentType is null ||
            !string.Equals(contentType.MediaType, "text/xml", StringComparison.OrdinalIgnoreCase) ||
            (contentType.CharSet is not null &&
             !string.Equals(contentType.CharSet.Trim('"'), "utf-8", StringComparison.OrdinalIgnoreCase)))
        {
            throw InvalidResponse("The legacy SOAP service returned an unsupported content type.");
        }
    }

    private static bool IsUnavailableStatus(HttpStatusCode statusCode) =>
        statusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests ||
        (int)statusCode >= 500;

    private static LegacyOrderReadException InvalidResponse(string message) =>
        new(LegacyOrderFailureKind.InvalidResponse, message);

    private static LegacyOrderReadException Unavailable(string message) =>
        new(LegacyOrderFailureKind.Unavailable, message);

    private sealed record ParsedSoapResponse(UpstreamOrder? Order, bool IsOrderNotFound);

    private static class LegacySoapResponseParser
    {
        private static readonly XNamespace Soap = SoapNamespace;
        private static readonly XNamespace Orders = OrdersNamespace;
        private static readonly XNamespace XmlSchemaInstance = "http://www.w3.org/2001/XMLSchema-instance";
        private static readonly XNamespace Xml = XNamespace.Xml;

        public static ParsedSoapResponse Parse(byte[] bytes, ExternalOrderId requestedId)
        {
            ValidateXmlQuotas(bytes);

            using var stream = new MemoryStream(bytes, writable: false);
            using var reader = XmlReader.Create(stream, CreateReaderSettings());
            var document = XDocument.Load(reader, LoadOptions.None);
            var envelope = document.Root
                ?? throw InvalidResponse("The SOAP response did not contain an envelope.");
            RequireName(envelope, Soap + "Envelope", "The SOAP envelope namespace was invalid.");
            RequireAttributes(envelope);

            var envelopeChildren = envelope.Elements().ToArray();
            XElement body;
            if (envelopeChildren.Length == 1 && envelopeChildren[0].Name == Soap + "Body")
            {
                body = envelopeChildren[0];
            }
            else if (envelopeChildren.Length == 2 &&
                     envelopeChildren[0].Name == Soap + "Header" &&
                     !envelopeChildren[0].Elements().Any() &&
                     envelopeChildren[1].Name == Soap + "Body")
            {
                RequireAttributes(envelopeChildren[0]);
                body = envelopeChildren[1];
            }
            else
            {
                throw InvalidResponse("The SOAP envelope contained unexpected elements.");
            }

            RequireAttributes(body);
            var bodyContent = body.Elements().ToArray();
            if (bodyContent.Length != 1)
            {
                throw InvalidResponse("The SOAP body must contain exactly one payload.");
            }

            if (bodyContent[0].Name == Soap + "Fault")
            {
                var missingId = ParseFault(bodyContent[0]);
                if (!string.Equals(missingId, requestedId.Value, StringComparison.Ordinal))
                {
                    throw InvalidResponse("The typed legacy not-found fault did not match the requested identifier.");
                }

                return new ParsedSoapResponse(null, IsOrderNotFound: true);
            }

            var response = bodyContent[0];
            RequireName(response, Orders + "GetOrderByExternalIdResponse", "The SOAP response wrapper was unexpected.");
            RequireAttributes(response);
            var responseChildren = response.Elements().ToArray();
            if (responseChildren.Length != 1)
            {
                throw InvalidResponse("The SOAP response must contain exactly one order.");
            }

            var orderElement = responseChildren[0];
            RequireName(orderElement, Orders + "Order", "The SOAP response order wrapper was unexpected.");
            var orderValues = RequiredChildren(
                orderElement,
                Orders,
                "ExternalId",
                "CustomerName",
                "OrderDate",
                "TotalAmount",
                "Items");

            var externalId = ReadString(orderValues[0]);
            var customerName = ReadString(orderValues[1]);
            var orderDateText = ReadString(orderValues[2]).Trim();
            if (!TryParseUtcTimestamp(orderDateText, out var orderDate))
            {
                throw InvalidResponse("The SOAP order date was not an explicit UTC timestamp.");
            }

            var totalAmount = ParseDecimal(
                ReadString(orderValues[3]),
                maximumScale: 4,
                "The SOAP order total was invalid.");
            var itemsElement = orderValues[4];
            RequireAttributes(itemsElement);
            var itemElements = itemsElement.Elements().ToArray();
            if (itemElements.Length is < 1 or > 100)
            {
                throw InvalidResponse("The SOAP order item count was outside the supported range.");
            }

            var items = new List<UpstreamOrderItem?>(itemElements.Length);
            foreach (var itemElement in itemElements)
            {
                RequireName(itemElement, Orders + "OrderItem", "The SOAP order contained an unexpected item element.");
                var values = RequiredChildren(itemElement, Orders, "ProductCode", "Quantity", "UnitPrice");
                var quantityText = ReadString(values[1]).Trim();
                if (!int.TryParse(
                        quantityText,
                        NumberStyles.AllowLeadingSign,
                        CultureInfo.InvariantCulture,
                        out var quantity))
                {
                    throw InvalidResponse("The SOAP item quantity was invalid.");
                }

                items.Add(new UpstreamOrderItem(
                    ReadString(values[0]),
                    quantity,
                    ParseDecimal(
                        ReadString(values[2]),
                        maximumScale: 4,
                        "The SOAP item price was invalid.")));
            }

            return new ParsedSoapResponse(
                new UpstreamOrder(externalId, customerName, orderDate, totalAmount, items),
                IsOrderNotFound: false);
        }

        private static void ValidateXmlQuotas(byte[] bytes)
        {
            using var stream = new MemoryStream(bytes, writable: false);
            using var reader = XmlReader.Create(stream, CreateReaderSettings());
            var nodes = 0;
            while (reader.Read())
            {
                if (++nodes > MaximumXmlNodes || reader.Depth > MaximumXmlDepth)
                {
                    throw InvalidResponse("The SOAP response exceeded XML complexity limits.");
                }
            }
        }

        private static XmlReaderSettings CreateReaderSettings() => new()
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = MaximumResponseBytes,
            MaxCharactersFromEntities = 0,
            IgnoreComments = false,
            IgnoreProcessingInstructions = false,
            IgnoreWhitespace = false,
            CheckCharacters = true,
            ConformanceLevel = ConformanceLevel.Document
        };

        private static string ParseFault(XElement fault)
        {
            RequireAttributes(fault);
            var children = fault.Elements().ToArray();
            if (children.Length is < 3 or > 4 ||
                children[0].Name != "faultcode" ||
                children[1].Name != "faultstring")
            {
                throw UnexpectedFault();
            }

            var faultCode = children[0];
            var faultString = children[1];
            XElement detail;
            if (children.Length == 3 && children[2].Name == "detail")
            {
                detail = children[2];
            }
            else if (children.Length == 4 &&
                     children[2].Name == "faultactor" &&
                     children[3].Name == "detail")
            {
                RequireAttributes(children[2]);
                _ = ReadString(children[2]);
                detail = children[3];
            }
            else
            {
                throw UnexpectedFault();
            }

            RequireAttributes(faultCode);
            RequireAttributes(faultString, Xml + "lang");
            RequireAttributes(detail);
            if (!IsSoapClientFaultCode(faultCode))
            {
                throw UnexpectedFault();
            }

            var detailChildren = detail.Elements().ToArray();
            if (detailChildren.Length != 1 || detailChildren[0].Name != Orders + "OrderNotFound")
            {
                throw UnexpectedFault();
            }

            var notFound = detailChildren[0];
            var values = RequiredChildren(notFound, Orders, "ExternalId");
            return ReadString(values[0]);
        }

        private static bool IsSoapClientFaultCode(XElement faultCode)
        {
            var qualifiedName = ReadString(faultCode).Trim();
            var separator = qualifiedName.IndexOf(':');
            if (separator != qualifiedName.LastIndexOf(':'))
            {
                return false;
            }

            var prefix = separator < 0 ? string.Empty : qualifiedName[..separator];
            var localName = separator < 0 ? qualifiedName : qualifiedName[(separator + 1)..];
            if (localName.Length == 0 || (separator == 0))
            {
                return false;
            }

            try
            {
                if (prefix.Length > 0)
                {
                    XmlConvert.VerifyNCName(prefix);
                }

                XmlConvert.VerifyNCName(localName);
            }
            catch (XmlException)
            {
                return false;
            }

            var namespaceName = prefix.Length == 0
                ? faultCode.GetDefaultNamespace()
                : faultCode.GetNamespaceOfPrefix(prefix);
            return namespaceName == Soap && localName == "Client";
        }

        private static XElement[] RequiredChildren(
            XElement parent,
            XNamespace expectedNamespace,
            params string[] expectedNames)
        {
            RequireAttributes(parent);
            var actual = parent.Elements().ToArray();
            if (actual.Length != expectedNames.Length)
            {
                throw InvalidResponse("The SOAP payload omitted or added required elements.");
            }

            for (var index = 0; index < expectedNames.Length; index++)
            {
                if (actual[index].Name != expectedNamespace + expectedNames[index])
                {
                    throw InvalidResponse("The SOAP payload contained an unexpected element or namespace.");
                }
            }

            return actual;
        }

        private static string ReadString(XElement element)
        {
            RequireAttributes(element);
            if (element.HasElements)
            {
                throw InvalidResponse("A SOAP scalar field contained nested elements.");
            }

            return element.Value;
        }

        private static decimal ParseDecimal(string value, int maximumScale, string errorMessage)
        {
            var text = value.Trim();
            if (!HasValidDecimalScale(text, maximumScale) ||
                !decimal.TryParse(
                    text,
                    NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture,
                    out var amount))
            {
                throw InvalidResponse(errorMessage);
            }

            return amount;
        }

        private static bool HasValidDecimalScale(string value, int maximumScale)
        {
            if (value.Length == 0)
            {
                return false;
            }

            var signLength = value[0] is '+' or '-' ? 1 : 0;
            if (signLength == value.Length)
            {
                return false;
            }

            var decimalPoint = value.IndexOf('.');
            if (decimalPoint != value.LastIndexOf('.'))
            {
                return false;
            }

            var integerEnd = decimalPoint < 0 ? value.Length : decimalPoint;
            if (integerEnd == signLength && decimalPoint < 0)
            {
                return false;
            }

            var integerDigits = value.AsSpan(signLength, integerEnd - signLength);
            var fractionalDigits = decimalPoint < 0
                ? ReadOnlySpan<char>.Empty
                : value.AsSpan(decimalPoint + 1);
            if (integerDigits.IsEmpty && fractionalDigits.IsEmpty)
            {
                return false;
            }

            if (!ContainsOnlyAsciiDigits(integerDigits) || !ContainsOnlyAsciiDigits(fractionalDigits))
            {
                return false;
            }

            return fractionalDigits.Length <= maximumScale ||
                   fractionalDigits[maximumScale..].IndexOfAnyExcept('0') < 0;
        }

        private static bool ContainsOnlyAsciiDigits(ReadOnlySpan<char> value)
        {
            foreach (var character in value)
            {
                if (character is < '0' or > '9')
                {
                    return false;
                }
            }

            return true;
        }

        private static bool TryParseUtcTimestamp(string value, out DateTimeOffset timestamp)
        {
            timestamp = default;
            string timestampWithoutZone;
            if (value.EndsWith('Z'))
            {
                timestampWithoutZone = value[..^1];
            }
            else if (value.EndsWith("+00:00", StringComparison.Ordinal))
            {
                timestampWithoutZone = value[..^6];
            }
            else
            {
                return false;
            }

            if (timestampWithoutZone.Length < 19)
            {
                return false;
            }

            var baseTimestamp = timestampWithoutZone[..19];
            var fractionalDigits = ReadOnlySpan<char>.Empty;
            if (timestampWithoutZone.Length > 19)
            {
                if (timestampWithoutZone[19] != '.' || timestampWithoutZone.Length == 20)
                {
                    return false;
                }

                fractionalDigits = timestampWithoutZone.AsSpan(20);
                if (!ContainsOnlyAsciiDigits(fractionalDigits) ||
                    (fractionalDigits.Length > 3 && fractionalDigits[3..].IndexOfAnyExcept('0') >= 0))
                {
                    return false;
                }
            }

            var millisecondDigits = fractionalDigits[..Math.Min(fractionalDigits.Length, 3)]
                .ToString()
                .PadRight(3, '0');
            var normalizedTimestamp = string.Concat(baseTimestamp, ".", millisecondDigits, "Z");
            return DateTimeOffset.TryParseExact(
                normalizedTimestamp,
                "yyyy-MM-dd'T'HH:mm:ss.fff'Z'",
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out timestamp);
        }

        private static void RequireName(XElement? element, XName expectedName, string errorMessage)
        {
            if (element?.Name != expectedName)
            {
                throw InvalidResponse(errorMessage);
            }
        }

        private static void RequireAttributes(XElement element, params XName[] allowedAttributes)
        {
            var unexpected = element.Attributes()
                .Where(attribute =>
                    !attribute.IsNamespaceDeclaration &&
                    !allowedAttributes.Contains(attribute.Name))
                .Any();
            if (unexpected)
            {
                throw InvalidResponse("The SOAP payload contained an unexpected attribute.");
            }

            var nil = element.Attribute(XmlSchemaInstance + "nil");
            if (nil is not null &&
                (string.Equals(nil.Value, "true", StringComparison.OrdinalIgnoreCase) || nil.Value == "1"))
            {
                throw InvalidResponse("The SOAP payload contained a null required value.");
            }
        }

        private static LegacyOrderReadException InvalidResponse(string message) =>
            new(LegacyOrderFailureKind.InvalidResponse, message);

        private static LegacyOrderReadException UnexpectedFault() =>
            new(LegacyOrderFailureKind.UnexpectedFault, "The legacy SOAP service returned an unexpected fault.");
    }
}
