using System.Security.Claims;
using CipherNest.Web.Data;
using CipherNest.Web.Models;
using CipherNest.Web.Models.Api;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CipherNest.Web.Controllers.Api;

[ApiController]
[Route("api/v1/[controller]")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public sealed class ActivityController : ControllerBase
{
    private readonly ApplicationDbContext _db;

    public ActivityController(ApplicationDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int pageSize = 100, CancellationToken ct = default)
    {
        pageSize = Math.Clamp(pageSize, 1, 500);
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var items = await _db.ActivityLogs
            .AsNoTracking()
            .Where(a => a.UserId == userId)
            .OrderByDescending(a => a.Utc)
            .Take(pageSize)
            .Select(a => new
            {
                a.Id,
                a.Utc,
                a.Kind,
                a.Success,
                a.InputFile,
                a.OutputFile,
                a.ErrorHint,
            })
            .ToListAsync(ct);

        return Ok(items);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] ActivityCreateRequest req, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var utc = req.Utc ?? DateTime.UtcNow;
        if (utc.Kind == DateTimeKind.Local)
            utc = utc.ToUniversalTime();

        var entry = new ActivityLogEntry
        {
            UserId = userId,
            Utc = utc,
            Kind = req.Kind.Trim(),
            Success = req.Success,
            InputFile = req.InputFile,
            OutputFile = req.OutputFile,
            ErrorHint = req.ErrorHint,
        };

        _db.ActivityLogs.Add(entry);
        await _db.SaveChangesAsync(ct);

        return Created($"/api/v1/activity/{entry.Id}", new { entry.Id });
    }
}
