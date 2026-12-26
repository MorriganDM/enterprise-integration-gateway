using Gateway.Application;
using Gateway.Application.Orders;
using Gateway.Domain.Orders;
using System.Diagnostics;

namespace Gateway.Api.Errors;

public sealed class GatewayProblemDetailsMiddleware(
    RequestDelegate next,
    ILogger<GatewayProblemDetailsMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var startedTimestamp = Stopwatch.GetTimestamp();
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            LogFailure(context, "request", StatusCodes.Status499ClientClosedRequest, "caller_canceled", startedTimestamp, LogLevel.Information);
            return;
        }
        catch (Exception exception)
        {
            var (status, code, title, detail) = Classify(exception);
            LogFailure(context, PhaseFor(exception), status, code, startedTimestamp, LogLevel.Warning);

            if (context.Response.HasStarted)
            {
                throw;
            }

            context.Response.Clear();
            await Results.Json(
                GatewayProblemDetails.Create(context, status, code, title, detail),
                statusCode: status,
                contentType: "application/problem+json")
                .ExecuteAsync(context);
            return;
        }

        if (context.Response.StatusCode >= StatusCodes.Status400BadRequest)
        {
            var code = context.Items.TryGetValue(GatewayProblemDetails.FailureCodeItemKey, out var failureCode) &&
                       failureCode is string failureCodeText
                ? failureCodeText
                : "http_error";
            LogFailure(
                context,
                PhaseFor(code),
                context.Response.StatusCode,
                code,
                startedTimestamp,
                LogLevel.Warning);
        }
    }

    private void LogFailure(
        HttpContext context,
        string phase,
        int status,
        string code,
        long startedTimestamp,
        LogLevel logLevel)
    {
        logger.Log(
            logLevel,
            "Gateway request completed with an error. CorrelationId={CorrelationId} Phase={Phase} StatusCode={StatusCode} DurationMs={DurationMs} FailureCode={FailureCode}",
            GatewayProblemDetails.CorrelationId(context),
            phase,
            status,
            Stopwatch.GetElapsedTime(startedTimestamp).TotalMilliseconds,
            code);
    }

    private static string PhaseFor(Exception exception) => exception switch
    {
        LegacyOrderNotFoundException or LegacyOrderReadException => "legacy_soap",
        OrderPersistenceException => "database",
        OrderValidationException => "application",
        _ => "gateway"
    };

    private static string PhaseFor(string code) =>
        code.StartsWith("legacy_", StringComparison.Ordinal) ? "legacy_soap" :
        code.StartsWith("database_", StringComparison.Ordinal) ? "database" :
        code == "internal_error" ? "application" :
        "http_api";

    private static (int Status, string Code, string Title, string Detail) Classify(Exception exception) =>
        exception switch
        {
            LegacyOrderNotFoundException =>
                (StatusCodes.Status404NotFound, "legacy_order_not_found", "Legacy order not found", "The requested order does not exist in the legacy system."),
            LegacyOrderReadException { Kind: LegacyOrderFailureKind.InvalidResponse } =>
                (StatusCodes.Status502BadGateway, "legacy_response_invalid", "Invalid legacy response", "The legacy system returned data that did not match the approved contract."),
            LegacyOrderReadException { Kind: LegacyOrderFailureKind.UnexpectedFault } =>
                (StatusCodes.Status502BadGateway, "legacy_fault", "Legacy service fault", "The legacy system returned an unexpected SOAP fault."),
            LegacyOrderReadException { Kind: LegacyOrderFailureKind.Unavailable } =>
                (StatusCodes.Status503ServiceUnavailable, "legacy_unavailable", "Legacy service unavailable", "The legacy system is temporarily unavailable."),
            LegacyOrderReadException { Kind: LegacyOrderFailureKind.Timeout } =>
                (StatusCodes.Status504GatewayTimeout, "legacy_timeout", "Legacy service timeout", "The legacy system did not respond before its deadline."),
            OrderPersistenceException { Kind: OrderPersistenceFailureKind.Unavailable } =>
                (StatusCodes.Status503ServiceUnavailable, "database_unavailable", "Database unavailable", "The order database is temporarily unavailable."),
            OrderPersistenceException { Kind: OrderPersistenceFailureKind.CommitOutcomeUnknown } =>
                (StatusCodes.Status503ServiceUnavailable, "database_commit_uncertain", "Commit outcome uncertain", "Retry this import with the same external identifier to retrieve or safely complete the operation."),
            OrderPersistenceException =>
                (StatusCodes.Status500InternalServerError, "internal_error", "Internal server error", "The request could not be completed."),
            OrderValidationException =>
                (StatusCodes.Status400BadRequest, "invalid_request", "Invalid request", "The request contains invalid order values."),
            _ =>
                (StatusCodes.Status500InternalServerError, "internal_error", "Internal server error", "The request could not be completed.")
        };
}
