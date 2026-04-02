using System.Security.Claims;
using CipherNest.Web.Models;
using CipherNest.Web.Models.Api;
using CipherNest.Web.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace CipherNest.Web.Controllers.Api;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthApiController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly JwtTokenService _jwt;

    public AuthApiController(UserManager<ApplicationUser> users, JwtTokenService jwt)
    {
        _users = users;
        _jwt = jwt;
    }

    /// <summary>JWT for desktop / API clients (same credentials as the website).</summary>
    [HttpPost("token")]
    [AllowAnonymous]
    public async Task<ActionResult<TokenResponse>> Token([FromBody] TokenRequest req, [FromServices] IConfiguration config, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        var user = await _users.FindByEmailAsync(req.Email.Trim());
        if (user is null)
            return Unauthorized(new { error = "invalid_grant" });

        if (!await _users.CheckPasswordAsync(user, req.Password))
            return Unauthorized(new { error = "invalid_grant" });

        var token = _jwt.CreateAccessToken(user, config);
        var minutes = int.TryParse(config["Jwt:AccessTokenMinutes"], out var m) ? m : 60;

        return new TokenResponse
        {
            AccessToken = token,
            ExpiresIn = minutes * 60,
        };
    }

    /// <summary>Who am I (JWT).</summary>
    [HttpGet("me")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public IActionResult Me()
    {
        var id = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var email = User.FindFirstValue(ClaimTypes.Email);
        return Ok(new { id, email });
    }
}
