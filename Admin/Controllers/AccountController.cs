using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using ScrapAgent.Application;

namespace ScrapAgent.Admin;

[ApiController]
[Route("admin/account")]
public sealed class AccountController(IAdminAuthenticationService authentication) : ControllerBase
{
    [HttpGet("login")]
    public async Task<IActionResult> LoginInfo(CancellationToken cancellationToken) =>
        Ok(new { setupRequired = !await authentication.IsSetupCompletedAsync(cancellationToken) });

    [HttpPost("setup")]
    public async Task<IActionResult> Setup([FromBody] LoginViewModel model, CancellationToken cancellationToken)
    {
        try
        {
            await authentication.SetupAsync(model.Password, cancellationToken);
            return await Login(model, cancellationToken);
        }
        catch (ScrapAgent.Application.ApplicationException ex) { return Conflict(new { error = ex.Code, message = ex.Message }); }
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginViewModel model, CancellationToken cancellationToken)
    {
        var token = await authentication.LoginAsync(model.Password, cancellationToken);
        if (token is null) return Unauthorized(new { error = "invalid_credentials" });
        HttpContext.Session.SetString("AdminSessionToken", token);
        return Ok(new { authenticated = true });
    }

    [HttpPost("logout")]
    [AdminAuthorize]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var token = HttpContext.Session.GetString("AdminSessionToken");
        if (token is not null) await authentication.LogoutAsync(token, cancellationToken);
        HttpContext.Session.Clear();
        return Ok(new { authenticated = false });
    }
}
