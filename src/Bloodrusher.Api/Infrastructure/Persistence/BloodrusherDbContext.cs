using Microsoft.EntityFrameworkCore;

namespace Bloodrusher.Api.Infrastructure.Persistence;

public sealed class BloodrusherDbContext(DbContextOptions<BloodrusherDbContext> options)
    : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema("public");
    }
}
