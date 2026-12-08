using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using SmartMacro.Api.Exceptions;

namespace SmartMacro.Api.Middleware;

public class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var correlationId = httpContext.TraceIdentifier;

        var (statusCode, title, detail) = exception switch
        {
            InvalidResearchTargetException => (StatusCodes.Status400BadRequest, "Invalid Research Target", exception.Message),
            ArgumentException => (StatusCodes.Status400BadRequest, "Bad Request", exception.Message),
            NotFoundException => (StatusCodes.Status404NotFound, "Resource Not Found", exception.Message),
            UnauthorizedException => (StatusCodes.Status401Unauthorized, "Unauthorized", exception.Message),
            // GetUserId() ở các controller ném exception này khi thiếu claim user id. Thông điệp cố định vì
            // .NET cũng dùng exception này cho lỗi quyền truy cập file, và Message khi đó chứa đường dẫn.
            UnauthorizedAccessException => (StatusCodes.Status401Unauthorized, "Unauthorized", "Người dùng chưa được xác thực đúng cách."),
            EmptyInventoryException => (StatusCodes.Status422UnprocessableEntity, "Unprocessable Entity", exception.Message),
            ConflictException => (StatusCodes.Status409Conflict, "Conflict", exception.Message),
            SolverUnavailableException => (StatusCodes.Status503ServiceUnavailable, "Service Unavailable", exception.Message),
            AnthropicApiException anthropicEx when anthropicEx.StatusCode == System.Net.HttpStatusCode.TooManyRequests
                => (StatusCodes.Status503ServiceUnavailable, "Upstream Service Overloaded", "The AI service is currently overloaded. Please try again later."),
            AnthropicApiException anthropicEx when IsAnthropicModelUnavailable(anthropicEx)
                => (StatusCodes.Status502BadGateway, "AI Model Unavailable", "The configured Anthropic AI model does not exist or is no longer available. Please verify the 'Anthropic:Model' configuration or 'Anthropic__Model' environment variable."),
            AnthropicApiException => (StatusCodes.Status502BadGateway, "Bad Gateway", "Error communicating with upstream AI service."),
            AnthropicConfigurationException => (StatusCodes.Status500InternalServerError, "Internal Server Error", "An unexpected error occurred while processing your request."),
            _ => (StatusCodes.Status500InternalServerError, "Internal Server Error", "An unexpected error occurred.")
        };

        if (statusCode == StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(exception, "Unhandled exception occurred [{CorrelationId}]: {Message}", correlationId, exception.Message);
        }
        else
        {
            _logger.LogWarning(exception, "Handled exception [{StatusCode} - {Title}] [{CorrelationId}]: {Detail}", statusCode, title, correlationId, detail);
        }

        httpContext.Response.StatusCode = statusCode;

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail
        };

        await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);

        return true;
    }

    private static bool IsAnthropicModelUnavailable(AnthropicApiException ex)
    {
        if (ex.StatusCode == System.Net.HttpStatusCode.NotFound ||
            string.Equals(ex.ErrorType, "not_found_error", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (ex.StatusCode == System.Net.HttpStatusCode.BadRequest &&
            ex.Message.Contains("model", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }
}
