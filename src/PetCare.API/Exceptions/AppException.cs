namespace PetCare.API.Exceptions;

/// <summary>
/// Biểu diễn lỗi nghiệp vụ có thể dự đoán trước.
/// </summary>
public sealed class AppException : Exception
{
    public int StatusCode { get; }

    public string ErrorCode { get; }

    public AppException(
        string message,
        string errorCode,
        int statusCode = StatusCodes.Status400BadRequest)
        : base(message)
    {
        if (statusCode is < 400 or > 499)
        {
            throw new ArgumentOutOfRangeException(
                nameof(statusCode));
        }

        StatusCode = statusCode;
        ErrorCode = errorCode;
    }
}