using Microsoft.AspNetCore.Mvc;
using PetCare.API.Common;
using PetCare.API.Data;

namespace PetCare.API.Controllers;

/// <summary>
/// Kiểm tra trạng thái hoạt động của hệ thống.
/// </summary>
[ApiController]
[Route("api/health")]
public sealed class HealthController : ControllerBase
{
    private readonly PetCareDbContext _dbContext;

    public HealthController(PetCareDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    [HttpGet]
    public IActionResult GetHealth()
    {
        var data = new
        {
            Service = "PetCare.API",
            Status = "Healthy",
            Timestamp = DateTime.UtcNow
        };

        return Ok(ApiResponse<object>.Ok(
            data,
            "PetCare API is running."));
    }

    [HttpGet("database")]
    public async Task<IActionResult> GetDatabaseHealth(
        CancellationToken cancellationToken)
    {
        var canConnect = await _dbContext.Database
            .CanConnectAsync(cancellationToken);

        if (!canConnect)
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                ApiResponse<object>.Fail(
                    "Database is unavailable.",
                    "DATABASE_UNAVAILABLE",
                    traceId: HttpContext.TraceIdentifier));
        }

        return Ok(ApiResponse<object>.Ok(
            new { Status = "Healthy" },
            "Database connection is successful."));
    }
}