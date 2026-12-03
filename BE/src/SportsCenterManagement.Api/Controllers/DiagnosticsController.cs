using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SportsCenterManagement.Api.Controllers;

[ApiController]
[Route("api/diagnostics")]
public sealed class DiagnosticsController(IHostEnvironment environment) : ControllerBase
{
    [HttpGet("me")]
    [Authorize]
    public IActionResult Me() => IsDevelopment() ? Ok(new { authenticated = true }) : NotFound();

    [HttpGet("manager")]
    [Authorize(Roles = "CenterManager")]
    public IActionResult Manager() => IsDevelopment() ? Ok(new { authorized = true }) : NotFound();

    [HttpGet("throw")]
    [Authorize(Roles = "CenterManager")]
    public IActionResult ThrowForErrorHandlingVerification()
        => IsDevelopment()
            ? throw new InvalidOperationException("Fake SQL secret must never appear in a response.")
            : NotFound();

    private bool IsDevelopment() => environment.IsDevelopment();
}
