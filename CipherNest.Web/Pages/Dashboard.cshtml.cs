using System.Security.Claims;
using CipherNest.Web.Data;
using CipherNest.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CipherNest.Web.Pages;

[Authorize]
public sealed class DashboardModel : PageModel
{
    private readonly ApplicationDbContext _db;

    public DashboardModel(ApplicationDbContext db)
    {
        _db = db;
    }

    public IList<ActivityLogEntry> Entries { get; private set; } = new List<ActivityLogEntry>();

    public async Task OnGetAsync(CancellationToken ct)
    {
        var uid = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(uid))
            return;

        Entries = await _db.ActivityLogs
            .AsNoTracking()
            .Where(a => a.UserId == uid)
            .OrderByDescending(a => a.Utc)
            .Take(250)
            .ToListAsync(ct);
    }
}
