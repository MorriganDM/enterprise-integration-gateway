namespace Gateway.Infrastructure.LegacySoap;

public static class LegacySoapHttpMessageHandlerFactory
{
    public static SocketsHttpHandler Create(Uri endpoint)
    {
        ArgumentNullException.ThrowIfNull(endpoint);

        return new SocketsHttpHandler
        {
            UseProxy = !endpoint.IsLoopback,
            AllowAutoRedirect = false,
            ConnectTimeout = TimeSpan.FromSeconds(10),
            MaxConnectionsPerServer = 32
        };
    }
}
