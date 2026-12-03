using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SportsCenterManagement.Infrastructure.Persistence;

/// <summary>Migration generation never starts API jobs or requires application secrets.</summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<SportsCenterDbContext>
{
    public SportsCenterDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("SPORTS_MIGRATION_SQL")
            ?? "Server=localhost;Database=SportsCenterManagement;Integrated Security=true;TrustServerCertificate=true";
        return new SportsCenterDbContext(new DbContextOptionsBuilder<SportsCenterDbContext>().UseSqlServer(connection).Options);
    }
}
