namespace RawWorld.API.Data;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

/// <summary>
/// Used only by the EF Core command-line tools (`dotnet ef migrations add`, etc).
///
/// Without this, the tools build the application's own service provider, which calls
/// <c>ServerVersion.AutoDetect</c> and therefore needs a reachable MySQL server just
/// to scaffold a migration. Pinning the server version here keeps migration authoring
/// an offline operation.
/// </summary>
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? "server=localhost;database=rawworld;user=root;password=root";

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseMySql(connectionString, new MySqlServerVersion(new Version(8, 0, 36)))
            .Options;

        return new AppDbContext(options);
    }
}
