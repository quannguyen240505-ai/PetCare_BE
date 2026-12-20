using PetCare.API.Common;

namespace PetCare.API.Extensions;

/// <summary>
/// Chuẩn hóa các HTTP error chưa có body.
/// </summary>
public static class ApplicationBuilderExtensions
{
    public static IApplicationBuilder UseApiErrorResponses(this IApplicationBuilder app)
    {
        return app.UseStatusCodePages(statusCodeContext =>
        {
            var context = statusCodeContext.HttpContext;

            var (message, errorCode) = context.Response.StatusCode switch
            {
                StatusCodes.Status400BadRequest =>
                    ("Bad request.", "BAD_REQUEST"),
                StatusCodes.Status401Unauthorized =>
                    ("Authentication is required.", "UNAUTHORIZED"),
                StatusCodes.Status403Forbidden =>
                    ("Access is forbidden.", "FORBIDDEN"),
                StatusCodes.Status404NotFound =>
                    ("The requested resource was not found.", "NOT_FOUND"),
                StatusCodes.Status405MethodNotAllowed =>
                    ("The HTTP method is not allowed.", "METHOD_NOT_ALLOWED"),
                StatusCodes.Status409Conflict =>
                    ("The request conflicts with the current state.", "CONFLICT"),
                StatusCodes.Status415UnsupportedMediaType =>
                    ("The media type is not supported.", "UNSUPPORTED_MEDIA_TYPE"),
                StatusCodes.Status429TooManyRequests =>
                    ("Too many requests.", "TOO_MANY_REQUESTS"),
                StatusCodes.Status500InternalServerError =>
                    ("An unexpected error occurred.", "INTERNAL_SERVER_ERROR"),
                StatusCodes.Status503ServiceUnavailable =>
                    ("The service is unavailable.", "SERVICE_UNAVAILABLE"),
                _ => ("The request failed.", "HTTP_ERROR")
            };

            var response = ApiResponse<object>.Fail(
                message,
                errorCode,
                traceId: context.TraceIdentifier);

            return context.Response.WriteAsJsonAsync(
                response,
                cancellationToken: context.RequestAborted);
        });
    }
}
