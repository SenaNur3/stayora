using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Stayora.Infrastructure;

namespace Stayora.API;

public sealed class DesignFactory : IDesignTimeDbContextFactory<StayoraDb>
{
    public StayoraDb CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<StayoraDb>()
        .UseNpgsql("Host=localhost;Database=stayora", options => options.MigrationsHistoryTable("__Migrations", "stayora")).Options);
}
