using PetCare.API.Exceptions;
using Xunit;

namespace PetCare.UnitTests;

public sealed class AppExceptionTests
{
    [Fact]
    public void Constructor_WithExplicitStatus_PreservesErrorDetails()
    {
        // Arrange
        const string message = "The pet is already registered.";
        const string errorCode = "PET_ALREADY_REGISTERED";
        const int statusCode = 409;

        // Act
        var exception = new AppException(message, errorCode, statusCode);

        // Assert
        Assert.Equal(message, exception.Message);
        Assert.Equal(errorCode, exception.ErrorCode);
        Assert.Equal(statusCode, exception.StatusCode);
    }

    [Fact]
    public void Constructor_WithoutStatus_DefaultsToBadRequest()
    {
        // Arrange & Act
        var exception = new AppException("The request is invalid.", "INVALID_REQUEST");

        // Assert
        Assert.Equal(400, exception.StatusCode);
    }

    [Theory]
    [InlineData(400)]
    [InlineData(401)]
    [InlineData(404)]
    [InlineData(409)]
    [InlineData(422)]
    [InlineData(429)]
    [InlineData(499)]
    public void Constructor_WithClientErrorStatus_AcceptsStatus(int statusCode)
    {
        // Arrange & Act
        var exception = new AppException("A business error occurred.", "BUSINESS_ERROR", statusCode);

        // Assert
        Assert.Equal(statusCode, exception.StatusCode);
    }

    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(200)]
    [InlineData(399)]
    [InlineData(500)]
    [InlineData(503)]
    [InlineData(600)]
    [InlineData(int.MaxValue)]
    public void Constructor_WithStatusOutsideClientErrorRange_ThrowsArgumentOutOfRange(int statusCode)
    {
        // Act
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() =>
            new AppException("A business error occurred.", "BUSINESS_ERROR", statusCode));

        // Assert
        Assert.Equal("statusCode", exception.ParamName);
    }
}
