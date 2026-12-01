using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Rentify.Api.Data;

public sealed class RentifyDbContextFactory : IDesignTimeDbContextFactory<RentifyDbContext>
{
    public RentifyDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Rentify")
            ?? "Server=localhost;Database=RentifyDB;Trusted_Connection=True;TrustServerCertificate=True";
        var options = new DbContextOptionsBuilder<RentifyDbContext>()
            .UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable("__EFMigrationsHistory", "rentify_api"))
            .Options;

        return new RentifyDbContext(options);
    }
}
