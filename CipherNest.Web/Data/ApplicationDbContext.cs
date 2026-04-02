using CipherNest.Web.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CipherNest.Web.Data;

public sealed class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<ActivityLogEntry> ActivityLogs => Set<ActivityLogEntry>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ActivityLogEntry>(e =>
        {
            e.HasIndex(x => new { x.UserId, x.Utc });
            e.Property(x => x.Kind).HasMaxLength(32);
            e.Property(x => x.InputFile).HasMaxLength(512);
            e.Property(x => x.OutputFile).HasMaxLength(512);
            e.Property(x => x.ErrorHint).HasMaxLength(512);
        });
    }
}
