using Gateway.Application.Abstractions;
using Gateway.Infrastructure.Persistence;
using Gateway.Api.Composition;
using Gateway.Api.Endpoints;
using Gateway.Api.Errors;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddGatewayApi(builder.Configuration);

var connectionString = builder.Configuration.GetConnectionString("GatewayDb");
if (!string.IsNullOrWhiteSpace(connectionString))
{
    builder.Services.AddScoped<IOrderRepository>(_ => new SqlOrderRepository(connectionString));
}

var app = builder.Build();
app.UseMiddleware<GatewayProblemDetailsMiddleware>();
app.MapGatewayEndpoints();

app.Run();

public partial class Program { }
