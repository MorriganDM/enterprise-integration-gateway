namespace Gateway.Infrastructure.LegacySoap;

public sealed record LegacySoapOptions(Uri Endpoint, TimeSpan Timeout)
{
    public static Uri DefaultEndpoint { get; } =
        new("http://127.0.0.1:5081/LegacyOrderService.svc", UriKind.Absolute);

    public static LegacySoapOptions Default { get; } =
        new(DefaultEndpoint, TimeSpan.FromSeconds(10));

    public void Validate()
    {
        if (Endpoint is null ||
            !Endpoint.IsAbsoluteUri ||
            (Endpoint.Scheme != Uri.UriSchemeHttp && Endpoint.Scheme != Uri.UriSchemeHttps) ||
            !string.IsNullOrEmpty(Endpoint.UserInfo) ||
            !string.IsNullOrEmpty(Endpoint.Fragment))
        {
            throw new ArgumentException("The legacy SOAP endpoint must be an absolute HTTP or HTTPS URI.", nameof(Endpoint));
        }

        if (Timeout <= TimeSpan.Zero || Timeout > TimeSpan.FromSeconds(10))
        {
            throw new ArgumentOutOfRangeException(
                nameof(Timeout),
                "The SOAP operation timeout must be greater than zero and no more than 10 seconds.");
        }
    }
}
