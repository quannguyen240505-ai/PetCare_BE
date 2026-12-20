using Microsoft.AspNetCore.Mvc;
using PetCare.API.Exceptions;

namespace PetCare.IntegrationTests.TestHost;

[ApiController]
[Route("__tests/foundation")]
public sealed class FoundationTestController : ControllerBase
{
    internal const string UnexpectedExceptionMessage = "PRIVATE_FOUNDATION_SERVER_EXCEPTION";

    [HttpPost("validate")]
    public IActionResult Validate([FromBody] FoundationValidationRequest request)
    {
        return Ok(new { Accepted = true });
    }

    [HttpPost("converter")]
    public IActionResult ValidateConverter([FromBody] FoundationSecretRequest request)
    {
        return Ok();
    }

    [HttpGet("query")]
    public IActionResult Query([FromQuery] int pageSize)
    {
        return Ok(new { PageSize = pageSize });
    }

    [HttpGet("status/{statusCode:int}")]
    public IActionResult StatusOnly(int statusCode)
    {
        if (statusCode == StatusCodes.Status401Unauthorized)
        {
            Response.Headers.WWWAuthenticate = "Bearer realm=\"foundation-tests\"";
        }

        if (statusCode is StatusCodes.Status429TooManyRequests or StatusCodes.Status503ServiceUnavailable)
        {
            Response.Headers.RetryAfter = "120";
        }

        return StatusCode(statusCode);
    }

    [HttpGet("business")]
    public IActionResult BusinessError()
    {
        throw new AppException(
            "The pet is already registered.",
            "PET_ALREADY_REGISTERED",
            StatusCodes.Status409Conflict);
    }

    [HttpGet("unexpected")]
    public IActionResult UnexpectedError()
    {
        throw new InvalidOperationException(UnexpectedExceptionMessage);
    }

    [HttpGet("error-body")]
    public IActionResult ErrorBody()
    {
        return StatusCode(
            StatusCodes.Status422UnprocessableEntity,
            new { Source = "controller", Detail = "Original body." });
    }

    [HttpGet("error-text")]
    public IActionResult ErrorText()
    {
        return new ContentResult
        {
            StatusCode = StatusCodes.Status409Conflict,
            ContentType = "text/plain",
            Content = "Original plain text body."
        };
    }

    [HttpGet("started")]
    public async Task<IActionResult> StartedError()
    {
        Response.StatusCode = StatusCodes.Status418ImATeapot;
        await Response.StartAsync(HttpContext.RequestAborted);
        await Response.WriteAsync("Response started.", HttpContext.RequestAborted);

        return new EmptyResult();
    }

    [HttpGet("explicit-empty")]
    public IActionResult ExplicitEmptyError()
    {
        Response.ContentLength = 0;
        return NotFound();
    }
}
