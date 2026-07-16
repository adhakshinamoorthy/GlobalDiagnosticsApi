using GlobalDiagnosticsApi.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace GlobalDiagnosticsApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class DemoController : ControllerBase
{
    [HttpGet("fast")]
    public IActionResult Fast() => Ok(new { message = "The fast endpoint completed." });

    [HttpGet("slow")]
    public async Task<IActionResult> Slow([FromQuery] int delayMs = 750, CancellationToken cancellationToken = default)
    {
        if (delayMs is < 0 or > 10_000)
        {
            throw new DemoValidationException("delayMs must be between 0 and 10000.");
        }

        await Task.Delay(delayMs, cancellationToken);
        return Ok(new { message = "The slow endpoint completed.", delayMs });
    }

    [HttpGet("not-found")]
    public IActionResult NotFoundDemo() => throw new DemoNotFoundException("The requested demo resource does not exist.");

    [HttpGet("crash")]
    public IActionResult Crash() => throw new DemoCrashException("A simulated unhandled exception occurred.");
}
