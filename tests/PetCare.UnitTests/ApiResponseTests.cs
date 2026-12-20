using PetCare.API.Common;
using Xunit;

namespace PetCare.UnitTests;

public sealed class ApiResponseTests
{
    [Fact]
    public void Ok_WithDataAndMessage_PreservesValuesAndReportsSuccess()
    {
        // Arrange
        var data = new { PetName = "Cooper" };
        const string message = "Pet retrieved successfully.";

        // Act
        var response = ApiResponse<object>.Ok(data, message);

        // Assert
        Assert.True(response.Success);
        Assert.Same(data, response.Data);
        Assert.Equal(message, response.Message);
        Assert.Null(response.ErrorCode);
        Assert.Null(response.Errors);
        Assert.Null(response.TraceId);
    }

    [Fact]
    public void Ok_WithoutMessage_UsesContractDefaults()
    {
        // Arrange
        const string data = "Cooper";

        // Act
        var response = ApiResponse<string>.Ok(data);

        // Assert
        Assert.True(response.Success);
        Assert.Equal(data, response.Data);
        Assert.Equal("Success", response.Message);
        Assert.Null(response.ErrorCode);
        Assert.Null(response.Errors);
        Assert.Null(response.TraceId);
    }

    [Fact]
    public void Fail_WithErrorDetails_PreservesValuesAndReportsFailure()
    {
        // Arrange
        const string message = "One or more validation errors occurred.";
        const string errorCode = "VALIDATION_ERROR";
        Dictionary<string, string[]> errors = new()
        {
            ["petName"] = ["The pet name is required."],
            ["petCode"] = ["The pet code is too short.", "The pet code is invalid."]
        };
        var traceId = Guid.NewGuid().ToString();

        // Act
        var response = ApiResponse<object>.Fail(message, errorCode, errors, traceId);

        // Assert
        Assert.False(response.Success);
        Assert.Equal(message, response.Message);
        Assert.Equal(errorCode, response.ErrorCode);
        Assert.Same(errors, response.Errors);
        Assert.Equal(traceId, response.TraceId);
        Assert.Null(response.Data);
    }

    [Fact]
    public void Fail_WithoutOptionalArguments_UsesNullDataErrorsAndTraceId()
    {
        // Arrange
        const string message = "The pet was not found.";
        const string errorCode = "PET_NOT_FOUND";

        // Act
        var response = ApiResponse<string>.Fail(message, errorCode);

        // Assert
        Assert.False(response.Success);
        Assert.Equal(message, response.Message);
        Assert.Equal(errorCode, response.ErrorCode);
        Assert.Null(response.Data);
        Assert.Null(response.Errors);
        Assert.Null(response.TraceId);
    }

    [Fact]
    public void NewResponse_UsesContractDefaults()
    {
        // Arrange & Act
        var response = new ApiResponse<object>();

        // Assert
        Assert.False(response.Success);
        Assert.Equal(string.Empty, response.Message);
        Assert.Null(response.Data);
        Assert.Null(response.ErrorCode);
        Assert.Null(response.Errors);
        Assert.Null(response.TraceId);
    }
}
