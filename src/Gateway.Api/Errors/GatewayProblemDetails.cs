using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Gateway.Api.Errors;

internal static class GatewayProblemDetails
{
    internal const string FailureCodeItemKey = "Gateway.FailureCode";

    public static ProblemDetails Create(
        HttpContext context,
        int status,
        string code,
        string title,
        string detail)
    {
        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Instance = context.Request.Path
        };
        problem.Extensions["code"] = code;
        problem.Extensions["correlationId"] = CorrelationId(context);
        return problem;
    }

    public static IResult Result(
        HttpContext context,
        int status,
        string code,
        string title,
        string detail)
    {
        context.Items[FailureCodeItemKey] = code;
        return Results.Json(
            Create(context, status, code, title, detail),
            statusCode: status,
            contentType: "application/problem+json");
    }

    public static string CorrelationId(HttpContext context) =>
        Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier;
}
