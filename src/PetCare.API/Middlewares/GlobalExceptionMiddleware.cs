using PetCare.API.Common;
using PetCare.API.Exceptions;

namespace PetCare.API.Middlewares;

/// <summary>
/// Xử lý tập trung các ngoại lệ phát sinh trong HTTP Pipeline.
/// </summary>
public sealed class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;

    private readonly ILogger<GlobalExceptionMiddleware> _logger;

    public GlobalExceptionMiddleware(
        RequestDelegate next,
        ILogger<GlobalExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (OperationCanceledException)
            when (context.RequestAborted.IsCancellationRequested)
        {
            // Client đã hủy yêu cầu.
        }
        catch (Exception exception)
        {
            if (context.Response.HasStarted)
            {
                throw;
            }

            await HandleExceptionAsync(context, exception);
        }
    }

    private async Task HandleExceptionAsync(
        HttpContext context,
        Exception exception)
    {
        int statusCode;
        string message;
        string errorCode;

        if (exception is AppException appException)
        {
            statusCode = appException.StatusCode;
            message = appException.Message;
            errorCode = appException.ErrorCode;

            _logger.LogWarning(
                "Business error {ErrorCode}. TraceId: {TraceId}",
                errorCode,
                context.TraceIdentifier);
        }
        else if (exception is AccountEmailException emailException)
        {
            statusCode = StatusCodes.Status503ServiceUnavailable;
            message = emailException.Message;
            errorCode = emailException.ErrorCode;
            _logger.LogWarning("Account email error {ErrorCode}. TraceId: {TraceId}", errorCode, context.TraceIdentifier);
        }
        else
        {
            statusCode = StatusCodes.Status500InternalServerError;
            message = "An unexpected error occurred.";
            errorCode = "INTERNAL_SERVER_ERROR";

            _logger.LogError(
                exception,
                "Unhandled exception. TraceId: {TraceId}",
                context.TraceIdentifier);
        }

        context.Response.Clear();
        context.Response.StatusCode = statusCode;

        var response = ApiResponse<object>.Fail(
            message,
            errorCode,
            traceId: context.TraceIdentifier);

        await context.Response.WriteAsJsonAsync(
            response,
            cancellationToken: context.RequestAborted);
    }
}