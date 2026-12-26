using Gateway.Application.Abstractions;
using Gateway.Application.Orders;
using Gateway.Infrastructure.LegacySoap;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Gateway.Api.Composition;

public static class GatewayApiServiceCollectionExtensions
{
    private const string LegacySoapClientName = "Gateway.LegacySoap";

    public static IServiceCollection AddGatewayApi(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var endpointText = configuration["LegacyErp:Endpoint"];
        var endpoint = string.IsNullOrWhiteSpace(endpointText)
            ? LegacySoapOptions.DefaultEndpoint
            : new Uri(endpointText, UriKind.Absolute);

        var timeoutSecondsText = configuration["LegacyErp:TimeoutSeconds"];
        var timeoutSeconds = string.IsNullOrWhiteSpace(timeoutSecondsText)
            ? 10
            : int.Parse(timeoutSecondsText, System.Globalization.CultureInfo.InvariantCulture);
        var legacySoapOptions = new LegacySoapOptions(endpoint, TimeSpan.FromSeconds(timeoutSeconds));
        legacySoapOptions.Validate();

        services.TryAddScoped<OrderApplicationService>(serviceProvider =>
            new OrderApplicationService(
                serviceProvider.GetRequiredService<IOrderRepository>(),
                serviceProvider.GetRequiredService<ILegacyOrderReader>()));

        services.AddHttpClient(LegacySoapClientName, client =>
            client.Timeout = Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler(() =>
                LegacySoapHttpMessageHandlerFactory.Create(legacySoapOptions.Endpoint))
            .RemoveAllLoggers();

        services.TryAddSingleton(legacySoapOptions);
        services.TryAddScoped<ILegacyOrderReader>(serviceProvider =>
            new LegacySoapOrderReader(
                serviceProvider.GetRequiredService<IHttpClientFactory>().CreateClient(LegacySoapClientName),
                serviceProvider.GetRequiredService<LegacySoapOptions>()));

        services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.Converters.Add(new Serialization.UtcDateTimeOffsetJsonConverter()));

        return services;
    }
}
