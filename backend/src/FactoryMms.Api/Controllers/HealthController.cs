using System.Threading.Tasks;
using FactoryMms.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FactoryMms.Api.Controllers;

[AllowAnonymous]
[ApiController]
public class HealthController : ControllerBase
{
    private readonly IDbHealthService _dbHealthService;

    public HealthController(IDbHealthService dbHealthService)
    {
        _dbHealthService = dbHealthService;
    }

    [HttpGet("health")]
    [HttpGet("api/health")]
    [HttpGet("api/v1/health")]
    public async Task<IActionResult> GetHealth()
    {
        var report = await _dbHealthService.CheckHealthAsync();
        if (!report.Connected)
        {
            return StatusCode(503, new
            {
                status = "Unhealthy",
                database = "Disconnected",
                timestamp = System.DateTime.UtcNow,
                error = "Database connectivity check failed."
            });
        }

        return Ok(new
        {
            status = "Healthy",
            database = "Connected",
            timestamp = System.DateTime.UtcNow
        });
    }

    [HttpGet("health/db")]
    public async Task<IActionResult> GetDbHealth()
    {
        var report = await _dbHealthService.CheckHealthAsync();
        if (!report.Connected)
        {
            return StatusCode(503, new
            {
                connected = false,
                database = report.Database,
                tableCount = 0,
                message = "Database connection failed."
            });
        }

        return Ok(new
        {
            connected = report.Connected,
            database = report.Database,
            tableCount = report.TableCount,
            missingTables = report.MissingTables
        });
    }
}
